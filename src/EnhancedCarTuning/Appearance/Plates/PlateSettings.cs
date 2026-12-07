using System;
using System.Linq;
using System.Xml;
using System.IO;
using System.Globalization;
using UnityEngine;

namespace EnhancedCarTuning.Appearance.Plates
{
    internal sealed class PlateLook : IEquatable<PlateLook>
    {
        internal string Text = "A123BC77", Flag = "_0ru";
        // -1 follows the model default, 0 is long, 1 is square.
        internal int Shape = -1, Font;
        internal bool Visible = true;
        internal bool UseModelVisibility = true;
        internal Color Frame = Color.black, Background = new Color(205/255f,205/255f,205/255f), Ink = new Color(.035f,.04f,.035f);
        internal PlateLook Clone() => (PlateLook)MemberwiseClone();
        internal const int TextLimit=32;
        internal static string CleanText(string value)
        {
            var result=new System.Text.StringBuilder();value=value??"";
            for(int i=0;i<value.Length && result.Length<TextLimit;i++)
            {
                if(char.IsSurrogatePair(value,i)){if(result.Length+2>TextLimit)break;result.Append(value[i++]);result.Append(value[i]);}
                else if(!char.IsControl(value[i]) && XmlConvert.IsXmlChar(value[i]))result.Append(value[i]);
            }
            return result.ToString();
        }
        internal bool Valid => Text != null && Text == CleanText(Text) && PlateFlags.ValidId(Flag) && Shape >= -1 && Shape <= 1 && Font >= 0 && Font < PlateFonts.Names.Length;
        private static bool Channel(float x,float y) => Mathf.RoundToInt(x*255)==Mathf.RoundToInt(y*255);
        private static bool SameColor(Color x,Color y) => Channel(x.r,y.r)&&Channel(x.g,y.g)&&Channel(x.b,y.b);
        public bool Equals(PlateLook o) => o != null && Text == o.Text && Flag == o.Flag && Shape == o.Shape && Font == o.Font && Visible == o.Visible && UseModelVisibility==o.UseModelVisibility && SameColor(Frame,o.Frame) && SameColor(Background,o.Background) && SameColor(Ink,o.Ink);
        public override bool Equals(object o) => Equals(o as PlateLook);
        public override int GetHashCode() => 0;
    }
    internal sealed class PlateSettings : IEquatable<PlateSettings>
    {
        internal PlateLook Front = new PlateLook(), Rear = new PlateLook();
        internal PlateSettings Clone() => new PlateSettings { Front = Front.Clone(), Rear = Rear.Clone() };
        public bool Equals(PlateSettings o) => o != null && Front.Equals(o.Front) && Rear.Equals(o.Rear);
        public override bool Equals(object o) => Equals(o as PlateSettings);
        public override int GetHashCode() => 0;
    }
    internal static class PlateXml
    {
        internal const string Node = "EnhancedPlates";
        internal static bool TryRead(string xml, out PlateSettings value)
        {
            value = new PlateSettings(); if (string.IsNullOrEmpty(xml)) return true;
            try
            {
                var doc = new XmlDocument { XmlResolver = null };
                using (var input = new StringReader(xml))
                using (var reader = XmlReader.Create(input,new XmlReaderSettings { XmlResolver=null,DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=2*1024*1024 })) doc.Load(reader);
                return TryRead(doc.DocumentElement,out value);
            }
            catch (XmlException) { return false; }
        }
        internal static bool TryRead(XmlElement root, out PlateSettings value)
        {
            value = new PlateSettings(); var nodes = root?.SelectNodes(Node);
            if (nodes == null || nodes.Count == 0) return true;
            if (nodes.Count != 1 || !(nodes[0] is XmlElement n) || n.GetAttribute("version") != "1" || n.ChildNodes.Count != 2) return false;
            var fronts=n.SelectNodes("front"); var rears=n.SelectNodes("rear");
            return fronts.Count == 1 && rears.Count == 1 && Read(fronts[0] as XmlElement,out value.Front) && Read(rears[0] as XmlElement,out value.Rear);
        }
        private static bool Read(XmlElement n,out PlateLook look)
        {
            look=new PlateLook(); if(n==null || n.HasChildNodes) return false;
            look.Text=n.GetAttribute("text"); look.Flag=n.GetAttribute("flag");
            if(!int.TryParse(n.GetAttribute("shape"),NumberStyles.Integer,CultureInfo.InvariantCulture,out look.Shape) ||
               !int.TryParse(n.GetAttribute("font"),out look.Font) || !bool.TryParse(n.GetAttribute("visible"),out look.Visible)) return false;
            if(n.HasAttribute("modelVisibility")&&!bool.TryParse(n.GetAttribute("modelVisibility"),out look.UseModelVisibility))return false;
            return ColorValue(n,"frame",out look.Frame) && ColorValue(n,"background",out look.Background) && ColorValue(n,"ink",out look.Ink) && look.Valid;
        }
        private static bool ColorValue(XmlElement n,string name,out Color value)
        { string s=n.GetAttribute(name); return ColorUtility.TryParseHtmlString("#"+s,out value) && s.Length==6; }
        internal static void Write(XmlElement root,PlateSettings value)
        {
            for(int i=root.ChildNodes.Count-1;i>=0;i--) if(root.ChildNodes[i].Name==Node) root.RemoveChild(root.ChildNodes[i]);
            var n=root.OwnerDocument.CreateElement(Node); n.SetAttribute("version","1"); root.AppendChild(n);
            Write(n,"front",value.Front); Write(n,"rear",value.Rear);
        }
        private static void Write(XmlElement root,string side,PlateLook look)
        {
            var n=root.OwnerDocument.CreateElement(side); root.AppendChild(n);
            n.SetAttribute("text",look.Text); n.SetAttribute("flag",look.Flag); n.SetAttribute("font",look.Font.ToString(CultureInfo.InvariantCulture));
            n.SetAttribute("shape",look.Shape.ToString(CultureInfo.InvariantCulture)); n.SetAttribute("visible",look.Visible.ToString());
            n.SetAttribute("modelVisibility",look.UseModelVisibility.ToString());
            n.SetAttribute("frame",ColorUtility.ToHtmlStringRGB(look.Frame)); n.SetAttribute("background",ColorUtility.ToHtmlStringRGB(look.Background)); n.SetAttribute("ink",ColorUtility.ToHtmlStringRGB(look.Ink));
        }
    }
}
