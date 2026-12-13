using System;
using System.Collections.Generic;
using System.Reflection;
using EnhancedCarTuning.Appearance.UI;
using EnhancedCarTuning.Appearance.Vinyls;
using HarmonyLib;
using UnityEngine;

namespace EnhancedCarTuning.Patches
{
    [HarmonyPatch(typeof(CarPaintSprites), "FindSpriteByName")]
    internal static class SvgVinylLookupPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(string spriteName, ref CarPaintSprites.SpriteInfo __result)
        {
            if (!SvgVinylXml.IsReference(spriteName)) return true;
            __result = SvgVinylCatalog.Find(spriteName);
            return __result == null;
        }

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(string spriteName, ref CarPaintSprites.SpriteInfo __result)
        {
            // The F8 prototype may also answer this lookup with its separate catalog.
            if (!SvgVinylXml.IsReference(spriteName) || SvgVinylCatalog.Owns(__result)) return;
            var info = SvgVinylCatalog.Find(spriteName);
            if (info != null) __result = info;
        }
    }

    [HarmonyPatch(typeof(CarPaintSprites.SpriteInfo), "get_texture")]
    internal static class SvgVinylTexturePatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(CarPaintSprites.SpriteInfo __instance, ref Texture __result)
        {
            if (!SvgVinylCatalog.Owns(__instance)) return true;
            __result = SvgVinylCatalog.Texture(__instance);
            return false;
        }

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(CarPaintSprites.SpriteInfo __instance, ref Texture __result)
        {
            if (SvgVinylCatalog.Owns(__instance)) __result = SvgVinylCatalog.Texture(__instance);
        }
    }

    [HarmonyPatch(typeof(CarPaintSprites.SpriteInfo), "isLoaded")]
    internal static class SvgVinylLoadedPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(CarPaintSprites.SpriteInfo __instance, ref bool __result)
        {
            if (!SvgVinylCatalog.Owns(__instance)) return true;
            __result = true;
            return false;
        }

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(CarPaintSprites.SpriteInfo __instance, ref bool __result)
        {
            if (SvgVinylCatalog.Owns(__instance)) __result = true;
        }
    }

    [HarmonyPatch]
    internal static class SvgVinylPickerPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(CarGarageUI), "InitPaintSprites");
            yield return AccessTools.Method(typeof(CarGarageUI), "PaintAddNew");
            yield return AccessTools.Method(typeof(CarGarageUI), "PaintShowSelect");
        }

        private static bool Prefix(CarGarageUI __instance, MethodBase __originalMethod)
        {
            if (__originalMethod.Name == "InitPaintSprites" || !__instance.paintSprites ||
                !__instance.paintSprites.gameObject.activeInHierarchy) return true;
            var picker = __instance.paintSprites.GetComponent<SvgVinylPicker>();
            return !picker || !picker.IsHeaderPress();
        }

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(CarGarageUI __instance)
        {
            if (!__instance.paintSprites || !__instance.paintSpriteSrc) return;
            var picker = __instance.paintSprites.GetComponent<SvgVinylPicker>();
            if (picker) return;
            try
            {
                picker = __instance.paintSprites.gameObject.AddComponent<SvgVinylPicker>();
                picker.Initialize(__instance);
                Plugin.LogInfo("SVG vinyl tabs initialized on " + __instance.paintSprites.name);
            }
            catch (Exception error)
            {
                if (picker) UnityEngine.Object.Destroy(picker);
                Plugin.Warn("Cannot initialize the SVG selector: " + error);
            }
        }
    }

    [HarmonyPatch(typeof(CarGarageUI_Back), "pressCallBack")]
    internal static class SvgVinylBackClickPatch
    {
        private static bool Prefix(CarGarageUI_Back __instance)
        {
            var picker = __instance.GetComponent<SvgVinylPicker>();
            return !picker || !picker.IsHeaderPress();
        }
    }
}

