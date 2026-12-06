using System;
using System.Collections.Generic;
using UnityEngine;

namespace EnhancedCarTuning.Appearance.Plates
{
    internal static class PlateTextures
    {
        private sealed class Entry { internal Texture2D Texture;internal int Users; }
        private static readonly Dictionary<string,Entry> entries=new Dictionary<string,Entry>(StringComparer.Ordinal);
        internal static string Key(PlateLook look,int shape) => shape+"|"+look.Font+"|"+look.Text+"|"+look.Flag+"|"+ColorUtility.ToHtmlStringRGB(look.Background)+"|"+ColorUtility.ToHtmlStringRGB(look.Ink);
        internal static Texture2D Acquire(string key,PlateLook look,int shape)
        {
            if(entries.TryGetValue(key,out var found)){found.Users++;return found.Texture;}
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,true) { name="ECT.Plate.TextAndFlag",wrapMode=TextureWrapMode.Clamp,anisoLevel=4 };
            try
            {
                if(!texture.LoadImage(PlateRaster.Render(look,shape),true))throw new InvalidOperationException("Cannot load the rendered plate face.");
                entries.Add(key,new Entry { Texture=texture,Users=1 });return texture;
            }
            catch { ObjectTools.Destroy(texture);throw; }
        }
        internal static void Release(string key)
        { if(key==null||!entries.TryGetValue(key,out var entry))return;if(--entry.Users>0)return;ObjectTools.Destroy(entry.Texture);entries.Remove(key); }
    }
}
