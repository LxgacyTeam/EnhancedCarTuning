using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace EnhancedCarTuning.Appearance.Plates
{
    internal sealed class PlateFlag
    {
        internal string Id, Region, Path;
        internal Texture2D Texture;
    }
    internal static class PlateFlags
    {
        private static List<PlateFlag> flags;
        internal static string Folder => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location),"flags");
        internal static bool ValidId(string id) => !string.IsNullOrEmpty(id) && id.Length<=80 && id.All(c=>char.IsLetterOrDigit(c)||c=='_'||c=='-');
        internal static string Region(string id) => string.Equals(id,"__noflag",StringComparison.OrdinalIgnoreCase) ? "" : (id??"").TrimStart('_','0').ToUpperInvariant();
        internal static IReadOnlyList<PlateFlag> All { get { if(flags==null) Reload(); return flags; } }
        internal static void Reload()
        {
            Clear(); flags=new List<PlateFlag> { new PlateFlag { Id="__noflag",Region="" } };
            if(!Directory.Exists(Folder)) return;
            foreach(var path in Directory.GetFiles(Folder).Where(p=>System.IO.Path.GetExtension(p).Equals(".png",StringComparison.OrdinalIgnoreCase)).OrderBy(p=>System.IO.Path.GetFileName(p),StringComparer.Ordinal))
            {
                string id=System.IO.Path.GetFileNameWithoutExtension(path);
                if(!ValidId(id)) continue;
                if(id.Equals("__noflag",StringComparison.OrdinalIgnoreCase)) { flags[0].Path=path;continue; }
                if(flags.Any(f=>f.Id.Equals(id,StringComparison.OrdinalIgnoreCase))) continue;
                flags.Add(new PlateFlag { Id=id,Region=Region(id),Path=path });
            }
        }
        internal static PlateFlag Find(string id) => All.FirstOrDefault(f=>f.Id.Equals(id,StringComparison.OrdinalIgnoreCase)) ?? All[0];
        internal static Texture2D Texture(PlateFlag flag)
        {
            if(flag.Texture || flag.Path==null) return flag.Texture;
            try
            {
                var texture=new Texture2D(2,2,TextureFormat.RGBA32,false) { name="ECT.Flag."+flag.Id,wrapMode=TextureWrapMode.Clamp };
                if(!texture.LoadImage(File.ReadAllBytes(flag.Path))) { UnityEngine.Object.Destroy(texture);return null; }
                flag.Texture=texture;
            }
            catch(Exception e) { Plugin.Warn("Cannot load flag "+flag.Id+": "+e.Message); }
            return flag.Texture;
        }
        internal static void Clear() { if(flags!=null) foreach(var flag in flags) if(flag.Texture) UnityEngine.Object.Destroy(flag.Texture); flags=null; }
    }
}
