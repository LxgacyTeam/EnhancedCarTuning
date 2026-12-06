using System.Xml;
using EnhancedCarTuning.Appearance.Plates;
using HarmonyLib;

namespace EnhancedCarTuning.Patches
{
    [HarmonyPatch(typeof(Nuligine),"UpEsc")]
    internal static class PlateDebugEscapePatch
    { private static bool Prefix()=>!(PlateDebugMenu.IsOpen&&UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Escape)); }

    [HarmonyPatch(typeof(Control),"OnEnable")]
    internal static class PlateCarEnabledPatch
    { private static void Postfix(Control __instance) { if(__instance is CarControl car)PlateState.Ensure(car)?.RefreshNow(true); } }

    [HarmonyPatch(typeof(EditCar_Preview),"CrateCarGO")]
    internal static class PlatePreviewReadyPatch
    { private static void Postfix(EditCar_Preview __instance) { if(__instance.car)PlateState.Ensure(__instance.car)?.RefreshNow(true); } }

    [HarmonyPatch(typeof(Control),"EventAllMeshesLoaded")]
    internal static class PlateCarMeshesReadyPatch
    { private static void Postfix(Control __instance) { if(__instance is CarControl car)PlateState.Ensure(car)?.RefreshNow(true); } }

    [HarmonyPatch(typeof(CarMaterial),"SaveLoad")]
    internal static class PlateSavePatch
    {
        private static void Postfix(CarMaterial __instance,XmlElement __0,bool __1)
        {
            var car=__instance.car?__instance.car:__instance.GetComponent<CarControl>();if(!car)return;
            if(!__1&&VinylPortBridge.IsApplyingPaint(car))return;
            var state=PlateState.Ensure(car);
            if(__1){PlateXml.Write(__0,state.SerializePreview?state.Active:state.Committed);return;}
            if(!PlateXml.TryRead(__0,out var settings)){Plugin.Warn("Invalid plate XML; restoring default appearance.");settings=new PlateSettings();}
            state.Commit(settings);
        }
    }
}
