using System;
using EnhancedCarTuning.Resources;
using UnityEngine;

namespace EnhancedCarTuning.Appearance.Plates
{
    internal static class PlateAssets
    {
        private static AssetBundle bundle;private static Shader shader;
        internal static Shader Shader
        {
            get
            {
                if(shader)return shader;
                var bytes=ResourceContainer.Read("ect-plates.bundle");
                if(bytes==null)throw new InvalidOperationException("Missing ect-plates.bundle in ECT resources.");
                if(!bundle)bundle=AssetBundle.LoadFromMemory(bytes);
                if(bundle)shader=bundle.LoadAsset<Shader>("plate-opaque");
                if(!shader||!shader.isSupported)throw new InvalidOperationException("The opaque plate shader is unavailable.");
                return shader;
            }
        }
        internal static void Clear() { shader=null;if(bundle)bundle.Unload(false);bundle=null; }
    }
}
