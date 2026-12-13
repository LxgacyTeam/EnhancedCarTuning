using System;
using System.Collections.Generic;
using System.Xml;
using EnhancedCarTuning.Appearance.Glass;
using EnhancedCarTuning.Appearance.Vinyls;
using HarmonyLib;
using UnityEngine;

namespace EnhancedCarTuning.Patches
{
    [HarmonyPatch(typeof(CarPaintItems), "SaveLoad")]
    internal static class GlassPrototypeSavePatch
    {
        private static void Prefix(CarPaintItems __instance, XmlElement _el, bool isSave,
            out List<SvgVinylCatalog.Entry> __state)
        {
            __state = null;
            if (isSave) return;
            try { __state = SvgVinylCatalog.RegisterCar(_el); }
            catch (Exception error) { Plugin.Warn("Cannot read embedded SVG vinyls: " + error.Message); }
            __instance.items.RemoveAll(GlassPrototypeState.IsGlass);
            __instance.GetComponent<GlassPrototypeState>()?.Reset();
        }
        private static void Postfix(CarPaintItems __instance, XmlElement _el, bool isSave,
            List<SvgVinylCatalog.Entry> __state)
        {
            if (!isSave)
            {
                GlassPrototypeXml.Read(__instance, _el);
                GC.KeepAlive(__state);
                return;
            }
            GlassPrototypeXml.Write(__instance, _el);
            if (_el == null) return;
            var sources = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var item in __instance.items)
            {
                if (!SvgVinylXml.IsReference(item.spriteName) || sources.ContainsKey(item.spriteName)) continue;
                string source = SvgVinylCatalog.Source(item.spriteInfo);
                if (source != null) sources.Add(item.spriteName, source);
            }
            SvgVinylXml.WriteAssets(_el, id => sources.TryGetValue(id, out var source) ? source : null);
        }
    }
    [HarmonyPatch(typeof(CarPaintItems.Item), "Clone")]
    internal static class GlassPrototypeItemClonePatch
    {
        private static void Postfix(CarPaintItems.Item __instance, CarPaintItems.Item __result)
        { GlassPrototypeState.SetGlass(__result, GlassPrototypeState.IsGlass(__instance)); }
    }
    [HarmonyPatch(typeof(CarPaintItems), "Clone")]
    internal static class GlassPrototypeClonePatch
    {
        private static void Postfix(CarPaintItems __instance, CarPaintItems.Item of, CarPaintItems.Item __result)
        {
            if (!GlassPrototypeState.IsGlass(of)) return;
            GlassPrototypeState.SetGlass(__result, true);
            __instance.needDraw = true;
        }
    }
    [HarmonyPatch(typeof(CarPaintItems.Item), "isHaveChanges")]
    internal static class GlassPrototypeChangesPatch
    {
        private static void Postfix(CarPaintItems.Item __instance, CarPaintItems.Item w, ref bool __result)
        { __result |= GlassPrototypeState.IsGlass(__instance) != GlassPrototypeState.IsGlass(w); }
    }
    [HarmonyPatch(typeof(Paint2Texture), "Update")]
    internal static class GlassVinylPreviewPatch
    {
        private static bool Prefix(Paint2Texture __instance, out CarGarageUI __state)
        {
            __state = __instance.GetComponentInParent<CarGarageUI>();
            return __state && __state.car && __state.carPaint && __state.car.tr_view;
        }

        private static void Postfix(Paint2Texture __instance, CarGarageUI __state, bool __runOriginal)
        {
            if (!__runOriginal || !__instance.boxPreview) return;
            bool hide = __state && GlassPrototypeState.IsGlass(__state.editItem);
            var preview = __instance.GetComponent<GlassVinylPreview>();
            if (!preview && hide) preview = __instance.gameObject.AddComponent<GlassVinylPreview>();
            if (preview) preview.Refresh(__instance.boxPreview, hide);
        }
    }

    [HarmonyPatch(typeof(CarGarageUI), "UpPaint")]
    internal static class GlassVinylBlinkPatch
    {
        private static void Prefix(CarGarageUI __instance)
        {
            if (GlassPrototypeState.IsGlass(__instance.editItem)) __instance.paintTimeChange = 0f;
        }
    }

    [HarmonyPatch(typeof(CarWindow), "CheckCameraInside")]
    internal static class GlassInteriorTintPatch
    {
        private static void Postfix(CarWindow __instance)
        {
            var car = __instance.car;
            if (!car || !car.isContainUser() || !Cam.me || !Cam.me.isFirstPerson || !car.paintItems) return;
            var state = car.paintItems.GetComponent<GlassPrototypeState>();
            if (!state || !state.HasWindowTint(__instance)) return;
            var color = __instance.lastSetColor;
            color.a = GlassPrototypeState.InteriorTintFactor;
            __instance.SetMatColor(color);
        }
    }

}
