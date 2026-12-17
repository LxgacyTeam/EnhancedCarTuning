using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace EnhancedCarTuning.Appearance.Plates
{
    internal static class ObjectTools
    { internal static void Destroy(UnityEngine.Object o) { if(!o)return; if(Application.isPlaying)UnityEngine.Object.Destroy(o);else UnityEngine.Object.DestroyImmediate(o); } }
    internal sealed class PlateDisplay : MonoBehaviour
    {
        internal PlateMount Mount { get; private set; }
        // Calibration offsets are in the mount's unscaled axes, before its tilt.
        internal Matrix4x4 OffsetWorldMatrix => transform.parent.localToWorldMatrix*Matrix4x4.Rotate(stockRotation);
        private Vector3 stockPosition,stockScale; private Quaternion stockRotation;
        private MeshFilter filter; private MeshRenderer surface; private Mesh mesh;
        private Material center,rim; private string textureKey;
        private PlateLook last; private int shape=-1;
        internal bool IsInitialized => filter&&surface&&center&&rim;
        internal void BindMount(PlateMount mount, Transform parent)
        {
            Mount = mount;
            if (transform.parent != parent) transform.SetParent(parent, false);
            gameObject.layer = parent.gameObject.layer;
            stockPosition = mount.LocalPosition;
            stockRotation = mount.LocalRotation;
            stockScale = mount.LocalScale;
        }
        internal void Initialize(PlateMount mount, Transform parent)
        {
            BindMount(mount, parent);
            filter=gameObject.AddComponent<MeshFilter>();surface=gameObject.AddComponent<MeshRenderer>();
            var shader=PlateAssets.Shader;
            center=new Material(shader) { name="ECT.Plate.Face",renderQueue=2000 };
            rim=new Material(shader) { name="ECT.Plate.Frame",color=Color.black,renderQueue=2000 };
            center.SetFloat("_Metallic",0);center.SetFloat("_Glossiness",.25f);rim.SetFloat("_Metallic",0);rim.SetFloat("_Glossiness",.25f);
            surface.sharedMaterials=new[]{center,rim};surface.shadowCastingMode=ShadowCastingMode.Off;
        }
        internal void Refresh(PlateLook look,PlateCalibration calibration, Matrix4x4? preview = null)
        {
            if(!gameObject.activeSelf)gameObject.SetActive(true);
            int current=look.Shape<0?calibration.shape:look.Shape;
            surface.enabled=look.UseModelVisibility?calibration.enabled:look.Visible;
            var rotation=stockRotation*Quaternion.Euler(PlateDefaults.V(calibration.angles,Vector3.zero));var scale=stockScale*calibration.scale;
            // Pivot on the backing, including when DEBUG changes size or tilt.
            var position=stockPosition+stockRotation*PlateDefaults.V(calibration.offset,Vector3.zero)+rotation*(Vector3.forward*PlateMesh.Thickness*scale.z);
            if (preview.HasValue)
            {
                var pose = preview.Value * Matrix4x4.TRS(position, rotation, scale);
                position = pose.GetColumn(3);
                rotation = pose.rotation;
                scale = pose.lossyScale;
            }
            transform.localPosition=position;transform.localRotation=rotation;transform.localScale=scale;
            if(shape!=current||!mesh||filter.sharedMesh!=mesh)
            { shape=current;ObjectTools.Destroy(mesh);mesh=PlateMesh.RoundedPlate(shape==1?.33f:.52f,shape==1?.20f:.11f,.006f);filter.sharedMesh=mesh;last=null; }
            if(last!=null && look.Equals(last)) return;
            string key=PlateTextures.Key(look,shape);
            if(textureKey!=key)
            { var next=PlateTextures.Acquire(key,look,shape);PlateTextures.Release(textureKey);textureKey=key;center.mainTexture=next; }
            rim.color=look.Frame;last=look.Clone();
        }
        private void OnDestroy() { ObjectTools.Destroy(mesh);ObjectTools.Destroy(center);ObjectTools.Destroy(rim);PlateTextures.Release(textureKey);textureKey=null; }
    }
}
