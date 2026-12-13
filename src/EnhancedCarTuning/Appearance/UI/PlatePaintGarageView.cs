using System;
using System.Collections.Generic;
using EnhancedCarTuning.Appearance.Plates;
using EnhancedCarTuning.UI;
using EnhancedCarTuning.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace EnhancedCarTuning.Appearance.UI
{
    internal sealed class PlatePaintGarageView : IDisposable
    {
        private readonly CarGarageUI garage;private readonly PlateSession session;
        private readonly List<MenuButtonGroup> buttons=new List<MenuButtonGroup>();private readonly List<Image> selectedMarkers=new List<Image>();
        private readonly List<Image> swatches=new List<Image>();
        private readonly Vector3[] corners=new Vector3[4];private RectTransform root,panel,colors,preceding;private MenuButtonGroup entry;
        private RectTransform categoryTemplate,sampleRoot;private Image[] categorySamples;
        private MenuColorPicker picker;private Color last;private int selected;private bool syncing;
        internal RectTransform Entry => entry?(RectTransform)entry.transform:null;
        internal bool IsOpen => picker&&picker.gameObject.activeInHierarchy&&(!picker.top_panel||picker.top_panel.cur==picker);
        internal PlatePaintGarageView(CarGarageUI garage,PlateSession session,RectTransform preceding) { this.garage=garage;this.session=session;this.preceding=preceding; }
        internal void Build()
        {
            colors=garage.root.Find("ECT.Colors_menu") as RectTransform;var template=garage.root.Find("Main/Paint").GetComponent<MenuButtonGroup>();
            root=NativeMenuFactory.Rect("ECT.PlatePaint",garage.transform,1920,1080);root.gameObject.SetActive(false);
            panel=PlateGarageView.Box("Parts",root,1508,114,412,966);NativePanelBackground.Attach(panel,garage);
            var focus=root.gameObject.AddComponent<MenuFocusManager>();if(template.focusManger)focus.saveSettingsTo=template.focusManger.saveSettingsTo;
            var group=root.gameObject.AddComponent<MenuGroup>();group.alighContent=MenuGroup.AlignType.None;group.disable_manualy=new MenuGroup[0];
            using(var factory=new NativeMenuFactory(garage,template))
            {
                var existing=colors.Find("ECT.GlassPaint");
                if(!existing)throw new InvalidOperationException("Existing window paint category is unavailable.");
                categoryTemplate=(RectTransform)existing;
                using(var categoryFactory=new NativeMenuFactory(garage,existing.GetComponent<MenuButtonGroup>()))
                    entry=categoryFactory.Button("ECT.PlatePaintEntry",colors,"НОМЕР","",action:OpenPicker);
                var inheritedIcon = entry.transform.Find("Image");
                if (inheritedIcon) inheritedIcon.gameObject.SetActive(false);
                entry.isStaickPos=true;
                sampleRoot=(RectTransform)entry.transform.Find("ECT.GlassSamples");
                categorySamples=sampleRoot.GetComponentsInChildren<Image>(true);
                if(categorySamples.Length<3)throw new InvalidOperationException("Window paint category samples are missing.");
                for(int extra=3;extra<categorySamples.Length;extra++)UnityEngine.Object.DestroyImmediate(categorySamples[extra].gameObject);
                entry.gameObject.SetActive(session.State.Supported);
                string[] names={"РАМКА","ФОН","ТЕКСТ"};
                for(int i=0;i<3;i++)
                {
                    int part=i;var b=factory.Button("ECT.PlatePaint."+part,panel,names[i],"",action:()=>{FlushPicker();selected=part;Sync();});b.isStaickPos=true;b._focusManger=focus;b.manualGroup=group;PlateGarageView.Prepare(b);b.text.ui.fontSize=b.text.ui.resizeTextMaxSize=36;
                    PlateGarageView.Place((RectTransform)b.transform,12,106+i*108,388,100);PlateGarageView.Fit(b.text.ui.rectTransform,.13f,.1f,.73f,.9f);b.text.ui.alignment=TextAnchor.MiddleLeft;b.gameObject.SetActive(true);buttons.Add(b);
                    var sample=PlateGarageView.Box("Color",b.transform,292,22,56,56).gameObject.AddComponent<Image>();sample.raycastTarget=false;swatches.Add(sample);
                    var marker=PlateGarageView.Box("Selected",b.transform,26,8,6,84).gameObject.AddComponent<Image>();marker.color=new Color(.05f,.90f,.13f,1);marker.raycastTarget=false;selectedMarkers.Add(marker);
                    var miniature=categorySamples[i];miniature.gameObject.SetActive(true);swatches.Add(miniature);
                }
            }
            Layout();
        }
        private Color ColorOf(PlateLook look,int part) => part==0?look.Frame:part==1?look.Background:look.Ink;
        private void OpenPicker()
        {
            if(!session.State.Supported||!session.CanEdit||!colors.gameObject.activeInHierarchy||MenuBuy.me&&MenuBuy.me.gameObject.activeInHierarchy)return;
            if(IsOpen)return;
            garage.GetComponent<GarageTuningPanel>()?.CloseGlassEditors(null);garage.GetComponent<GarageTuningPanel>()?.FlushBodyPaint();
            if(garage.bodyColor.Created)garage.bodyColor.Created.gameObject.SetActive(false);
            garage.bodyColor.picker.gameObject.SetActive(false);
            picker=UnityEngine.Object.Instantiate(garage.bodyColor.picker,GameUI.me.rectUI);picker.name="ECT.PlateColorPicker";picker.set_text=ECTLocalization.T("ПОКРАСКА НОМЕРА");picker.gameObject.SetActive(true);
            picker.SetMettalicEdit(false);picker.gloss.gameObject.SetActive(false);picker.opacity.gameObject.SetActive(false);ColorPickerHex.Attach(picker);
            Sync();picker.eventUp=FlushPicker;root.gameObject.SetActive(true);Layout();
        }
        private void Sync() { last=ColorOf(session.State.Active.Front,selected);if(picker){syncing=true;try{picker.SetColor(last);}finally{syncing=false;}} }
        internal void FlushPicker()
        {
            if(!picker||syncing)return;var color=picker.GetColor();color.a=1;if(color==last)return;
            if(!session.CanEdit){Sync();return;}
            session.Edit(0,p=>{if(selected==0)p.Frame=color;else if(selected==1)p.Background=color;else p.Ink=color;});last=color;
        }
        internal void Refresh()
        {
            if(!entry)return;entry.gameObject.SetActive(session.State.Supported);if(!session.State.Supported){CloseEditor();return;}Layout();for(int i=0;i<swatches.Count;i++)swatches[i].color=ColorOf(session.State.Active.Front,i/2);
            entry.nowButtonDissabe=!session.CanEdit;
            if(!picker){root.gameObject.SetActive(false);return;}
            FlushPicker();bool bodyOpen=garage.bodyColor.Created&&garage.bodyColor.Created.gameObject.activeInHierarchy;
            // Opening the native picker hides CarGarageUI.root through
            // ChangeNowActive(false). The colors page is still selected, so
            // inspect its own active flag rather than the hidden ancestors.
            if(!garage.gameObject.activeInHierarchy||!colors.gameObject.activeSelf||!IsOpen||bodyOpen||MenuBuy.me&&MenuBuy.me.gameObject.activeInHierarchy){CloseEditor();return;}
            root.gameObject.SetActive(true);for(int i=0;i<buttons.Count;i++){buttons[i].nowButtonDissabe=!session.CanEdit;buttons[i].text.ui.color=Color.white;selectedMarkers[i].gameObject.SetActive(i==selected);}
        }
        private void Layout()
        {
            if(root&&GameUI.me)CanvasAspectLayout.Apply(root,garage.transform as RectTransform,GameUI.me.rectUI,corners);
            if(!entry)return;var before=preceding&&preceding.gameObject.activeSelf?preceding:(RectTransform)garage.bodyColor.transform;
            NativeMenuFactory.CopyRect(categoryTemplate,Entry);Entry.anchoredPosition=before.anchoredPosition-new Vector2(0,before.rect.height+12);
            float side=Mathf.Min(56,(sampleRoot.rect.width-16)/3);
            if(side>0)for(int i=0;i<3;i++)PlateGarageView.Place(categorySamples[i].rectTransform,i*(side+8),0,side,side);
        }
        internal bool ContainsPointer() => IsOpen&&(panel.isMouseIntersect(Input.mousePosition)||picker.panel.rectTransform.isMouseIntersect(Input.mousePosition));
        internal void CloseEditor()
        {
            if(picker){FlushPicker();picker.eventUp=null;if(garage&&garage.gameObject.activeInHierarchy&&picker.top_panel&&picker.top_panel.cur==picker)picker.top_panel.BackPressed();picker.gameObject.SetActive(false);UnityEngine.Object.Destroy(picker.gameObject);}picker=null;if(root)root.gameObject.SetActive(false);
        }
        public void Dispose() { CloseEditor();foreach(var b in buttons)NativeMenuFactory.RemoveButton(b);NativeMenuFactory.RemoveButton(entry);if(root)UnityEngine.Object.Destroy(root.gameObject); }
    }
}
