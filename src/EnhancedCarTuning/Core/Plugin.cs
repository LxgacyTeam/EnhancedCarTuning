using BigCityLegacy.Api;
using EnhancedCarTuning.TuneUp.Engine;
using BepInEx;
using BepInEx.Bootstrap;
using EnhancedCarTuning.Configuration;
using EnhancedCarTuning.Patches;
using EnhancedCarTuning.Core;
using EnhancedCarTuning.UI;
using HarmonyLib;
using UnityEngine;
using EnhancedCarTuning.Appearance.Vinyls;
using EnhancedCarTuning.Appearance.Body;
using EnhancedCarTuning.Appearance.Police;

namespace EnhancedCarTuning
{
    [BepInPlugin(Id, "EnhancedCarTuning", "1.2.0")]
    [BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
    [LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOptional)]
    [LegacyPluginActivation(RequiresRestart = true)]
    public sealed class Plugin : BaseUnityPlugin, ILegacyPluginActivation
    {
        private ILegacyPluginContext api;
        private BepInEx.Configuration.ConfigEntry<bool> activation;
        private bool active;
        public bool IsEnabled => active;
        public void Enable() => activation.Value = true;
        public void Disable() => activation.Value = false;

        public const string Id = "com.bigcitylegacy.enhancedcartuning";
        private static Plugin instance;
        private Harmony harmony;

        private void Awake()
        {
            api = LegacyPluginApi.CreateContext(this);
            activation = api.Settings.Bind("Activation", "Enabled", true);
            if (!activation.Value) return;

            instance = this;
            if (Application.version != "9.4")
            {
                Logger.LogError("This build targets MadOut2 BCO 9.4. Detected: " + Application.version);
                return;
            }
            if (!Chainloader.PluginInfos.ContainsKey("com.bigcitylegacy.baseplugin"))
            {
                Logger.LogError("EnhancedCarTuning requires BigCityLegacy.");
                return;
            }
            harmony = new Harmony(Id);
            try
            {
                TuningGraphicsSettings.Register();
                PatchInstaller.Install(harmony);
                if (!NetManager.isServer && !NetManagerTools.isCommandLineArgHaveServerStr())
                {
                    try { System.IO.Directory.CreateDirectory(SvgVinylCatalog.Folder); }
                    catch (System.Exception error) { Warn("Cannot create the SVG folder: " + error.Message); }
                }
                if (!NetManager.isServer) Camera.onPreCull += Appearance.Plates.PlateState.PreparePreview;
                if (!api.IsDedicatedServer)
                {
                    var plateMenu = gameObject.AddComponent<Appearance.Plates.PlateDebugMenu>();
                    var shortcut = plateMenu.Initialize(Config);
                    var keys = new System.Collections.Generic.List<KeyCode>(shortcut.Modifiers) { shortcut.MainKey };
                    api.UI.RegisterHotkey("plate-editor", "License plate editor", plateMenu.Toggle,
                        keys.Count <= 3 && !keys.Contains(KeyCode.None) ? keys.ToArray() : new[] { KeyCode.F9 });
                }
                active = true;
                Logger.LogInfo("EnhancedCarTuning loaded: TUNE-UP, wheels, body-part paint, SVG and text vinyls, license plates, symmetry and synchronized police equipment.");
                if (NetManager.isServer || NetManagerTools.isCommandLineArgHaveServerStr())
                    LegacyServerConsole.LogAfterConsoleInit(
                        "EnhancedCarTuning started; vehicle tuning synchronization is active on this server.", LogType.Log);
            }
            catch (System.Exception error)
            {
                harmony.UnpatchSelf();
                Logger.LogError("Patch installation failed; all EnhancedCarTuning patches removed. " + error);
            }
        }

        internal static void Warn(string message) { if (instance) instance.Logger.LogWarning(message); }
        internal static void LogInfo(string message) { if (instance) instance.Logger.LogInfo(message); }
        private float nextCacheTrim;
        private void Update()
        {
            if (!active) return;
            if (Time.unscaledTime < nextCacheTrim) return;
            nextCacheTrim = Time.unscaledTime + 10; TextVinylTextures.Trim(); VinylRenderTextures.Trim(); SvgVinylCatalog.Trim();
        }

        private void OnDestroy()
        {
            api?.Dispose();
            if (!active && harmony == null) return;
            Camera.onPreCull -= Appearance.Plates.PlateState.PreparePreview;
            foreach (var panel in UnityEngine.Resources.FindObjectsOfTypeAll<GarageTuningPanel>())
            { panel.Cancel(); Destroy(panel); }
            foreach(var debug in GetComponents<Appearance.Plates.PlateDebugMenu>()) DestroyImmediate(debug);
            foreach(var plate in UnityEngine.Resources.FindObjectsOfTypeAll<Appearance.Plates.PlateState>())
            { plate.enabled=false;plate.ResetForPool();Destroy(plate); }
            Appearance.Plates.PlateFlags.Clear();Appearance.Plates.PlateDefaults.Clear();Appearance.Plates.PlateAssets.Clear();
            foreach (var state in UnityEngine.Resources.FindObjectsOfTypeAll<VehicleTuningState>())
            { state.ResetForPool(); Destroy(state); }
            foreach (var police in UnityEngine.Resources.FindObjectsOfTypeAll<PolicePaintState>())
            {
                police.ResetForPool();
                if (police.CarMaterial && !NetManager.isServer) police.CarMaterial.Apply();
                Destroy(police);
            }
            foreach (var paint in UnityEngine.Resources.FindObjectsOfTypeAll<BodyPaintState>())
            { paint.ResetForPool(); Destroy(paint); }
            foreach (var glass in UnityEngine.Resources.FindObjectsOfTypeAll<EnhancedCarTuning.Appearance.Glass.GlassPrototypeState>())
            { glass.Reset(); Destroy(glass); }
            foreach (var ui in UnityEngine.Resources.FindObjectsOfTypeAll<EnhancedCarTuning.Appearance.Glass.GlassGaragePrototype>()) Destroy(ui);
            EnhancedCarTuning.Appearance.Glass.GlassPrototypeAssets.Clear();
            VinylRenderTextures.Clear();
            harmony?.UnpatchSelf();
            EngineCatalog.Reset();
            TextVinylTextures.Clear();
            PrimitiveVinylTextures.Clear();
            EmbeddedAssets.Clear();
            instance = null;
        }
    }
}

