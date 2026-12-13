using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Svg;
using EnhancedCarTuning.Appearance.Vinyls;

namespace LegacyTeam.SvgVinyl
{
    public sealed class RasterResult
    {
        public int Width { get; internal set; }
        public int Height { get; internal set; }
        public byte[] Png { get; internal set; }
        public string Hash { get; internal set; }
    }

    public static class SvgRaster
    {
        public const int MaxBytes = SvgVinylXml.AssetBytes;
        public const int MaxElements = 12000;
        public const string Revision = "svg-prototype-2";
        private const string SavedVinylRevision = "svg-prototype-1";
        private static readonly Regex CssUrl = new Regex(@"url\s*\(\s*['"" ]?([^)'""\s]+)", RegexOptions.IgnoreCase);

        public static XmlDocument Validate(string source)
        {
            var document = SvgVinylXml.ReadSvg(source);
            var elements = document.SelectNodes("//*");
            if (elements.Count > MaxElements) throw new InvalidDataException("SVG has too many elements.");
            var ids = new Dictionary<string, XmlElement>(StringComparer.Ordinal);
            foreach (XmlElement element in elements)
            {
                string id = element.GetAttribute("id");
                if (id.Length > 0)
                {
                    if (ids.ContainsKey(id)) throw new InvalidDataException("Duplicate SVG element ID: " + id);
                    ids.Add(id, element);
                }
                string tag = element.LocalName.ToLowerInvariant();
                if (tag == "script" || tag == "foreignobject" || tag == "image" || tag.StartsWith("animate") || tag == "set")
                    throw new InvalidDataException("Unsupported SVG element: " + tag);
                foreach (XmlAttribute attribute in element.Attributes)
                {
                    string name = attribute.LocalName.ToLowerInvariant();
                    string value = attribute.Value.Trim();
                    if (name.StartsWith("on") || name == "base" || name == "src" ||
                        ((name == "href") && value.Length != 0 && !value.StartsWith("#", StringComparison.Ordinal)))
                        throw new InvalidDataException("External or executable SVG content is not supported.");
                    CheckCss(value);
                }
                if (tag == "style") CheckCss(element.InnerText);
            }
            CheckReferenceGraph(document.DocumentElement, ids, new Dictionary<XmlElement, int>(),
                new HashSet<XmlElement>(), 0);
            return document;
        }

        private static int CheckReferenceGraph(XmlElement element, Dictionary<string, XmlElement> ids,
            Dictionary<XmlElement, int> costs, HashSet<XmlElement> active, int depth)
        {
            if (depth > 64 || !active.Add(element)) throw new InvalidDataException("Cyclic or deeply nested SVG references.");
            if (!costs.TryGetValue(element, out int cost))
            {
                cost = 1;
                void Add(XmlElement next)
                {
                    cost += CheckReferenceGraph(next, ids, costs, active, depth + 1);
                    if (cost > 100000) throw new InvalidDataException("SVG references expand to too many elements.");
                }
                void AddReference(string uri)
                {
                    if (uri.Length > 1 && uri[0] == '#' && ids.TryGetValue(uri.Substring(1), out var target)) Add(target);
                }
                foreach (XmlNode child in element.ChildNodes)
                    if (child is XmlElement nested) Add(nested);
                foreach (XmlAttribute attribute in element.Attributes)
                {
                    if (attribute.LocalName == "href") AddReference(attribute.Value.Trim());
                    foreach (Match match in CssUrl.Matches(attribute.Value)) AddReference(match.Groups[1].Value);
                }
                if (element.LocalName == "style")
                    foreach (Match match in CssUrl.Matches(element.InnerText)) AddReference(match.Groups[1].Value);
                costs.Add(element, cost);
            }
            active.Remove(element);
            return cost;
        }

        private static void CheckCss(string value)
        {
            if (value.IndexOf("@import", StringComparison.OrdinalIgnoreCase) >= 0 || value.IndexOf('\\') >= 0)
                throw new InvalidDataException("External CSS is not supported.");
            foreach (Match match in CssUrl.Matches(value))
                if (!match.Groups[1].Value.StartsWith("#", StringComparison.Ordinal)) throw new InvalidDataException("External SVG references are not supported.");
        }

        public static string Hash(string source, int maxSide)
        {
            // A zero side identifies a layer in saved vehicles. Only raster cache keys are versioned.
            string revision = maxSide == 0 ? SavedVinylRevision : Revision;
            using (var algorithm = SHA256.Create())
                return BitConverter.ToString(algorithm.ComputeHash(Encoding.UTF8.GetBytes(revision + "\n" + maxSide + "\n" + source))).Replace("-", "").ToLowerInvariant();
        }

        public static RasterResult Render(string source, int maxSide)
        {
            if (maxSide < 128 || maxSide > 2048) throw new ArgumentOutOfRangeException(nameof(maxSide));
            var xml = Validate(source);
            SvgDocument svg;
            using (var reader = new XmlNodeReader(xml)) svg = SvgDocument.Open<SvgDocument>(reader);
            var dimensions = svg.GetDimensions();
            float width = dimensions.Width, height = dimensions.Height;
            if (!(width > 0) || !(height > 0) || float.IsInfinity(width) || float.IsInfinity(height)) throw new InvalidDataException("SVG needs positive dimensions or a viewBox.");
            double scale = maxSide / Math.Max(width, height);
            int pixelsWide = Math.Max(1, (int)Math.Round(width * scale));
            int pixelsHigh = Math.Max(1, (int)Math.Round(height * scale));
            using (var bitmap = svg.Draw(pixelsWide, pixelsHigh))
            using (var output = new MemoryStream())
            {
                if (bitmap == null) throw new InvalidDataException("SVG produced no bitmap.");
                bitmap.Save(output, ImageFormat.Png);
                return new RasterResult { Width = bitmap.Width, Height = bitmap.Height, Png = output.ToArray(), Hash = Hash(source, maxSide) };
            }
        }
    }
}
