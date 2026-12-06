using System.Collections.Generic;
using UnityEngine;
namespace EnhancedCarTuning.Appearance.Plates
{
    internal static class PlateMesh
    {
        internal const float Thickness=.012f;
        public static Mesh RoundedPlate(float width,float height,float border)
        {
            const int steps=5;float radius=.009f;var outer=new List<Vector3>();var inner=new List<Vector3>();
            for(int corner=0;corner<4;corner++)
            {
                float cx=(corner==0||corner==3?1:-1)*(width*.5f-radius),cy=(corner<2?1:-1)*(height*.5f-radius);
                for(int step=0;step<=steps;step++)
                {
                    float angle=(corner*90+step*90f/steps)*Mathf.Deg2Rad;
                    var direction=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                    outer.Add(new Vector3(cx,cy,0)+direction*radius);
                    inner.Add(new Vector3(cx,cy,0)+direction*Mathf.Max(.001f,radius-border));
                }
            }
            // Corners start at upper-right and run counter-clockwise.
            int n=outer.Count;var vertices=new List<Vector3>{Vector3.zero};vertices.AddRange(inner);vertices.AddRange(outer);
            var center=new List<int>();var frame=new List<int>();
            for(int i=0;i<n;i++)
            {
                int next=(i+1)%n;center.AddRange(new[]{0,1+i,1+next});
                frame.AddRange(new[]{1+i,1+n+i,1+n+next,1+i,1+n+next,1+next});
            }
            // A twelve-millimetre backing and side walls keep the plate visible
            // from oblique and rear angles without changing its mounting face.
            int backCenter=vertices.Count;vertices.Add(new Vector3(0,0,-Thickness));int back=vertices.Count;
            foreach(var point in outer)vertices.Add(point+new Vector3(0,0,-Thickness));
            for(int i=0;i<n;i++)
            {
                int next=(i+1)%n;frame.AddRange(new[]{backCenter,back+next,back+i});
                int side=vertices.Count;vertices.AddRange(new[]{outer[i],outer[next],outer[i]+new Vector3(0,0,-Thickness),outer[next]+new Vector3(0,0,-Thickness)});
                frame.AddRange(new[]{side,side+2,side+3,side,side+3,side+1});
            }
            var mesh=new Mesh{name="LPT_Plate_"+width+"x"+height};mesh.SetVertices(vertices);
            var uv=new Vector2[vertices.Count];var colors=new Color32[vertices.Count];
            // The outward face points along +Z: its viewer's right is local -X.
            for(int i=0;i<uv.Length;i++){uv[i]=new Vector2(.5f-vertices[i].x/width,vertices[i].y/height+.5f);colors[i]=new Color32(255,255,255,255);}
            mesh.uv=uv;mesh.colors32=colors;mesh.subMeshCount=2;mesh.SetTriangles(center,0);mesh.SetTriangles(frame,1);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
    }
}
