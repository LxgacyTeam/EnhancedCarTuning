using System;
using UnityEngine;

namespace EnhancedCarTuning.Appearance.Plates
{
    // Runtime GUI only: no editor Handles, colliders, renderers or per-drag assets.
    internal sealed class PlateMoveTool
    {
        internal bool Moving { get; private set; }
        internal int Axis { get; private set; }=-1;
        private bool mouseDrag;
        private Vector2 previous;
        private Vector3 original,raw;
        private PlateCalibration target;
        private Matrix4x4 basis;
        private Vector3 pivot;
        private readonly Vector2[] ends=new Vector2[3];
        private static readonly Color[] colors={new Color(1,.22f,.22f),new Color(.25f,1,.3f),new Color(.3f,.6f,1)};
        internal const string Help="G — двигать · X/Y/Z — ось крепления · Shift — точнее · Ctrl — шаг 1 см\nЛКМ/Enter — принять · ПКМ/Esc — отменить · стрелки можно тянуть мышью";

        internal void Begin(PlateCalibration calibration,PlateDisplay plate,Vector2 mouse,int axis,bool drag)
        {
            target=calibration;original=raw=PlateDefaults.V(calibration.offset,Vector3.zero);
            basis=plate.OffsetWorldMatrix;pivot=plate.transform.position;previous=mouse;Axis=axis;mouseDrag=drag;Moving=true;
        }
        internal void Finish(bool cancel)
        {
            if(Moving&&cancel)SetOffset(target,original);
            Moving=false;target=null;
        }
        internal static void SetOffset(PlateCalibration calibration,Vector3 value)
        {calibration.offset[0]=Mathf.Clamp(value.x,-2,2);calibration.offset[1]=Mathf.Clamp(value.y,-2,2);calibration.offset[2]=Mathf.Clamp(value.z,-2,2);}

