using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace EnhancedCarTuning.Appearance.Plates
{
    sealed class StockMask
    {
        internal Mesh Original,Modified;internal int RemovedTriangles;
        internal readonly HashSet<Mesh> Derived=new HashSet<Mesh>();
        public void Release(){if(Modified)ObjectTools.Destroy(Modified);}
        public void Restore(MeshFilter filter){if(filter&&(filter.sharedMesh==Modified||Derived.Contains(filter.sharedMesh)))filter.sharedMesh=Original;Release();}
        static int Find(int[] parents,int value)
        {while(parents[value]!=value){parents[value]=parents[parents[value]];value=parents[value];}return value;}
        internal static StockMask Create(MeshFilter filter,IEnumerable<PlateDisplay> displays)
        {
            var original=filter.sharedMesh;
            // Most car meshes do not reach either plate. Reject their bounds
            // before allocating vertex/triangle arrays or grouping components.
            bool nearPlate=false;
            foreach(var display in displays)
            {
                if(!display)continue;
                var m=display.StockWorldMatrix.inverse*filter.transform.localToWorldMatrix;var e=original.bounds.extents;
                var p=new Vector3(Mathf.Abs(m.m00)*e.x+Mathf.Abs(m.m01)*e.y+Mathf.Abs(m.m02)*e.z,Mathf.Abs(m.m10)*e.x+Mathf.Abs(m.m11)*e.y+Mathf.Abs(m.m12)*e.z,Mathf.Abs(m.m20)*e.x+Mathf.Abs(m.m21)*e.y+Mathf.Abs(m.m22)*e.z);
                if(new Bounds(m.MultiplyPoint3x4(original.bounds.center),p*2).Intersects(new Bounds(Vector3.zero,new Vector3(.72f,.32f,.28f)))){nearPlate=true;break;}
            }
            if(!nearPlate)return null;
            var vertices=original.vertices;
            var result=new int[original.subMeshCount][];bool modified=false;int removed=0;
            for(int sub=0;sub<original.subMeshCount;sub++)result[sub]=original.GetTriangles(sub);
            foreach(var display in displays)
            {
                if(!display)continue;
                var matrix=display.StockWorldMatrix.inverse*filter.transform.localToWorldMatrix;
                var center=matrix.MultiplyPoint3x4(original.bounds.center);
                var extent=original.bounds.extents;
                var projected=new Vector3(Mathf.Abs(matrix.m00)*extent.x+Mathf.Abs(matrix.m01)*extent.y+Mathf.Abs(matrix.m02)*extent.z,Mathf.Abs(matrix.m10)*extent.x+Mathf.Abs(matrix.m11)*extent.y+Mathf.Abs(matrix.m12)*extent.z,Mathf.Abs(matrix.m20)*extent.x+Mathf.Abs(matrix.m21)*extent.y+Mathf.Abs(matrix.m22)*extent.z);
                if(!new Bounds(center,projected*2).Intersects(new Bounds(Vector3.zero,new Vector3(.72f,.32f,.28f))))continue;
                var points=vertices.Select(matrix.MultiplyPoint3x4).ToArray();
                var candidates=new List<Tuple<int,int[],Bounds>>();
                for(int sub=0;sub<result.Length;sub++)
                {
                    var indices=result[sub];int count=indices.Length/3;var parents=Enumerable.Range(0,count).ToArray();var owners=new Dictionary<string,int>();
                    for(int face=0;face<count;face++)for(int c=0;c<3;c++)
                    {
                        var p=points[indices[face*3+c]];string id=Mathf.RoundToInt(p.x*10000)+","+Mathf.RoundToInt(p.y*10000)+","+Mathf.RoundToInt(p.z*10000);
                        int other;if(owners.TryGetValue(id,out other))parents[Find(parents,face)]=Find(parents,other);else owners[id]=face;
                    }
                    foreach(var group in Enumerable.Range(0,count).GroupBy(i=>Find(parents,i)))
                    {
                        var faces=group.ToArray();var bounds=new Bounds(points[indices[faces[0]*3]],Vector3.zero);
                        foreach(int face in faces)for(int c=0;c<3;c++)bounds.Encapsulate(points[indices[face*3+c]]);
                        candidates.Add(Tuple.Create(sub,faces,bounds));
                    }
                }
                var bases=candidates.Where(c=>c.Item3.size.x>.28f&&c.Item3.size.x<.68f&&c.Item3.size.y>.06f&&c.Item3.size.y<.25f&&c.Item3.size.z<.085f&&Mathf.Abs(c.Item3.center.x)<.12f&&Mathf.Abs(c.Item3.center.y)<.12f&&Mathf.Abs(c.Item3.center.z)<.13f).ToArray();
                if(bases.Length==0)continue;
                var plateBox=bases[0].Item3;foreach(var part in bases.Skip(1))plateBox.Encapsulate(part.Item3);plateBox.Expand(new Vector3(.012f,.012f,.025f));
                for(int sub=0;sub<result.Length;sub++)
                {
                    var remove=new HashSet<int>(candidates.Where(c=>c.Item1==sub&&plateBox.Contains(c.Item3.min)&&plateBox.Contains(c.Item3.max)).SelectMany(c=>c.Item2));
                    if(remove.Count==0)continue;
                    var indices=result[sub];result[sub]=Enumerable.Range(0,indices.Length/3).Where(f=>!remove.Contains(f)).SelectMany(f=>new[]{indices[f*3],indices[f*3+1],indices[f*3+2]}).ToArray();removed+=remove.Count;modified=true;
                }
            }
            if(!modified)return null;
            var copy=UnityEngine.Object.Instantiate(original);copy.name=original.name+"_LPT_Instance";
            for(int sub=0;sub<result.Length;sub++)copy.SetTriangles(result[sub],sub,false);
            copy.RecalculateBounds();filter.sharedMesh=copy;
            return new StockMask{Original=original,Modified=copy,RemovedTriangles=removed};
        }
    }
}
