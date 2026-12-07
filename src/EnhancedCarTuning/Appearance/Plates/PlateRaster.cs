using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Globalization;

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
                int index=PlateFonts.Index(look.Font);
                var flag=PlateFlags.Find(look.Flag); bool region=flag.Id!="__noflag";
                var textBox=shape==1?new RectangleF(region?260:44,36,region?720:936,548):new RectangleF(region?140:28,24,region?844:968,168);
                if(shape==1)DrawLines(g,SquareLines(look.Text),index,textBox,look.Ink);
                else DrawText(g,look.Text,index,textBox,look.Ink);
                if(region)
                {
                    var regionBox=shape==1?new RectangleF(66,40,160,100):new RectangleF(24,30,98,62);
                    DrawText(g,flag.Region,PlateFonts.Index(0),regionBox,look.Ink);
                    if(flag.Path!=null)
                        try { using(var bytes=new MemoryStream(EnhancedCarTuning.Resources.ResourceContainer.Read(flag.Path))) using(var image=Image.FromStream(bytes)) g.DrawImage(image,shape==1?new Rectangle(66,171,160,87):new Rectangle(24,146,86,47)); }
                        catch(Exception e) { Plugin.Warn("Cannot rasterize flag "+flag.Id+": "+e.Message); }
                }
                using(var stream=new MemoryStream()) { bitmap.Save(stream,ImageFormat.Png);return stream.ToArray(); }
            }
        }
        internal static string[] SquareLines(string text)
        {
            text=(text??"").Trim();var positions=StringInfo.ParseCombiningCharacters(text);
            if(positions.Length<2)return new[]{text};
            int middle=(positions.Length+1)/2;
            int split=positions[middle];
            var spaces=Enumerable.Range(1,text.Length-2).Where(i=>text[i]==' ').ToArray();
            if(spaces.Length>0){split=spaces.OrderBy(i=>Math.Abs(i-split)).First();return new[]{text.Substring(0,split).TrimEnd(),text.Substring(split+1).TrimStart()};}
            return new[]{text.Substring(0,split),text.Substring(split)};
        }
        private static void DrawLines(Graphics g,string[] lines,int fontIndex,RectangleF box,UnityEngine.Color color)
        {
            if(lines.Length==1){DrawText(g,lines[0],fontIndex,box,color);return;}
            using(var font=EmbeddedAssets.RasterFont(fontIndex,180,FontStyle.Regular))
            using(var format=new StringFormat(StringFormat.GenericTypographic))
            using(var ink=new SolidBrush(ColorOf(color)))
            {
                var paths=lines.Select(_=>new GraphicsPath()).ToArray();
                try
                {
                    format.FormatFlags|=StringFormatFlags.NoWrap;
                    for(int i=0;i<lines.Length;i++)if(!string.IsNullOrWhiteSpace(lines[i]))paths[i].AddString(lines[i],font.FontFamily,(int)font.Style,180,PointF.Empty,format);
                    var bounds=paths.Select(p=>p.GetBounds()).ToArray();
                    float maxWidth=bounds.Max(b=>b.Width),maxHeight=bounds.Max(b=>b.Height);if(maxWidth<=0||maxHeight<=0)return;
                    float rowHeight=(box.Height-18)/2;
                    float scale=Math.Min(box.Width/maxWidth,rowHeight/maxHeight);
                    for(int i=0;i<paths.Length;i++)
                    {
                        var b=bounds[i];if(b.Width<=0)continue;
                        using(var matrix=new Matrix(scale,0,0,scale,box.X+(box.Width-b.Width*scale)/2-b.X*scale,box.Y+i*(rowHeight+18)+(rowHeight-b.Height*scale)/2-b.Y*scale))paths[i].Transform(matrix);
                        g.FillPath(ink,paths[i]);
                    }
                }
                finally{foreach(var path in paths)path.Dispose();}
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
