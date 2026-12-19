using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using EnhancedCarTuning.Resources;

namespace EnhancedCarTuning.Appearance.Plates
{
    [Serializable] public sealed class PlateMount
    {
        public string side,parentPath,sourcePath;
        public float[] position,rotation,scale,carPosition,carRotation,carScale;
        [JsonIgnore] internal Transform RigMarker;
        internal Vector3 LocalPosition => PlateDefaults.V(string.IsNullOrEmpty(parentPath) ? carPosition : position, Vector3.zero);
        internal Quaternion LocalRotation => PlateDefaults.Q(string.IsNullOrEmpty(parentPath) ? carRotation : rotation);
        internal Vector3 LocalScale => PlateDefaults.V(string.IsNullOrEmpty(parentPath) ? carScale : scale, Vector3.one);
        internal Matrix4x4 Pose => Matrix4x4.TRS(LocalPosition, LocalRotation, LocalScale);
        internal Matrix4x4 CarPose => Matrix4x4.TRS(PlateDefaults.V(carPosition, Vector3.zero),
            PlateDefaults.Q(carRotation), PlateDefaults.V(carScale, Vector3.one));
        private static float[] Copy(float[] value)=>value==null?null:(float[])value.Clone();
        public PlateMount Clone()=>new PlateMount {side=side,parentPath=parentPath,sourcePath=sourcePath,position=Copy(position),rotation=Copy(rotation),scale=Copy(scale),carPosition=Copy(carPosition),carRotation=Copy(carRotation),carScale=Copy(carScale),RigMarker=RigMarker};
        private static bool Same(float[] a,float[] b)=>ReferenceEquals(a,b)||a!=null&&b!=null&&a.SequenceEqual(b);
        internal bool SamePose(PlateMount other)=>other!=null&&RigMarker==other.RigMarker&&side==other.side&&parentPath==other.parentPath&&sourcePath==other.sourcePath&&Same(position,other.position)&&Same(rotation,other.rotation)&&Same(scale,other.scale)&&Same(carPosition,other.carPosition)&&Same(carRotation,other.carRotation)&&Same(carScale,other.carScale);
    }
    [Serializable] public sealed class PlateCalibration
    {
        internal const float MaxOffset = 10f;
        internal const float MaxAngle = 360f;
        internal const float MinScale = 0.1f;
        internal const float MaxScale = 5f;

        public float[] offset=new float[3],angles=new float[3];
        public float scale=1;
        public int shape;
        public bool enabled=true;
        public PlateCalibration Clone() => new PlateCalibration { offset=(float[])offset.Clone(),angles=(float[])angles.Clone(),scale=scale,shape=shape,enabled=enabled };
        internal bool Valid => ValidArray(offset, MaxOffset) && ValidArray(angles, MaxAngle) &&
            scale >= MinScale && scale <= MaxScale && shape >= 0 && shape <= 1;
        private static bool ValidArray(float[] a,float limit) => a!=null && a.Length==3 && a.All(x=>!float.IsNaN(x)&&!float.IsInfinity(x)&&Mathf.Abs(x)<=limit);
    }
    [Serializable] public sealed class PlateModel
    {
        public string id;
        [JsonIgnore] internal bool Configured=true;
        public PlateMount[] mounts=new PlateMount[0];
        public PlateCalibration front=new PlateCalibration(),rear=new PlateCalibration();
        public PlateModel Clone() => new PlateModel {id=id,Configured=Configured,mounts=mounts.Select(m=>m.Clone()).ToArray(),front=front.Clone(),rear=rear.Clone()};
    }
    [Serializable] public sealed class PlateDefaultsFile
    { public int schemaVersion=1; public List<PlateModel> cars=new List<PlateModel>(); }
    internal static class PlateDefaults
    {
        private static PlateDefaultsFile current;
        private static bool readOnly;
        internal static string ConfigPath => Path.Combine(BepInEx.Paths.ConfigPath,"EnhancedCarTuning","plate-defaults.json");
        internal static Vector3 V(float[] a,Vector3 fallback) => a!=null && a.Length>=3 ? new Vector3(a[0],a[1],a[2]) : fallback;
        internal static Quaternion Q(float[] a) => a!=null && a.Length>=4 ? new Quaternion(a[0],a[1],a[2],a[3]) : Quaternion.identity;
        internal static PlateDefaultsFile Parse(string text)
        {
            var file=JsonConvert.DeserializeObject<PlateDefaultsFile>(text,new JsonSerializerSettings { MaxDepth=32 });
            if(file==null || file.schemaVersion!=1 || file.cars==null || file.cars.Count>4096) throw new InvalidDataException("Invalid plate defaults schema.");
            var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var model in file.cars)
            {
                if(model==null || string.IsNullOrEmpty(model.id) || !ids.Add(model.id) || model.front==null || model.rear==null || !model.front.Valid || !model.rear.Valid || model.mounts==null || model.mounts.Length>8)
                    throw new InvalidDataException("Invalid plate model defaults.");
                foreach(var m in model.mounts)
                    if(m==null || (m.side!="front"&&m.side!="rear") || !ArrayValid(m.carPosition,3) || !ArrayValid(m.carRotation,4) || !ArrayValid(m.position,3) || !ArrayValid(m.rotation,4) || !ArrayValid(m.scale,3) || (m.carScale!=null&&!ArrayValid(m.carScale,3)))
                        throw new InvalidDataException("Invalid plate mount.");
            }
            return file;
        }
        private static bool ArrayValid(float[] a,int length) => a!=null && a.Length==length && a.All(x=>!float.IsNaN(x)&&!float.IsInfinity(x)&&Math.Abs(x)<10000);
        private static void Load()
        {
            if(current!=null) return;
            current=Parse(System.Text.Encoding.UTF8.GetString(ResourceContainer.Read("plate-defaults.json")));
            if(!File.Exists(ConfigPath)) return;
            try { current=Parse(File.ReadAllText(ConfigPath)); }
            catch(Exception e) { readOnly=true; Plugin.Warn("Invalid plate defaults; embedded defaults are active. Original file preserved: "+e.Message); }
        }
        internal static PlateModel For(CarControl car)
        {
            Load();string id=Core.CarIdentity.Name(car);
            var model=current.cars.FirstOrDefault(c=>c.id.Equals(id,StringComparison.OrdinalIgnoreCase));
            if(model==null&&id.Equals("Subaru",StringComparison.OrdinalIgnoreCase))model=current.cars.FirstOrDefault(c=>c.id.Equals("Impreza",StringComparison.OrdinalIgnoreCase));
            if(model!=null) { var copy=model.Clone();copy.id=id;return copy; }
            var rig=PlateRig.Read(car,id);return rig ?? new PlateModel { id=id,Configured=false };
        }
        internal static void SaveModel(PlateModel model)
        {
            Load(); if(readOnly) throw new InvalidOperationException("Correct or move the invalid plate-defaults.json and restart the game before saving.");
            var next=Parse(JsonConvert.SerializeObject(current));
            next.cars.RemoveAll(c=>c.id.Equals(model.id,StringComparison.OrdinalIgnoreCase));
            var saved = model.Clone();
            foreach (var mount in saved.mounts) mount.RigMarker = null;
            next.cars.Add(saved);
            next.cars=next.cars.OrderBy(c=>c.id,StringComparer.Ordinal).ToList();
            string json=JsonConvert.SerializeObject(next,Formatting.Indented); Parse(json);
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)); string temp=ConfigPath+".tmp"; File.WriteAllText(temp,json);
            if(File.Exists(ConfigPath)) File.Replace(temp,ConfigPath,ConfigPath+".bak"); else File.Move(temp,ConfigPath);
            current=next;
        }
        internal static void Clear() { current=null;readOnly=false; }
    }
}
