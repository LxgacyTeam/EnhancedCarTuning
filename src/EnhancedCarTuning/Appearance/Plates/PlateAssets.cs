using System;
using UnityEngine;
namespace EnhancedCarTuning.Appearance.Plates
{
    internal static class PlateAssets
    {
        private static Shader shader;
        internal static Shader Shader { get { if(!shader)shader=UnityEngine.Shader.Find("Standard");if(!shader)throw new InvalidOperationException("Standard shader is unavailable.");return shader; } }
        internal static void Clear(){shader=null;}
    }
}
