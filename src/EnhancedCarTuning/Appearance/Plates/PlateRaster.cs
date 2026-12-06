using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace EnhancedCarTuning.Appearance.Plates
{
    // Text is baked into the opaque face. There are no overlay/TextMesh shaders
    // capable of ignoring the car's depth buffer or showing through its back.
    internal static class PlateRaster
    {
        internal static byte[] Render(PlateLook look,int shape)
        {
            int width=1024,height=shape==1?620:216;
            using(var bitmap=new Bitmap(width,height,PixelFormat.Format32bppArgb))
            using(var g=Graphics.FromImage(bitmap))
            {
                g.Clear(ColorOf(look.Background)); g.SmoothingMode=SmoothingMode.AntiAlias; g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                string wanted=look.Font==0?"Pribambas":"Road";
                int index=Array.FindIndex(EmbeddedAssets.RasterFontNames,n=>n.IndexOf(wanted,StringComparison.OrdinalIgnoreCase)>=0);
                var flag=PlateFlags.Find(look.Flag); bool region=flag.Id!="__noflag";
                var textBox=shape==1?new RectangleF(44,245,936,310):new RectangleF(region?140:28,24,region?844:968,168);
                DrawText(g,look.Text,index,textBox,look.Ink);
                if(region)
                {
                    var regionBox=shape==1?new RectangleF(50,46,300,115):new RectangleF(24,30,98,62);
                    DrawText(g,flag.Region,index,regionBox,look.Ink);
                    if(flag.Path!=null)
                        try { using(var image=Image.FromFile(flag.Path)) g.DrawImage(image,shape==1?new Rectangle(66,171,160,87):new Rectangle(24,146,86,47)); }
                        catch(Exception e) { Plugin.Warn("Cannot rasterize flag "+flag.Id+": "+e.Message); }
                }
                using(var stream=new MemoryStream()) { bitmap.Save(stream,ImageFormat.Png);return stream.ToArray(); }
            }
        }
        private static Color ColorOf(UnityEngine.Color c) => Color.FromArgb(255,UnityEngine.Mathf.RoundToInt(c.r*255),UnityEngine.Mathf.RoundToInt(c.g*255),UnityEngine.Mathf.RoundToInt(c.b*255));
        private static void DrawText(Graphics g,string text,int fontIndex,RectangleF box,UnityEngine.Color color)
        {
            if(string.IsNullOrWhiteSpace(text))return;
            using(var font=EmbeddedAssets.RasterFont(fontIndex,180,FontStyle.Regular))
            using(var path=new GraphicsPath())
            using(var format=new StringFormat(StringFormat.GenericTypographic))
            using(var ink=new SolidBrush(ColorOf(color)))
            {
                format.FormatFlags|=StringFormatFlags.NoWrap;
                path.AddString(text,font.FontFamily,(int)font.Style,180,PointF.Empty,format);
                var bounds=path.GetBounds(); if(bounds.Width<=0 || bounds.Height<=0)return;
                float scale=Math.Min(box.Width/bounds.Width,box.Height/bounds.Height);
                using(var matrix=new Matrix(scale,0,0,scale,box.X+(box.Width-bounds.Width*scale)/2-bounds.X*scale,box.Y+(box.Height-bounds.Height*scale)/2-bounds.Y*scale)) path.Transform(matrix);
                g.FillPath(ink,path);
            }
        }
    }
}
