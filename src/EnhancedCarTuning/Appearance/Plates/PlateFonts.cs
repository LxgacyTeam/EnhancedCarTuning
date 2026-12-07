using System;
namespace EnhancedCarTuning.Appearance.Plates
{
    internal static class PlateFonts
    {
        internal static readonly string[] Names={"PRIBAMBAS","ROADNUMBERS","FE-Schrift"};
        internal static int Index(int selection)
        {
            var names=EmbeddedAssets.RasterFontNames;
            return Array.FindIndex(names,name=>
            {
                string key=name.Replace("-","").Replace(" ","").ToLowerInvariant();
                return selection==0?key.Contains("pribambas"):selection==1?key.Contains("road"):key.Contains("fefont")||key.Contains("feschrift");
            });
        }
    }
}
