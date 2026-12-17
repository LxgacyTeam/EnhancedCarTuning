using System;
using UnityEngine;
using RuntimeGizmos;

namespace EnhancedCarTuning.Appearance.Plates
{
    // Runtime GUI only: no editor Handles, colliders, renderers or per-drag assets.
    internal sealed class PlateMoveTool
    {
        private readonly TransformGizmo gizmo = new TransformGizmo(false);
        private bool keyboardMove;
        internal bool Moving => keyboardMove || gizmo.IsDragging;
        internal int Axis { get; private set; }=-1;
        private Vector2 previous;
        private Vector3 original,raw;
        private PlateCalibration target;
        private Matrix4x4 basis;
        private Vector3 pivot;
        internal const string Help="G — двигать · X/Y/Z — ось крепления · Shift — точнее · Ctrl — шаг 1 см\nЛКМ/Enter — принять · ПКМ/Esc — отменить · стрелки можно тянуть мышью";

        internal void Begin(PlateCalibration calibration, PlateDisplay plate, Vector2 mouse)
        {
            target = calibration;
            original = raw = PlateDefaults.V(calibration.offset, Vector3.zero);
            basis = plate.OffsetWorldMatrix;
            pivot = plate.transform.position;
            previous = mouse;
            Axis = -1;
            keyboardMove = true;
        }

        internal void Finish(bool cancel)
        {
            if (target != null && cancel) SetOffset(target, original);
            gizmo.CancelDrag();
            keyboardMove = false;
            target = null;
        }
        internal static void SetOffset(PlateCalibration calibration,Vector3 value)
        {calibration.offset[0]=Mathf.Clamp(value.x,-2,2);calibration.offset[1]=Mathf.Clamp(value.y,-2,2);calibration.offset[2]=Mathf.Clamp(value.z,-2,2);}

        internal static Vector3 PointerDelta(Camera camera,Rect viewport,Vector3 origin,Matrix4x4 axes,int axis,Vector2 from,Vector2 to)
        {
            if(axis>=0)
            {
                var direction=axes.MultiplyVector(Unit(axis));
                var projected=(Vector2)(TransformGizmo.Project(camera,origin+direction*.2f,viewport)-TransformGizmo.Project(camera,origin,viewport));
                // Looking straight down an axis: drag vertically to change depth.
                float value=projected.sqrMagnitude<16?-(to.y-from.y)*.002f:Vector2.Dot(to-from,projected)/projected.sqrMagnitude*.2f;
                return Unit(axis)*value;
            }
            var plane=new Plane(camera.transform.forward,origin);float a,b;
            var rayA=TransformGizmo.ScreenRay(camera,from,viewport);var rayB=TransformGizmo.ScreenRay(camera,to,viewport);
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
        private static Quaternion Rotation(PlateDisplay plate)
        {
            var axes = plate.OffsetWorldMatrix;
            return Quaternion.LookRotation(axes.MultiplyVector(Vector3.forward), axes.MultiplyVector(Vector3.up));
        }

        internal int Hit(Camera camera, Rect viewport, PlateDisplay plate, Vector2 pointer) =>
            camera && plate && TransformGizmo.HitsTranslation(camera, plate.transform.position, Rotation(plate), pointer, viewport) ? 0 : -2;

        internal bool Handle(Event e, Camera camera, Rect viewport, PlateDisplay plate, PlateCalibration calibration, bool overUI, bool typing)
        {
            if (!camera || !plate) return false;
            var type = e.type == EventType.Ignore && (Moving || GUIUtility.hotControl == 0) ? e.rawType : e.type;
            if (Moving && ((type == EventType.KeyDown && e.keyCode == KeyCode.Escape) || (type == EventType.MouseDown && e.button == 1)))
            {
                Finish(true);
                e.Use();
                return true;
            }
            if (keyboardMove)
            {
                if (type == EventType.KeyDown)
                {
                    if(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter){Finish(false);e.Use();return true;}
                    int next=e.keyCode==KeyCode.X?0:e.keyCode==KeyCode.Y?1:e.keyCode==KeyCode.Z?2:-1;
                    if(next>=0){Axis=Axis==next?-1:next;previous=e.mousePosition;e.Use();return false;}
                }
                if(type==EventType.MouseDown&&e.button==0){Finish(false);e.Use();return true;}
                if(type==EventType.MouseMove||type==EventType.MouseDrag)
                {Move(camera,viewport,e.mousePosition,e.shift,e.control);e.Use();return true;}
                return false;
            }
            if (!overUI && !typing && viewport.Contains(e.mousePosition) && type == EventType.KeyDown && e.keyCode == KeyCode.G)
            {
                Begin(calibration, plate, e.mousePosition);
                e.Use();
                return false;
            }
            bool dragging = gizmo.IsDragging;
            Vector3? position = gizmo.Draw(camera, plate.transform, overUI, false, false, false, Rotation(plate), out _, out _, guiViewport: viewport);
            if (!dragging && gizmo.IsDragging)
            {
                target = calibration;
                original = PlateDefaults.V(calibration.offset, Vector3.zero);
                basis = plate.OffsetWorldMatrix;
                pivot = plate.transform.position;
            }
            if (!gizmo.IsDragging) target = null;
            if (!position.HasValue) return false;
            var delta = basis.inverse.MultiplyVector(position.Value - pivot) * (e.shift ? .1f : 1f);
            if (e.control) for (int i = 0; i < 3; i++) delta[i] = Mathf.Round(delta[i] * 100f) * .01f;
            SetOffset(calibration, original + delta);
            return true;
        }

        internal void Draw(Camera camera, Rect viewport, PlateDisplay plate)
        {
            if (Event.current.type != EventType.Repaint || !plate) return;
            GUI.Box(new Rect(viewport.x + 12, viewport.yMax - 76, Mathf.Min(650, viewport.width - 24), 64), Help);
        }
    }
}
