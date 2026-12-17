using System.Linq;
using UnityEngine;
namespace EnhancedCarTuning.Appearance.Plates
{
    internal static class PlateRig
    {
        internal static PlateModel Read(CarControl car,string id)
        {
            var markers=car.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="LCTK.Plate.Front.0" || t.name=="LCTK.Plate.Front.1" || t.name=="LCTK.Plate.Rear.0" || t.name=="LCTK.Plate.Rear.1").ToArray();
            if(markers.Length==0)return null;
            var model=new PlateModel{id=id};var view=car.tr_view?car.tr_view:car.transform;
            model.mounts=markers.Select(marker=>
            {
                string side=marker.name.Contains(".Front.")?"front":"rear";
                var calibration=side=="front"?model.front:model.rear;calibration.shape=marker.name.EndsWith(".1")?1:0;calibration.enabled=marker.gameObject.activeSelf;
                var p=marker.localPosition;var q=marker.localRotation;var s=marker.localScale;
                var local=view.worldToLocalMatrix*marker.localToWorldMatrix;var cp=local.GetColumn(3);var cq=local.rotation;var cs=local.lossyScale;
                return new PlateMount{side=side,parentPath=Path(marker.parent,car.transform),sourcePath=Path(marker,car.transform),RigMarker=marker,
                    position=new[]{p.x,p.y,p.z},rotation=new[]{q.x,q.y,q.z,q.w},scale=new[]{s.x,s.y,s.z},
                    carPosition=new[]{cp.x,cp.y,cp.z},carRotation=new[]{cq.x,cq.y,cq.z,cq.w},carScale=new[]{cs.x,cs.y,cs.z}};
            }).ToArray();
            return model;
        }
        private static string Path(Transform node,Transform root)
        {var parts=new System.Collections.Generic.List<string>();for(;node&&node!=root;node=node.parent)parts.Add(node.name);parts.Reverse();return string.Join("/",parts.ToArray());}
    }
}
