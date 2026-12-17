using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EnhancedCarTuning.Appearance.Plates
{
    [DefaultExecutionOrder(30000)]
    internal sealed class PlateState : MonoBehaviour
    {
        internal CarControl Car { get; private set; }
        internal PlateModel Model { get; private set; }
        internal PlateSettings Active { get; private set; } = new PlateSettings();
        internal PlateSettings Committed { get; private set; } = new PlateSettings();
        internal bool SerializePreview;
        internal bool Supported => Model != null && Model.Configured && Model.mounts.Length > 0;
        private readonly List<PlateDisplay> plates = new List<PlateDisplay>();
        private readonly Dictionary<Renderer, bool> stockRenderers = new Dictionary<Renderer, bool>();
        private readonly Dictionary<string, Matrix4x4> rigPreviews = new Dictionary<string, Matrix4x4>();
        private float nextRefresh, retryAt;
        private bool failed, refreshing, bindingsDirty = true;
        private string modelIdentity;

        private Transform View => Car.tr_view ? Car.tr_view : Car.transform;
        internal PlateDisplay DisplayFor(string side) => plates.FirstOrDefault(plate => plate && plate.Mount.side == side);

        internal static PlateState Ensure(CarControl car)
        {
            if (!car) return null;
            var state = car.GetComponent<PlateState>() ?? car.gameObject.AddComponent<PlateState>();
            if (!state.Car)
            {
                state.Car = car;
                state.modelIdentity = Core.CarIdentity.Name(car);
                state.Model = PlateDefaults.For(car);
            }
            state.RefreshNow();
            return state;
        }

        internal void Preview(PlateSettings value) { Active = value.Clone(); nextRefresh = 0; RefreshNow(); }
        internal void Commit(PlateSettings value) { Preview(value); Committed = value.Clone(); }

        internal void SetModel(PlateModel model)
        {
            var next = model.Clone();
            if (Model == null || Model.Configured != next.Configured || Model.mounts.Length != next.mounts.Length ||
                Model.mounts.Where((mount, index) => !mount.SamePose(next.mounts[index])).Any())
                bindingsDirty = true;
            Model = next;
            nextRefresh = 0;
            failed = false;
            RefreshNow();
        }

        private Transform ResolvePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            var target = Car.transform.Find(path);
            return target ? target : View.Find(path);
        }

        internal Transform FindSourceParent(string path) => string.IsNullOrEmpty(path) ? View : ResolvePath(path);

        internal static Transform[] GetUnboundDisplays(CarControl car)
        {
            var state = Ensure(car);
            if (!state) return Array.Empty<Transform>();
            var markers = car.GetComponentsInChildren<Transform>(true);
            return state.plates.Where(plate => plate && !plate.Mount.RigMarker &&
                !markers.Any(marker => MarkerSide(marker) == plate.Mount.side)).Select(plate => plate.transform).ToArray();
        }

        private static string MarkerSide(Transform target)
        {
            if (target.name == "LCTK.Plate.Front.0" || target.name == "LCTK.Plate.Front.1") return "front";
            if (target.name == "LCTK.Plate.Rear.0" || target.name == "LCTK.Plate.Rear.1") return "rear";
            return null;
        }

        internal static void SetRigPreview(CarControl car, Transform target, Matrix4x4? delta)
        {
            var state = car.GetComponent<PlateState>();
            if (!state || !target || state.Model == null) return;
            var exact = state.plates.FirstOrDefault(plate => plate &&
                (plate.transform == target || plate.Mount.RigMarker == target));
            string side = MarkerSide(target);
            foreach (var plate in state.plates)
            {
                if (!plate || !plate.IsInitialized ||
                    (exact ? exact != plate : side == null || plate.Mount.side != side)) continue;
                string key = PreviewKey(plate.Mount);
                if (delta.HasValue) state.rigPreviews[key] = delta.Value;
                else state.rigPreviews.Remove(key);
                state.RefreshDisplay(plate);
            }
        }

        private static string PreviewKey(PlateMount mount) => mount.side + "\n" + mount.sourcePath;

        private void RefreshDisplay(PlateDisplay plate)
        {
            Matrix4x4? local = null;
            if (rigPreviews.TryGetValue(PreviewKey(plate.Mount), out var delta))
            {
                var parent = plate.transform.parent;
                var toView = View.worldToLocalMatrix * parent.localToWorldMatrix;
                local = toView.inverse * delta * toView;
            }
            bool front = plate.Mount.side == "front";
            plate.Refresh(front ? Active.Front : Active.Rear, front ? Model.front : Model.rear, local);
        }

        internal static void RefreshRigPose(CarControl car, Transform marker)
        {
            var state = car.GetComponent<PlateState>();
            if (!state || state.Model == null) return;
            var mount = state.Model.mounts.FirstOrDefault(item => item.RigMarker && item.RigMarker == marker);
            if (mount == null) return;
            var parent = state.FindSourceParent(mount.parentPath);
            if (!parent) return;
            state.StorePose(mount, mount.parentPath, parent, marker.localToWorldMatrix);
            if (marker.parent == parent)
            {
                mount.position = Vector(marker.localPosition);
                mount.rotation = Rotation(marker.localRotation);
                mount.scale = Vector(marker.localScale);
            }
            foreach (var plate in state.plates)
            {
                if (!plate || !plate.IsInitialized || plate.Mount.RigMarker != marker) continue;
                bool front = mount.side == "front";
                plate.BindMount(mount, parent);
                plate.Refresh(front ? state.Active.Front : state.Active.Rear, front ? state.Model.front : state.Model.rear);
            }
        }

        private void UpdateBindings()
        {
            var retained = new HashSet<PlateDisplay>();
            var originals = new HashSet<Renderer>();
            foreach (var mount in Model.mounts)
            {
                var parent = FindSourceParent(mount.parentPath);
                if (!parent) continue;

                var plate = plates.FirstOrDefault(item => item && item.IsInitialized && !retained.Contains(item) &&
                    item.Mount.side == mount.side && item.Mount.sourcePath == mount.sourcePath);
                if (plate) plate.BindMount(mount, parent);
                else
                {
                    plate = new GameObject("ECT_" + mount.side + "_plate").AddComponent<PlateDisplay>();
                    plates.Add(plate);
                    plate.Initialize(mount, parent);
                }
                retained.Add(plate);

                // The catalog can explicitly name a separate vanilla plate object.
                // Body renderers and meshes are never inspected or changed.
                var original = ResolvePath(mount.sourcePath);
                if (original && original.name == "Base Car Number")
                    foreach (var renderer in original.GetComponentsInChildren<Renderer>(true))
                        if (!renderer.GetComponentInParent<PlateDisplay>()) originals.Add(renderer);
            }

            for (int i = plates.Count - 1; i >= 0; i--)
            {
                var plate = plates[i];
                if (retained.Contains(plate)) continue;
                HideAndDestroy(plate);
                plates.RemoveAt(i);
            }
            foreach (var entry in stockRenderers.ToArray())
            {
                if (entry.Key && originals.Contains(entry.Key)) continue;
                if (entry.Key) entry.Key.enabled = entry.Value;
                stockRenderers.Remove(entry.Key);
            }
            foreach (var renderer in originals)
            {
                if (!stockRenderers.ContainsKey(renderer)) stockRenderers.Add(renderer, renderer.enabled);
                renderer.enabled = false;
            }
        }

        internal string PathOf(Transform target)
        {
            var names = new List<string>();
            for (; target && target != Car.transform; target = target.parent) names.Add(target.name);
            names.Reverse();
            return string.Join("/", names);
        }

        internal string[] ParentPaths() => new[] { "" }.Concat(Car.GetComponentsInChildren<Transform>(true)
            .Where(item => item != Car.transform && !item.GetComponentInParent<PlateDisplay>() &&
                (item.GetComponent<Renderer>() || item.GetComponent<CarDetail>() || item.GetComponent<MeshLoadFromResources>()))
            .Select(PathOf).Distinct().OrderBy(path => path, StringComparer.Ordinal)).ToArray();

        internal void Reparent(PlateModel draft, string side, string path)
        {
            var parent = FindSourceParent(path);
            if (!parent) return;
            var mounts = draft.mounts.Where(mount => mount.side == side).ToArray();
            if (mounts.Length == 0)
            {
                // A new mount is created only on explicit request in DEBUG.
                var mount = new PlateMount { side = side, sourcePath = "" };
                var rotation = Quaternion.Euler(0, side == "front" ? 0 : 180, 0);
                StorePose(mount, path, parent, parent.localToWorldMatrix * Matrix4x4.Rotate(rotation));
                draft.Configured = true;
                draft.mounts = draft.mounts.Concat(new[] { mount }).ToArray();
                return;
            }

            foreach (var mount in mounts)
            {
                // Preserve world pose when switching parts. The stored car-space
                // pose can repair a broken attachment explicitly in DEBUG.
                var previous = FindSourceParent(mount.parentPath);
                var world = previous
                    ? previous.localToWorldMatrix * mount.Pose
                    : View.localToWorldMatrix * mount.CarPose;
                StorePose(mount, path, parent, world);
                mount.RigMarker = null;
            }
        }

        private void StorePose(PlateMount mount, string path, Transform parent, Matrix4x4 world)
        {
            mount.parentPath = path;
            var local = parent.worldToLocalMatrix * world;
            mount.position = Vector(local.GetColumn(3));
            mount.rotation = Rotation(local.rotation);
            mount.scale = Vector(local.lossyScale);
            var carLocal = View.worldToLocalMatrix * world;
            mount.carPosition = Vector(carLocal.GetColumn(3));
            mount.carRotation = Rotation(carLocal.rotation);
            mount.carScale = Vector(carLocal.lossyScale);
        }

        private static float[] Vector(Vector3 value) => new[] { value.x, value.y, value.z };
        private static float[] Rotation(Quaternion value) => new[] { value.x, value.y, value.z, value.w };

        internal static void PreparePreview(Camera camera)
        {
            var preview = EditCar_Preview.me;
            if (!preview || preview.cam != camera || !preview.car) return;
            var state = Ensure(preview.car);
            state.nextRefresh = 0;
            state.RefreshNow();
        }

        internal void GeometryChanged() { bindingsDirty = true; nextRefresh = 0; }

        private void SyncIdentity()
        {
            string identity = Core.CarIdentity.Name(Car);
            if (identity == modelIdentity) return;
            ResetForPool();
            modelIdentity = identity;
            Model = PlateDefaults.For(Car);
        }

        internal void RefreshNow(bool rebind = false)
        {
            if (refreshing || !Car || !enabled || !gameObject.activeInHierarchy || NetManager.isServer) return;
            SyncIdentity();
            if (!Supported)
            {
                if (plates.Count > 0 || stockRenderers.Count > 0) Suspend();
                return;
            }
            if (!Car.tr_view || !Car.view_LOD1) return;
            if (rebind) GeometryChanged();
            float now = Time.unscaledTime;
            if (failed && now < retryAt) return;
            if (!bindingsDirty && now < nextRefresh) return;
            refreshing = true;
            try
            {
                if (bindingsDirty || plates.Any(plate => !plate || !plate.IsInitialized)) UpdateBindings();
                foreach (var plate in plates) RefreshDisplay(plate);
                bindingsDirty = failed = false;
                nextRefresh = now + .1f;
            }
            catch (Exception error)
            {
                if (!failed) Plugin.Warn("Plate rendering postponed for " + modelIdentity + "; will retry: " + error);
                Suspend();
                failed = bindingsDirty = true;
                retryAt = now + 1f;
            }
            finally { refreshing = false; }
        }

        private static void HideAndDestroy(PlateDisplay plate)
        {
            if (!plate) return;
            plate.gameObject.SetActive(false);
            ObjectTools.Destroy(plate.gameObject);
        }

        private void Suspend()
        {
            foreach (var plate in plates) HideAndDestroy(plate);
            plates.Clear();
            foreach (var entry in stockRenderers)
                if (entry.Key) entry.Key.enabled = entry.Value;
            stockRenderers.Clear();
        }

        internal void ResetForPool()
        {
            rigPreviews.Clear();
            Suspend();
            Active = new PlateSettings();
            Committed = new PlateSettings();
            SerializePreview = failed = false;
            GeometryChanged();
        }

        private void LateUpdate() { RefreshNow(); }
        private void OnEnable() { if (Car) { GeometryChanged(); RefreshNow(); } }
        // A garage hide preserves appearance. XML supplies the pooled car's next owner.
        private void OnDisable() { Suspend(); SerializePreview = failed = false; GeometryChanged(); }
        private void OnDestroy() { Suspend(); }
    }
}
