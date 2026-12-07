using EnhancedCarTuning.Appearance.Plates;
using HarmonyLib;
namespace EnhancedCarTuning.Patches
{
    // XML is the existing server-authoritative SyncVar/BCL overlay channel.
    // Apply after the entire load, including deferred spawns and pooled cars.
    [HarmonyPatch(typeof(CarSaveLoad),"LoadXml")]
    internal static class PlateNetworkLoadPatch
    {
        private static void Postfix(CarSaveLoad __instance,string __0)
        {
            var car=__instance.car;
            if(!car || VinylPortBridge.IsApplyingPaint(car))return;
            if(!PlateXml.TryRead(__0,out var settings)){Plugin.Warn("Rejected invalid plate XML during vehicle load.");return;}
            var state=PlateState.Ensure(car);
            if(!state.Committed.Equals(settings))state.Commit(settings);
            state.RefreshNow(true);
        }
    }
}
