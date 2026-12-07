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
        internal PlateSettings Active { get; private set; }=new PlateSettings();
        internal PlateSettings Committed { get; private set; }=new PlateSettings();
        internal bool SerializePreview;
        internal bool Supported => Model!=null && Model.Configured;
        private readonly List<PlateDisplay> plates=new List<PlateDisplay>();
        private readonly Dictionary<Renderer,bool> stockRenderers=new Dictionary<Renderer,bool>();
        private readonly Dictionary<MeshFilter,StockMask> masks=new Dictionary<MeshFilter,StockMask>();
        private readonly HashSet<int> inspected=new HashSet<int>();
        private float nextScan,nextRefresh,retryAt;private bool failed,refreshing,bindingsDirty=true;private string modelIdentity;
        internal PlateDisplay DisplayFor(string side)=>plates.FirstOrDefault(p=>p&&p.Mount.side==side);
        internal static PlateState Ensure(CarControl car)
        {
            if(!car)return null;
            var state=car.GetComponent<PlateState>()??car.gameObject.AddComponent<PlateState>();
            if(!state.Car) { state.Car=car;state.modelIdentity=Core.CarIdentity.Name(car);state.Model=PlateDefaults.For(car); }
            state.RefreshNow();
            return state;
        }
        internal void Preview(PlateSettings value) { Active=value.Clone();nextRefresh=0;RefreshNow(); }
        internal void Commit(PlateSettings value) { Preview(value);Committed=value.Clone(); }
        internal void SetModel(PlateModel model)
        {
            var next=model.Clone();bool mountsChanged=Model==null||Model.mounts.Length!=next.mounts.Length;
            if(!mountsChanged)for(int i=0;i<next.mounts.Length;i++)if(!Model.mounts[i].SamePose(next.mounts[i])){mountsChanged=true;break;}
            Model=next;nextRefresh=0;failed=false;
            if(mountsChanged)
            {
                for(int i=plates.Count-1;i>=0;i--)
                {
                    var plate=plates[i];if(!plate){plates.RemoveAt(i);continue;}
                    var mount=next.mounts.FirstOrDefault(m=>m.side==plate.Mount.side&&m.sourcePath==plate.Mount.sourcePath);
                    if(mount==null&&next.AllowBoundsFallback&&!next.mounts.Any(m=>m.side==plate.Mount.side)&&Car.bounds.size.z>=.1f)mount=Fallback(plate.Mount.side);
                    if(mount==null||mount.sourcePath!=plate.Mount.sourcePath){plate.gameObject.SetActive(false);ObjectTools.Destroy(plate.gameObject);plates.RemoveAt(i);continue;}
                    if(!plate.Mount.SamePose(mount))plate.BindMount(this,mount);
                }
                inspected.Clear();nextScan=0;
            }
            RefreshNow();
        }
        internal PlateMount Fallback(string side)
        {
            var b=Car.bounds; var p=new Vector3(b.center.x,b.center.y-.12f,side=="front"?b.max.z+.012f:b.min.z-.012f);var q=Quaternion.Euler(0,side=="front"?0:180,0);
            return new PlateMount { side=side,parentPath="",sourcePath="",position=new[]{p.x,p.y,p.z},rotation=new[]{q.x,q.y,q.z,q.w},scale=new[]{1f,1f,1f},carPosition=new[]{p.x,p.y,p.z},carRotation=new[]{q.x,q.y,q.z,q.w},carScale=new[]{1f,1f,1f} };
        }
        private void CreateMissingPlates()
        {
            for(int i=plates.Count-1;i>=0;i--)
                if(!plates[i]||!plates[i].IsInitialized){if(plates[i])ObjectTools.Destroy(plates[i].gameObject);plates.RemoveAt(i);}
            foreach(string side in new[]{"front","rear"})
            {
                var mounts=Model.mounts.Where(m=>m.side==side).ToArray();
                if(mounts.Length==0){if(!Model.AllowBoundsFallback||Car.bounds.size.z<.1f)continue;mounts=new[]{Fallback(side)};}
                foreach(var mount in mounts)
                {
                    if(plates.Any(p=>p.Mount.side==side&&p.Mount.sourcePath==mount.sourcePath))continue;
                    var plate=new GameObject("ECT_"+side+"_plate").AddComponent<PlateDisplay>();plates.Add(plate);plate.Initialize(this,mount);nextScan=0;
                }
            }
        }
        internal Transform FindSourceParent(string path)
        {
            var view=Car.tr_view?Car.tr_view:Car.transform;if(string.IsNullOrEmpty(path))return view;
            foreach(var root in new[]{Car.transform,view}) { var exact=root.Find(path);if(exact)return exact; }
            string last=path.Split('/').Last();
            var nodes=Car.GetComponentsInChildren<Transform>(true).Where(t=>!t.GetComponentInParent<PlateDisplay>()).ToArray();
            return nodes.FirstOrDefault(t=>t.name==last) ?? nodes.FirstOrDefault(t=>PartSuffix(t.name)==PartSuffix(last)&&!t.name.EndsWith("_lod",StringComparison.OrdinalIgnoreCase)) ?? (Car.view_LOD1?Car.view_LOD1:view);
        }
        private static string PartSuffix(string name)
        { foreach(string token in new[]{"Bamper_","Bumper_","Hood_","Door_","Meshes","LOD1"}) {int at=name.IndexOf(token,StringComparison.OrdinalIgnoreCase);if(at>=0)return name.Substring(at).Replace("Bumper_","Bamper_");}return name; }
        internal string PathOf(Transform target)
        {
            if(target==Car.transform)return "";
            var names=new List<string>();while(target&&target!=Car.transform){names.Add(target.name);target=target.parent;}names.Reverse();return string.Join("/",names);
        }
        internal string[] ParentPaths() => new[]{""}.Concat(Car.GetComponentsInChildren<Transform>(true)
            .Where(t=>t!=Car.transform&&!t.GetComponentInParent<PlateDisplay>()&&(t.GetComponent<Renderer>()||t.GetComponent<CarDetail>()||t.GetComponent<MeshLoadFromResources>()))
            .Select(PathOf).Distinct().OrderBy(p=>p,StringComparer.Ordinal)).ToArray();
        internal void Reparent(PlateModel draft,string side,string path)
        {
            // Convert the uncalibrated mounting pose through world space. Keep the
            // calibration unchanged so switching the detail never moves the plate.
            var selected=draft.mounts.Where(m=>m.side==side).ToArray();
            if(selected.Length==0){selected=new[]{Fallback(side)};draft.mounts=draft.mounts.Concat(selected).ToArray();}
            var parent=FindSourceParent(path);
            foreach(var m in selected)
            {
                var previous=FindSourceParent(m.parentPath);
                var existing=plates.FirstOrDefault(p=>p&&p.Mount.side==side&&p.Mount.sourcePath==m.sourcePath);
                bool hasLocalPose=!string.IsNullOrEmpty(m.parentPath)&&previous.name==m.parentPath.Substring(m.parentPath.LastIndexOf('/')+1);
                Matrix4x4 world=existing?existing.StockWorldMatrix:hasLocalPose?previous.localToWorldMatrix*Matrix4x4.TRS(PlateDefaults.V(m.position,Vector3.zero),PlateDefaults.Q(m.rotation),PlateDefaults.V(m.scale,Vector3.one)):
                    (Car.tr_view?Car.tr_view:Car.transform).localToWorldMatrix*Matrix4x4.TRS(PlateDefaults.V(m.carPosition,Vector3.zero),PlateDefaults.Q(m.carRotation),Vector3.one);
                var local=parent.worldToLocalMatrix*world;var p=local.GetColumn(3);var q=local.rotation;var s=local.lossyScale;
                m.parentPath=path;m.position=new[]{p.x,p.y,p.z};m.rotation=new[]{q.x,q.y,q.z,q.w};m.scale=new[]{s.x,s.y,s.z};
                var view=Car.tr_view?Car.tr_view:Car.transform;var carLocal=view.worldToLocalMatrix*world;var cp=carLocal.GetColumn(3);var cq=carLocal.rotation;var cs=carLocal.lossyScale;
                m.carPosition=new[]{cp.x,cp.y,cp.z};m.carRotation=new[]{cq.x,cq.y,cq.z,cq.w};m.carScale=new[]{cs.x,cs.y,cs.z};
            }
        }
        internal static void PreparePreview(Camera camera)
        {
            var preview=EditCar_Preview.me;
            if(preview&&preview.cam==camera&&preview.car)
            {var state=Ensure(preview.car);state.nextRefresh=0;state.RefreshNow();}
        }
        internal void GeometryChanged() { bindingsDirty=true;nextRefresh=nextScan=0; }
        private void SyncIdentity()
        {
            string identity=Core.CarIdentity.Name(Car);if(identity==modelIdentity)return;
            Suspend();modelIdentity=identity;Model=PlateDefaults.For(Car);Active=new PlateSettings();Committed=new PlateSettings();SerializePreview=false;failed=false;bindingsDirty=true;
        }
        internal void RefreshNow(bool rebind=false)
        {
            if(refreshing||!Car||!enabled||!gameObject.activeInHierarchy||NetManager.isServer)return;
            SyncIdentity();
            if(!Supported){if(plates.Count>0||masks.Count>0||stockRenderers.Count>0)Suspend();return;}
            if(!Car.tr_view||!Car.view_LOD1||Model==null)return;
            if(rebind)GeometryChanged();
            float now=Time.unscaledTime;
            if(failed&&now<retryAt)return;
            if(!bindingsDirty&&now<nextRefresh&&!plates.Any(p=>!p||!p.IsInitialized))return;
            refreshing=true;
            try
            {
                if(bindingsDirty)
                {
                    foreach(var plate in plates)if(plate&&plate.IsInitialized)plate.Rebind(this);
                }
                CreateMissingPlates();
                foreach(var plate in plates)plate.Refresh(plate.Mount.side=="front"?Active.Front:Active.Rear,plate.Mount.side=="front"?Model.front:Model.rear);
                if(now>=nextScan)
                {
                    nextScan=now+2;
                    foreach(var root in Car.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Base Car Number"&&!t.GetComponentInParent<PlateDisplay>()))
                        foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
                        {if(renderer.GetComponentInParent<PlateDisplay>())continue;if(!stockRenderers.ContainsKey(renderer))stockRenderers[renderer]=renderer.enabled;renderer.enabled=false;}
                    MaskOriginalPlates();
                }
                bindingsDirty=false;failed=false;nextRefresh=now+.1f;
            }
            catch(Exception e)
            {
                bool first=!failed;Suspend();failed=true;retryAt=now+1;bindingsDirty=true;
                if(first)Plugin.Warn("Plate rendering postponed for "+Core.CarIdentity.Name(Car)+"; will retry: "+e);
            }
            finally { refreshing=false; }
        }
        private void LateUpdate() { RefreshNow(); }
        private void MaskOriginalPlates()
        {
            foreach(var filter in Car.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!filter || filter.GetComponentInParent<PlateDisplay>())continue;
                var renderer=filter.GetComponent<Renderer>();if(renderer&&stockRenderers.ContainsKey(renderer))continue;
                var mesh=filter.sharedMesh;if(!mesh||!mesh.isReadable)continue;
                masks.TryGetValue(filter,out var existing);
                if(existing!=null)
                {
                    if(mesh==existing.Modified || existing.Derived.Contains(mesh))continue;
                    if(existing.Modified&&mesh.name.StartsWith(existing.Modified.name,StringComparison.Ordinal)){existing.Derived.Add(mesh);continue;}
                }
                int key=unchecked(mesh.GetInstanceID()*397^filter.GetInstanceID());if(!inspected.Add(key))continue;
                try { var changed=StockMask.Create(filter,plates);if(changed!=null){existing?.Release();masks[filter]=changed;} }
                catch(Exception e) { Plugin.Warn("Cannot mask stock plate on "+filter.name+": "+e.Message); }
            }
        }
        private void Suspend()
        {
            foreach(var plate in plates)if(plate){plate.gameObject.SetActive(false);ObjectTools.Destroy(plate.gameObject);}plates.Clear();
            RestoreMasks();
            foreach(var pair in stockRenderers)if(pair.Key)pair.Key.enabled=pair.Value;stockRenderers.Clear();nextScan=0;
        }
        private void RestoreMasks() { foreach(var pair in masks)pair.Value.Restore(pair.Key);masks.Clear();inspected.Clear(); }
        internal void ResetForPool() { Suspend();Active=new PlateSettings();Committed=new PlateSettings();SerializePreview=false;failed=false;bindingsDirty=true;nextRefresh=0; }
        private void OnEnable() { if(Car){GeometryChanged();RefreshNow();} }
        // The garage also disables a car simply to hide its preview. A subsequent
        // native XML load replaces the appearance when a pooled car changes owner.
        private void OnDisable() { Suspend();SerializePreview=false;bindingsDirty=true;nextRefresh=0;failed=false; }
        private void OnDestroy() { Suspend(); }
    }
}
