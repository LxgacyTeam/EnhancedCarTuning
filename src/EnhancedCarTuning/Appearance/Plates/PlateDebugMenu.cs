using System;
using System.Globalization;
using System.Linq;
using System.IO;
using BepInEx.Configuration;
using BigCityLegacy.UI;
using UnityEngine;

namespace EnhancedCarTuning.Appearance.Plates
{
    internal sealed class PlateDebugMenu : MonoBehaviour
    {
        private ConfigEntry<bool> enabledSetting;
        private ConfigEntry<KeyboardShortcut> shortcut;
        private ConfigFile config;private DateTime configStamp;private float nextConfigCheck;
        private LegacyUIWindow window;
        private PlateState state;private PlateModel before,draft;private PlateSettings appearance;
        private string[] parents, matchingParents;
        private string filter = "", saveStatus = "";
        private int side;
        private bool open, previewPending;
        private readonly LegacyUIScrollView parentScroll = new LegacyUIScrollView(Rect.zero)
        {
            ShowHorizontalScrollbar = false,
            Padding = 4f
        };
        private static readonly string[] FieldLabels =
        {
            "X · влево / вправо, м", "Y · вверх / вниз, м", "Z · вперёд / назад, м",
            "Наклон X, °", "Поворот Y, °", "Вращение Z, °", "Масштаб"
        };
        private readonly string[] fields = new string[FieldLabels.Length];
        private readonly PlateMoveTool move=new PlateMoveTool();
        private readonly Vector3[] corners=new Vector3[4];
        private Rect panelBounds=new Rect(288,72,704,892);
        private static PlateDebugMenu current;
        internal static bool IsOpen=>current&&current.open;
        private PlateDisplay SelectedDisplay=>state?state.DisplayFor(side==0?"front":"rear"):null;
        internal static bool BlocksPointer(Vector2 screen)
        {
            if(!IsOpen)return false;
            var point=new Vector2(screen.x,Screen.height-screen.y);
            if(current.move.Moving||current.panelBounds.Contains(point))return true;
            Camera camera;Rect viewport;
            return current.TryViewport(out camera,out viewport)&&current.move.Hit(camera,viewport,current.SelectedDisplay,point)>=-1;
        }
        internal void Initialize(ConfigFile config)
        {
            this.config=config;
            enabledSetting=config.Bind("PlateDebug","Enabled",false,"Enable the developer plate mount editor in the garage or vehicle preview. Position controls are never added to the player UI.");
            shortcut=config.Bind("PlateDebug","Shortcut",new KeyboardShortcut(KeyCode.F9),"Keyboard shortcut for the developer plate editor.");
            configStamp=File.Exists(config.ConfigFilePath)?File.GetLastWriteTimeUtc(config.ConfigFilePath):DateTime.MinValue;
        }
        private void Update()
        {
            if(enabledSetting==null)return;
            ReloadConfigIfChanged();
            if(open&&(!enabledSetting.Value||!state||SelectedCar()!=state.Car))Close();
            if(shortcut.Value.IsDown())Toggle();
            if(open&&previewPending)Preview();
        }
        private void ReloadConfigIfChanged()
        {
            if(Time.unscaledTime<nextConfigCheck)return;nextConfigCheck=Time.unscaledTime+1;
            try
            {
                if(!File.Exists(config.ConfigFilePath))return;
                var stamp=File.GetLastWriteTimeUtc(config.ConfigFilePath);if(stamp==configStamp)return;
                config.Reload();configStamp=stamp;
            }
            catch(Exception e){Plugin.Warn("Cannot reload plate DEBUG config: "+e.Message);}
        }
        internal static CarControl SelectedCar()
        {
            var garage=CarGarageUI.me;
            if(garage&&garage.gameObject.activeInHierarchy&&garage.car&&garage.car.gameObject.activeInHierarchy)return garage.car;
            var preview=EditCar_Preview.me;
            return preview&&preview.isActiveAndEnabled&&preview.car&&preview.car.gameObject.activeInHierarchy?preview.car:null;
        }
        internal void Toggle()
        {
            if(open){Close();return;}
            if(!enabledSetting.Value){Plugin.Warn("Plate DEBUG is disabled. Set [PlateDebug] Enabled = true in "+config.ConfigFilePath);return;}
            Open();
        }
        private void Open()
        {
            var car=SelectedCar();if(!car){Plugin.Warn("Plate DEBUG: select a car in the garage or its vehicle preview first.");return;}
            state=PlateState.Ensure(car);before=state.Model.Clone();draft=before.Clone();appearance=state.Active.Clone();
            parents = matchingParents = state.ParentPaths();
            side = 0;
            filter = saveStatus = "";
            parentScroll.ScrollPosition = Vector2.zero;
            // Start from the visible format, including a player's square override.
            // Moving it must never silently replace it with the model's long default.
            if(appearance.Front.Shape>=0)draft.front.shape=appearance.Front.Shape;
            if(appearance.Rear.Shape>=0)draft.rear.shape=appearance.Rear.Shape;
            window=new LegacyUIWindow("ECT DEBUG · Номерные знаки",new Rect(300,120,680,832),new LegacyUIWindowOptions { ShowCloseButton=true,ClampToScreen=true });
            open=true;current=this;SyncFields();Preview();
        }
        private void SyncFields()
        { var c=side==0?draft.front:draft.rear;for(int i=0;i<7;i++)fields[i]=(i<3?c.offset[i]:i<6?c.angles[i-3]:c.scale).ToString("0.####",CultureInfo.InvariantCulture); }
        private void Preview()
        {
            previewPending=false;
            var look=appearance.Clone();look.Front.Shape=look.Rear.Shape=-1;
            look.Front.UseModelVisibility=look.Rear.UseModelVisibility=false;look.Front.Visible=look.Rear.Visible=true;
            state.SetModel(draft);state.Preview(look);
            RenderPreview();
        }
        private void RenderPreview()
        {
            var preview=EditCar_Preview.me;
            if(preview&&preview.car==state.Car&&preview.cam&&preview.cam.targetTexture&&!preview.cam.enabled)preview.cam.Render();
        }
        private bool TryViewport(out Camera camera,out Rect viewport)
        {
            camera=null;viewport=default(Rect);if(!state)return false;
            var garage=CarGarageUI.me;var preview=EditCar_Preview.me;
            if((!garage||!garage.gameObject.activeInHierarchy)&&preview&&preview.car==state.Car&&preview.cam)
            {
                camera=preview.cam;var rect=preview.GetComponent<RectTransform>();if(!rect)return false;
                var canvas=preview.GetComponentInParent<Canvas>();var uiCamera=canvas&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
                rect.GetWorldCorners(corners);var a=RectTransformUtility.WorldToScreenPoint(uiCamera,corners[0]);var b=RectTransformUtility.WorldToScreenPoint(uiCamera,corners[2]);
                viewport=new Rect(a.x,Screen.height-b.y,b.x-a.x,b.y-a.y);
            }
            else
            {
                camera=CamCurrent.curView?CamCurrent.curView.unityCam:Cam.me&&Cam.me.currentForPlayer?Cam.me.currentForPlayer.unityCam:Camera.main;
                if(!camera)return false;var r=camera.pixelRect;viewport=new Rect(r.x,Screen.height-r.yMax,r.width,r.height);
            }
            return camera&&viewport.width>1&&viewport.height>1;
        }
        private void OnGUI()
        {
            if(!open||window==null)return;
            var matrix=GUI.matrix;GUI.matrix=Matrix4x4.identity;
            try
            {
                Camera camera;Rect viewport;
                if(TryViewport(out camera,out viewport))
                {
                    var e=Event.current;var name=GUI.GetNameOfFocusedControl();bool typing=name!=null&&name.StartsWith("ECT.PlateDebug.",StringComparison.Ordinal);
                    if(e.type==EventType.MouseDown&&!panelBounds.Contains(e.mousePosition))GUI.FocusControl(null);
                    if(move.Handle(e,camera,viewport,SelectedDisplay,side==0?draft.front:draft.rear,panelBounds.Contains(e.mousePosition),typing))
                    {SyncFields();previewPending=true;}
                }
                if(Event.current.type==EventType.KeyDown&&Event.current.keyCode==KeyCode.Escape)
                {Close();Event.current.Use();return;}
            }
            finally {GUI.matrix=matrix;}
            window.Draw(Draw);
            if(!window.Visible)Close();
        }
        private void Draw(Rect area)
        {
            // LegacyUIWindow supplies an absolute content rectangle. Keep all
            // editor controls inside it while the window moves or UI scales.
            var bounds=window.Rect;var a=GUI.matrix.MultiplyPoint3x4(bounds.position);var b=GUI.matrix.MultiplyPoint3x4(bounds.position+bounds.size);
            panelBounds=new Rect(a.x,a.y,b.x-a.x,b.y-a.y);
            GUI.BeginGroup(area);
            try { DrawContents(new Rect(0,0,area.width,area.height)); }
            finally { GUI.EndGroup(); }
        }
        private void DrawContents(Rect area)
        {
            float w = area.width;
            LegacyUI.Label(new Rect(0, 0, w * .65f, 26), "Модель из гаража: " + draft.id);
            LegacyUI.Label(new Rect(w * .65f, 0, w * .35f, 26), saveStatus);
            if (LegacyUI.TabButton(new Rect(0, 32, w / 2 - 4, 32), "Передний номер", side == 0) && side != 0)
                SelectSide(0);
            if (LegacyUI.TabButton(new Rect(w / 2 + 4, 32, w / 2 - 4, 32), "Задний номер", side == 1) && side != 1)
                SelectSide(1);
            var calibration=side==0?draft.front:draft.rear;string sideName=side==0?"front":"rear";bool changed=false;
            bool enabled=LegacyUI.Toggle(new Rect(0,74,w,28),calibration.enabled,"Показывать этот номер по умолчанию");if(enabled!=calibration.enabled){calibration.enabled=enabled;changed=true;}
            for (int i = 0; i < fields.Length; i++)
            {
                float y = 110 + i * 42;
                float value = i < 3 ? calibration.offset[i] : i < 6 ? calibration.angles[i - 3] : calibration.scale;
                float max = i < 3 ? PlateCalibration.MaxOffset : i < 6 ? PlateCalibration.MaxAngle : PlateCalibration.MaxScale;
                float min = i < 6 ? -max : PlateCalibration.MinScale;
                LegacyUI.Label(new Rect(0, y, 205, 28), FieldLabels[i]);
                float next = LegacyUI.HorizontalSlider(new Rect(210, y + 3, w - 314, 24), value, min, max);

                GUI.SetNextControlName("ECT.PlateDebug.Value" + i);
                string text = LegacyUI.TextField(new Rect(w - 96, y, 96, 28), fields[i]);
                if (text != fields[i])
                {
                    fields[i] = text;
                    if (float.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float typed) &&
                        typed >= min && typed <= max) next = typed;
                }
                else if (next != value)
                    fields[i] = next.ToString("0.####", CultureInfo.InvariantCulture);

                if (next == value) continue;
                if (i < 3) calibration.offset[i] = next;
                else if (i < 6) calibration.angles[i - 3] = next;
                else calibration.scale = next;
                changed = true;
            }
            if(LegacyUI.Button(new Rect(0,412,w,30),"Формат по умолчанию: "+(calibration.shape==0?"Длинный":"Квадратный"))){calibration.shape=1-calibration.shape;changed=true;}
            var mount=draft.mounts.FirstOrDefault(m=>m.side==sideName);string binding=mount?.parentPath??"";
            if (mount == null)
            {
                if (LegacyUI.Button(new Rect(0,451,w,26),"Добавить крепление в корне модели"))
                { state.Reparent(draft,sideName,""); changed=true; }
            }
            else LegacyUI.Label(new Rect(0,451,w,26),"Деталь: "+(binding.Length==0?"Корень модели":binding));
            GUI.SetNextControlName("ECT.PlateDebug.Filter");
            string query = LegacyUI.TextField(new Rect(0, 480, w, 28), filter);
            if (query != filter)
            {
                filter = query;
                matchingParents = parents.Where(path => ParentLabel(path).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
                parentScroll.ScrollPosition = Vector2.zero;
            }

            // Declare the fixed controls before the list, whose row count changes while typing.
            float saveY = area.yMax - 34f;
            if (LegacyUI.GreenButton(new Rect(0, saveY, w, 34), "Сохранить / экспортировать единый конфиг всех авто"))
            {
                try
                {
                    PlateDefaults.SaveModel(draft);before=draft.Clone();
                    foreach(var car in UnityEngine.Resources.FindObjectsOfTypeAll<PlateState>())if(car!=state&&car.Car&&Core.CarIdentity.Name(car.Car)==draft.id)car.SetModel(draft);
                    saveStatus = "Сохранено";
                    Plugin.LogInfo("Plate defaults saved: " + PlateDefaults.ConfigPath);
                }
                catch (Exception e)
                {
                    saveStatus = "Ошибка сохранения · см. лог";
                    Plugin.Warn("Cannot save plate defaults: " + e.Message);
                }
            }

            const float listY = 515f;
            const float rowHeight = 30f;
            parentScroll.ViewRect = new Rect(0, listY, w, Mathf.Max(0f, saveY - listY - 8f));
            float contentWidth = w - parentScroll.ScrollbarSize - parentScroll.ScrollbarSpacing;
            float contentHeight = Mathf.Max(1, matchingParents.Length) * rowHeight + 2f * parentScroll.Padding;
            parentScroll.ContentRect = new Rect(0, 0, contentWidth, contentHeight);
            parentScroll.Draw(content =>
            {
                if (matchingParents.Length == 0)
                    LegacyUI.Label(new Rect(content.x, content.y, content.width, 28), "Детали не найдены");
                for (int i = 0; i < matchingParents.Length; i++)
                {
                    string path = matchingParents[i];
                    var rect = new Rect(content.x, content.y + i * rowHeight, content.width, 28);
                    if (!LegacyUI.TabButton(rect, ParentLabel(path), mount != null && path == binding)) continue;
                    state.Reparent(draft, sideName, path);
                    changed = true;
                }
            });

            // Apply the final draft in Update, before the next vehicle render.
            if (changed) previewPending = true;
        }

        private static string ParentLabel(string path) => path.Length == 0 ? "Корень модели" : path;

        private void SelectSide(int value)
        {
            GUI.FocusControl(null);
            side = value;
            SyncFields();
        }
        private void Close()
        { move.Finish(true);if(state){state.Preview(appearance);state.SetModel(before);RenderPreview();}open=false;previewPending=false;window?.Close();state=null;draft=null;before=null;if(current==this)current=null; }
        private void OnDisable(){if(open)Close();}
        private void OnDestroy(){if(open)Close();}
    }
}