        internal static Vector2 Project(Camera camera,Rect viewport,Vector3 world)
        {var v=camera.WorldToViewportPoint(world);return new Vector2(viewport.x+v.x*viewport.width,viewport.y+(1-v.y)*viewport.height);}
        private static Ray Ray(Camera camera,Rect viewport,Vector2 point)=>camera.ViewportPointToRay(new Vector3((point.x-viewport.x)/viewport.width,1-(point.y-viewport.y)/viewport.height,0));
        internal static Vector3 PointerDelta(Camera camera,Rect viewport,Vector3 origin,Matrix4x4 axes,int axis,Vector2 from,Vector2 to)
        {
            if(axis>=0)
            {
                var direction=axes.MultiplyVector(Unit(axis));
                var projected=Project(camera,viewport,origin+direction*.2f)-Project(camera,viewport,origin);
                // Looking straight down an axis: drag vertically to change depth.
                float value=projected.sqrMagnitude<16?-(to.y-from.y)*.002f:Vector2.Dot(to-from,projected)/projected.sqrMagnitude*.2f;
                return Unit(axis)*value;
            }
            var plane=new Plane(camera.transform.forward,origin);float a,b;
            var rayA=Ray(camera,viewport,from);var rayB=Ray(camera,viewport,to);
            return plane.Raycast(rayA,out a)&&plane.Raycast(rayB,out b)?axes.inverse.MultiplyVector(rayB.GetPoint(b)-rayA.GetPoint(a)):Vector3.zero;
        }
        private static Vector3 Unit(int i)=>i==0?Vector3.right:i==1?Vector3.up:Vector3.forward;
        internal void Move(Camera camera,Rect viewport,Vector2 point,bool precise,bool snap)
        {
            raw+=PointerDelta(camera,viewport,pivot,basis,Axis,previous,point)*(precise?.1f:1f);previous=point;
            var next=raw;
            if(snap)for(int i=0;i<3;i++)next[i]=original[i]+Mathf.Round((next[i]-original[i])*100)/100;
            SetOffset(target,next);
        }
        private bool Geometry(Camera camera,Rect viewport,PlateDisplay plate,out Vector2 center)
        {
            center=Vector2.zero;if(!camera||!plate||camera.WorldToViewportPoint(plate.transform.position).z<=0)return false;
            center=Project(camera,viewport,plate.transform.position);if(!viewport.Contains(center))return false;
            var m=plate.OffsetWorldMatrix;var origin=plate.transform.position;
            for(int i=0;i<3;i++)
            {
                var d=Project(camera,viewport,origin+m.MultiplyVector(Unit(i)).normalized*.2f)-center;
                // A short diamond remains selectable for the almost head-on axis.
                ends[i]=center+(d.sqrMagnitude<16?new Vector2(18,-18):d.normalized*85);
            }
            return true;
        }
        internal static float SegmentDistance(Vector2 point,Vector2 a,Vector2 b)
        {var ab=b-a;return Vector2.Distance(point,a+ab*Mathf.Clamp01(Vector2.Dot(point-a,ab)/Mathf.Max(.001f,ab.sqrMagnitude)));}
        internal int Hit(Camera camera,Rect viewport,PlateDisplay plate,Vector2 pointer)
        {
            Vector2 center;if(!Geometry(camera,viewport,plate,out center))return -2;
            if(Vector2.Distance(pointer,center)<10)return -1;
            int hit=-2;float best=12;
            for(int i=0;i<3;i++){float d=SegmentDistance(pointer,center,ends[i]);if(d<best){best=d;hit=i;}}
            return hit;
        }
        internal bool Handle(Event e,Camera camera,Rect viewport,PlateDisplay plate,PlateCalibration calibration,bool overUI,bool typing)
        {
            if(!camera||!plate)return false;
            // IMGUI may expose clicks outside its controls as Ignore. Our
            // viewport handles own those clicks unless another control captured them.
            var type=e.type==EventType.Ignore&&(Moving||GUIUtility.hotControl==0)?e.rawType:e.type;
            if(Moving)
            {
                if(type==EventType.KeyDown)
                {
                    if(e.keyCode==KeyCode.Escape){Finish(true);e.Use();return true;}
                    if(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter){Finish(false);e.Use();return true;}
                    int next=e.keyCode==KeyCode.X?0:e.keyCode==KeyCode.Y?1:e.keyCode==KeyCode.Z?2:-1;
                    if(next>=0){Axis=Axis==next?-1:next;previous=e.mousePosition;e.Use();return false;}
                }
                if(type==EventType.MouseDown&&(e.button==0||e.button==1)){Finish(e.button==1);e.Use();return true;}
                if(type==EventType.MouseMove||type==EventType.MouseDrag)
                {Move(camera,viewport,e.mousePosition,e.shift,e.control);e.Use();return true;}
                if(mouseDrag&&type==EventType.MouseUp&&e.button==0){Finish(false);e.Use();return true;}
                return false;
            }
            if(overUI||!viewport.Contains(e.mousePosition))return false;
            if(type==EventType.MouseDown&&e.button==0)
            {
                int hit=Hit(camera,viewport,plate,e.mousePosition);
                if(hit>=-1){Begin(calibration,plate,e.mousePosition,hit,true);e.Use();return false;}
            }
            if(!typing&&type==EventType.KeyDown&&e.keyCode==KeyCode.G)
            {Begin(calibration,plate,e.mousePosition,-1,false);e.Use();}
            return false;
        }
        internal void Draw(Camera camera,Rect viewport,PlateDisplay plate)
        {
            if(Event.current.type!=EventType.Repaint)return;
            Vector2 center;if(!Geometry(camera,viewport,plate,out center))return;
            for(int i=0;i<3;i++)
            {
                var color=Moving&&Axis==i?Color.yellow:colors[i];Line(center,ends[i],color,3);
                var d=(ends[i]-center).normalized;var n=new Vector2(-d.y,d.x);
                Line(ends[i],ends[i]-d*11+n*5,color,3);Line(ends[i],ends[i]-d*11-n*5,color,3);
                var saved=GUI.color;GUI.color=color;GUI.Label(new Rect(ends[i]+new Vector2(5,-16),new Vector2(28,24)),i==0?"X":i==1?"Y":"Z");GUI.color=saved;
            }
            var old=GUI.color;GUI.color=Color.yellow;GUI.DrawTexture(new Rect(center.x-4,center.y-4,8,8),Texture2D.whiteTexture);GUI.color=old;
            GUI.Box(new Rect(viewport.x+12,viewport.yMax-76,Mathf.Min(650,viewport.width-24),64),Moving?"ПЕРЕМЕЩЕНИЕ "+(Axis<0?"в плоскости экрана":"XYZ"[Axis]+" (ось крепления)")+"\n"+Help:Help);
        }
        private static void Line(Vector2 from,Vector2 to,Color color,float width)
        {
            var matrix=GUI.matrix;var old=GUI.color;
            GUI.color=color;GUIUtility.RotateAroundPivot(Mathf.Atan2(to.y-from.y,to.x-from.x)*Mathf.Rad2Deg,from);
            GUI.DrawTexture(new Rect(from.x,from.y-width/2,Vector2.Distance(from,to),width),Texture2D.whiteTexture);
            GUI.matrix=matrix;GUI.color=old;
        }
    }
}
