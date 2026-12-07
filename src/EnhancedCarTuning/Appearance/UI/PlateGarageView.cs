using System;
using System.Collections.Generic;
using EnhancedCarTuning.Appearance.Plates;
using EnhancedCarTuning.UI;
using EnhancedCarTuning.Wheels.UI;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace EnhancedCarTuning.Appearance.UI
{
    internal sealed class PlateGarageView : IDisposable
    {
        private sealed class FlagRow { internal int Index;internal MenuButtonGroup Button;internal RawImage Image; }
        private readonly CarGarageUI garage;private readonly PlateSession session;
        private readonly List<MenuButtonGroup> buttons=new List<MenuButtonGroup>();
        private readonly List<FlagRow> flagRows=new List<FlagRow>();private readonly List<Image> markers=new List<Image>();
        private readonly Vector3[] corners=new Vector3[4];
        private RectTransform root,panel,flagPanel,viewport,content;private ScrollRect scroll;
        private MenuFocusManager focus;private MenuGroup group;private InputField input;
        private MenuButtonGroup flagButton,visible,font,shape;private RawImage selectedFlag;
        private int target;private bool syncing,listOpen;
        private GameObject ownEvents;private VinylInputModule ownInput;private RectTransform scrollbarRect;private bool draggingScrollbar;
        private EventSystem pendingEvents;private Vector2 focusPosition;private bool focusPending;
        private PlateLook Look => target==2?session.State.Active.Rear:session.State.Active.Front;
        internal bool IsTyping => input&&input.gameObject.activeInHierarchy&&(input.isFocused||focusPending);
        internal bool IsOpen => root&&root.gameObject.activeInHierarchy;
        internal void SyncImported()=>Sync();
        internal PlateGarageView(CarGarageUI garage,PlateSession session) { this.garage=garage;this.session=session; }
        internal void Build()
        {
            root=NativeMenuFactory.Rect("ECT.PlateControls",garage.transform,1920,1080);root.gameObject.SetActive(false);
            var template=garage.root.Find("Main/Paint").GetComponent<MenuButtonGroup>();
            focus=root.gameObject.AddComponent<MenuFocusManager>();if(template.focusManger)focus.saveSettingsTo=template.focusManger.saveSettingsTo;
            group=root.gameObject.AddComponent<MenuGroup>();group.alighContent=MenuGroup.AlignType.None;group.disable_manualy=new MenuGroup[0];
            panel=Box("ECT.Plates",root,1508,114,412,966);NativePanelBackground.Attach(panel,garage);
            using(var factory=new NativeMenuFactory(garage,template))
            {
                string[] tabs={"ВСЕ","ПЕРЕД","ЗАД"};
                for(int i=0;i<3;i++)
                {
                    int selected=i;var b=Button(factory,"Target"+i,panel,tabs[i],25+i*122,32,122,70,()=>{Flush();target=selected;Sync();});b.text.ui.fontSize=b.text.ui.resizeTextMaxSize=26;
                    var marker=Box("Selected",b.transform,0,66,122,4).gameObject.AddComponent<Image>();marker.color=Color.green;marker.raycastTarget=false;markers.Add(marker);
                }
                flagButton=Button(factory,"Flag",panel,"",25,118,106,52,()=>{listOpen=!listOpen;RefreshFlags();});
                selectedFlag=Box("FlagImage",flagButton.transform,7,8,52,36).gameObject.AddComponent<RawImage>();selectedFlag.raycastTarget=false;
                Fit(flagButton.text.ui.rectTransform,.60f,.05f,.99f,.95f);flagButton.text.ui.fontSize=flagButton.text.ui.resizeTextMaxSize=24;
                input=NativeTextField.Create("ECT.PlateTextInput",panel,"ТЕКСТ НОМЕРА",PlateLook.TextLimit);Place((RectTransform)input.transform,141,118,246,52);
                input.onEndEdit.AddListener(_=>Flush());
                input.onValueChanged.AddListener(_=>Flush());
                input.onValidateInput=null;
                input.textComponent.font=UnityEngine.Resources.GetBuiltinResource<Font>("Arial.ttf");input.textComponent.color=Color.white;input.textComponent.fontSize=32;
                if(input.targetGraphic)input.targetGraphic.color=new Color(.14f,.16f,.17f,1);
                Label(panel,"ОТОБРАЖЕНИЕ:",25,180,360,34,flagButton.text.ui);
                visible=Selector(factory,"Visible",218,()=>{bool next=!EffectiveVisible();session.Edit(target,p=>{p.Visible=next;p.UseModelVisibility=false;});});
                Label(panel,"ШРИФТ:",25,282,360,34,flagButton.text.ui);
                font=Selector(factory,"Font",322,()=>{int next=(Look.Font+1)%PlateFonts.Names.Length;session.Edit(target,p=>p.Font=next);});
                Label(panel,"ФОРМА:",25,394,360,34,flagButton.text.ui);
                shape=Selector(factory,"Shape",434,()=>{int next=1-ResolvedShape();session.Edit(target,p=>p.Shape=next);});
                Button(factory,"Reset",panel,"СБРОСИТЬ",52,899,300,50,()=>{Flush();session.Reset(target);Sync();});
                BuildFlags(factory);
            }
            Sync();
        }
        private int ResolvedShape() => Look.Shape<0?(target==2?session.State.Model.rear.shape:session.State.Model.front.shape):Look.Shape;
        private bool EffectiveVisible()=>Look.UseModelVisibility?(target==2?session.State.Model.rear.enabled:session.State.Model.front.enabled):Look.Visible;
        private MenuButtonGroup Selector(NativeMenuFactory factory,string name,float y,Action action)
        {
            var b=Button(factory,name,panel,"",27,y,366,55,()=>{Flush();action();Sync();});
            foreach(bool left in new[]{true,false})
            { var r=Box("Arrow",b.transform,left?10:340,17,16,20);var a=r.gameObject.AddComponent<WheelSwitchArrow>();a.Left=left;a.color=Color.white;a.raycastTarget=false; }
            Fit(b.text.ui.rectTransform,.12f,.1f,.88f,.9f);return b;
        }
        private void BuildFlags(NativeMenuFactory factory)
        {
            flagPanel=Box("ECT.FlagPicker",root,1278,138,230,912);NativePanelBackground.Attach(flagPanel,garage);
            viewport=Box("Viewport",flagPanel,8,8,214,896);viewport.gameObject.AddComponent<RectMask2D>();
            var hit=viewport.gameObject.AddComponent<Image>();hit.color=new Color(0,0,0,.01f);
            content=Box("Content",viewport,0,0,202,PlateFlags.All.Count*70);
            scroll=flagPanel.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=42;
            scroll.onValueChanged.AddListener(_=>RefreshFlags());
            var scrollbar=NativePlateScrollbar.Create(flagPanel);
            scrollbarRect=(RectTransform)scrollbar.transform;
            Place(scrollbarRect,217,4,9,904);scroll.verticalScrollbar=scrollbar;
            // Reuse a small row pool even when the flag directory has hundreds of entries.
            for(int i=0;i<14;i++)
            {
                var row=new FlagRow();row.Button=Button(factory,"FlagRow"+i,content,"",0,i*70,202,68,()=>{var chosen=PlateFlags.All[row.Index];session.Edit(target,p=>p.Flag=chosen.Id);listOpen=false;Sync();});
                row.Button.maskArea=viewport.GetComponent<MenuMaskArea>()??viewport.gameObject.AddComponent<MenuMaskArea>();
                row.Image=Box("Image",row.Button.transform,8,8,72,48).gameObject.AddComponent<RawImage>();row.Image.raycastTarget=false;
                Fit(row.Button.text.ui.rectTransform,.44f,.05f,.98f,.95f);row.Button.text.ui.fontSize=row.Button.text.ui.resizeTextMaxSize=27;row.Button.text.ui.alignment=TextAnchor.MiddleLeft;flagRows.Add(row);
            }
            flagPanel.gameObject.SetActive(false);
        }
        private void RefreshFlags()
        {
            if(!flagPanel)return;flagPanel.gameObject.SetActive(IsOpen&&listOpen);if(!listOpen)return;
            int first=Mathf.Max(0,Mathf.FloorToInt(content.anchoredPosition.y/70));
            for(int i=0;i<flagRows.Count;i++)
            {
                var row=flagRows[i];row.Index=first+i;bool valid=row.Index<PlateFlags.All.Count;row.Button.gameObject.SetActive(valid);if(!valid)continue;
                var f=PlateFlags.All[row.Index];Place((RectTransform)row.Button.transform,0,row.Index*70,202,68);
                row.Image.texture=PlateFlags.Texture(f);row.Image.enabled=row.Image.texture;
                NativeMenuFactory.SetLabel(row.Button.text.ui,f.Id=="__noflag"?"БЕЗ ФЛАГА":f.Region);
            }
        }
        internal void Flush()
        {
            if(syncing||!input)return;
            // An empty mixed value remains untouched until the user actually edits it.
            if(input.text==shownText)return;
            string value=PlateLook.CleanText(input.text);session.Edit(target,p=>p.Text=value);shownText=value;if(input.text!=value&&!input.isFocused)input.text=value;
        }
        private string shownText;
        private void Sync()
        {
            if(!input)return;syncing=true;
            try
            {
                var look=Look;shownText=target==0&&session.State.Active.Front.Text!=session.State.Active.Rear.Text?"":look.Text;input.text=shownText;
                var flag=PlateFlags.Find(look.Flag);selectedFlag.texture=PlateFlags.Texture(flag);selectedFlag.enabled=selectedFlag.texture;
                NativeMenuFactory.SetLabel(flagButton.text.ui,flag.Id=="__noflag"?"—":flag.Region);
                NativeMenuFactory.SetLabel(visible.text.ui,EffectiveVisible()?"ВКЛЮЧЕНО":"ВЫКЛЮЧЕНО");
                NativeMenuFactory.SetLabel(font.text.ui,PlateFonts.Names[look.Font]);NativeMenuFactory.SetLabel(shape.text.ui,ResolvedShape()==0?"ДЛИННЫЙ":"КВАДРАТНЫЙ");
                for(int i=0;i<markers.Count;i++)markers[i].gameObject.SetActive(i==target);
                RefreshFlags();
            }
            finally { syncing=false; }
        }
        internal void Refresh(bool open)
        {
            if(!root)return;bool buying=MenuBuy.me&&MenuBuy.me.gameObject.activeInHierarchy;
            bool show=open&&!buying;if(IsOpen&&!show){Flush();listOpen=false;focusPending=false;input.DeactivateInputField();}
            bool changed=root.gameObject.activeSelf!=show;root.gameObject.SetActive(show);if(!show)return;
            if(GameUI.me)CanvasAspectLayout.Apply(root,garage.transform as RectTransform,GameUI.me.rectUI,corners);
            foreach(var b in buttons)if(b)b.nowButtonDissabe=!session.CanEdit;input.interactable=session.CanEdit;
            HandleInput();HandleFlagScroll();focus.enabled=!IsTyping;if(changed)Sync();RefreshFlags();
        }
        private void HandleInput()
        {
            if(!Input.GetMouseButtonDown(0))
            { if(focusPending&&pendingEvents&&pendingEvents.currentInputModule){focusPending=false;SelectInput(pendingEvents,focusPosition);}return; }
            if(!((RectTransform)input.transform).isMouseIntersect(Input.mousePosition))
            {focusPending=false;if(input.isFocused){input.DeactivateInputField();Flush();}return;}
            var events=EventSystem.current;
            if(!events){ownEvents=new GameObject("ECT.PlateInputEvents",typeof(EventSystem));events=ownEvents.GetComponent<EventSystem>();EventSystem.current=events;}
            if(!events.currentInputModule&&!ownInput)ownInput=events.gameObject.AddComponent<VinylInputModule>();
            if(!events.currentInputModule){focusPending=true;pendingEvents=events;focusPosition=Input.mousePosition;return;}
            SelectInput(events,Input.mousePosition);
        }
        private void SelectInput(EventSystem events,Vector2 position)
        { events.SetSelectedGameObject(input.gameObject);var pointer=new PointerEventData(events){position=position,button=PointerEventData.InputButton.Left};input.OnPointerDown(pointer);input.OnPointerClick(pointer);input.ActivateInputField(); }
        private void HandleFlagScroll()
        {
            if(!listOpen)return;float maximum=Mathf.Max(0,content.rect.height-viewport.rect.height);
            float y=content.anchoredPosition.y;
            if(flagPanel.isMouseIntersect(Input.mousePosition))y-=Input.mouseScrollDelta.y*70;
            if(Input.GetMouseButtonDown(0)&&scrollbarRect.isMouseIntersect(Input.mousePosition))draggingScrollbar=true;
            if(!Input.GetMouseButton(0))draggingScrollbar=false;
            if(draggingScrollbar)y=(1-Mathf.Clamp01(scrollbarRect.MouseToLocal(Input.mousePosition).y))*maximum;
            content.anchoredPosition=new Vector2(0,Mathf.Clamp(y,0,maximum));scroll.velocity=Vector2.zero;
        }
        internal bool ContainsPointer() => IsOpen&&(panel.isMouseIntersect(Input.mousePosition)||flagPanel.gameObject.activeSelf&&flagPanel.isMouseIntersect(Input.mousePosition));
        private MenuButtonGroup Button(NativeMenuFactory factory,string name,Transform parent,string label,float x,float y,float w,float h,Action action)
        {
            var b=factory.Button("ECT.Plate."+name,parent,label,"",action:()=>{if(session.CanEdit)action();});b._focusManger=focus;b.manualGroup=group;b.isStaickPos=true;buttons.Add(b);
            Prepare(b);FlatBackground(b,name.StartsWith("FlagRow",StringComparison.Ordinal));Place((RectTransform)b.transform,x,y,w,h);b.gameObject.SetActive(true);return b;
        }
        private static void FlatBackground(MenuButtonGroup button,bool transparent)
        {
            var native=button.GetComponent<Graphic>();if(native)native.enabled=false;
            var background=Box("ECT.FlatBackground",button.transform,0,0,1,1).gameObject.AddComponent<Image>();
            background.transform.SetAsFirstSibling();Fit(background.rectTransform,0,0,1,1);
            background.color=transparent?Color.clear:new Color(.21f,.27f,.29f,1);background.raycastTarget=false;
        }
        internal static void Prepare(MenuButtonGroup b)
        {
            var t=b.text.ui;t.transform.SetParent(b.transform,false);
            foreach(var g in b.GetComponentsInChildren<Graphic>(true))if(g!=t&&g.transform!=b.transform)g.gameObject.SetActive(false);
            t.gameObject.SetActive(true);t.enabled=true;t.raycastTarget=false;t.fontSize=t.resizeTextMaxSize=32;t.resizeTextMinSize=16;t.resizeTextForBestFit=true;t.alignment=TextAnchor.MiddleCenter;Fit(t.rectTransform,.06f,.08f,.94f,.92f);
        }
        internal static RectTransform Box(string n,Transform p,float x,float y,float w,float h) { var r=NativeMenuFactory.Rect(n,p,w,h);Place(r,x,y,w,h);return r; }
        internal static void Place(RectTransform r,float x,float y,float w,float h) { r.localScale=Vector3.one;r.sizeDelta=new Vector2(w,h);NativeMenuFactory.Place(r,x,y); }
        internal static void Fit(RectTransform r,float x,float y,float xx,float yy) => WheelSelectorView.Fit(r,x,y,xx,yy);
        internal static Text Label(Transform p,string text,float x,float y,float w,float h,Text source)
        { var t=Box(text,p,x,y,w,h).gameObject.AddComponent<Text>();t.font=source.font;t.fontSize=27;t.color=Color.white;t.alignment=TextAnchor.MiddleLeft;t.raycastTarget=false;NativeMenuFactory.SetLabel(t,text);return t; }
        public void Dispose() { foreach(var b in buttons)NativeMenuFactory.RemoveButton(b);buttons.Clear();if(ownInput)UnityEngine.Object.Destroy(ownInput);if(ownEvents)UnityEngine.Object.Destroy(ownEvents);if(root){root.gameObject.SetActive(false);UnityEngine.Object.Destroy(root.gameObject);} }
    }
}
