using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
namespace EnhancedCarTuning.Appearance.UI
{
    internal static class NativePlateScrollbar
    {
        internal static Scrollbar Create(Transform parent)
        {
            var native=UnityEngine.Resources.FindObjectsOfTypeAll<MenuSroll_Bar>()
                .Where(bar=>bar && bar.handelPos && bar.GetComponentInParent<MenuSroll_Area>() && !bar.GetComponentInParent<MenuSroll_Area>().isHorizontal)
                .OrderByDescending(bar=>bar.GetComponentInParent<MenuEsc>()!=null).FirstOrDefault();
            if(native)
            {
                var clone=Object.Instantiate(native.gameObject,parent,false);clone.name="ECT.FlagScrollbar";
                var handle=clone.GetComponent<MenuSroll_Bar>().handelPos;
                foreach(var behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))
                    if(behaviour && !(behaviour is UIBehaviour)){behaviour.enabled=false;Object.DestroyImmediate(behaviour);}
                var bar=clone.AddComponent<Scrollbar>();
                handle.rectTransform.pivot=new Vector2(.5f,.5f);
                handle.rectTransform.anchorMin=Vector2.zero;handle.rectTransform.anchorMax=Vector2.one;
                handle.rectTransform.offsetMin=handle.rectTransform.offsetMax=Vector2.zero;
                bar.handleRect=handle.rectTransform;bar.targetGraphic=handle;bar.direction=Scrollbar.Direction.BottomToTop;
                bar.navigation=new Navigation{mode=Navigation.Mode.None};bar.gameObject.SetActive(true);
                return bar;
            }
            var source=UnityEngine.Resources.FindObjectsOfTypeAll<Scrollbar>()
                .Where(bar=>bar && !bar.transform.IsChildOf(parent.root) &&
                    (bar.direction==Scrollbar.Direction.BottomToTop || bar.direction==Scrollbar.Direction.TopToBottom))
                .OrderByDescending(bar=>bar.GetComponentInParent<MenuEsc>()!=null).FirstOrDefault();
            // Garage UI and settings may share the same root; allow other native bars there.
            if(!source)source=UnityEngine.Resources.FindObjectsOfTypeAll<Scrollbar>().FirstOrDefault(bar=>bar && !bar.name.StartsWith("ECT.") && bar.handleRect &&
                (bar.direction==Scrollbar.Direction.BottomToTop || bar.direction==Scrollbar.Direction.TopToBottom));
            Scrollbar result;
            if(source)
            {
                var clone=Object.Instantiate(source.gameObject,parent,false);clone.name="ECT.FlagScrollbar";
                result=clone.GetComponent<Scrollbar>();
                foreach(var behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))
                    if(behaviour && !(behaviour is UIBehaviour)){behaviour.enabled=false;Object.DestroyImmediate(behaviour);}
            }
            else
            {
                var root=PlateGarageView.Box("ECT.FlagScrollbar",parent,0,0,9,100);
                result=root.gameObject.AddComponent<Scrollbar>();
                var handle=PlateGarageView.Box("Handle",root,0,0,9,50).gameObject.AddComponent<Image>();
                handle.color=new Color(.7f,.7f,.7f);result.handleRect=handle.rectTransform;result.targetGraphic=handle;
                Plugin.Warn("Native vertical scrollbar unavailable; using fallback for plate flags.");
            }
            result.onValueChanged=new Scrollbar.ScrollEvent();result.direction=Scrollbar.Direction.BottomToTop;
            result.navigation=new Navigation{mode=Navigation.Mode.None};result.interactable=true;result.gameObject.SetActive(true);
            return result;
        }
    }
}
