using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml;
using BepInEx;
using LegacyTeam.SvgVinyl;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EnhancedCarTuning.Appearance.Vinyls
{
    internal static class SvgVinylCatalog
    {
        internal sealed class Entry
        {
            internal string Label, Source;
            internal CarPaintSprites.SpriteInfo Info;
            internal Texture2D Texture, Thumbnail;
            internal bool Failed, ThumbnailFailed;
            internal float LastUse, LastThumbnailUse;
        }

        private static readonly ConditionalWeakTable<CarPaintSprites.SpriteInfo, Entry> definitions =
            new ConditionalWeakTable<CarPaintSprites.SpriteInfo, Entry>();
        private static readonly Dictionary<string, WeakReference<Entry>> known =
            new Dictionary<string, WeakReference<Entry>>(StringComparer.Ordinal);
        private static readonly List<Entry> rendered = new List<Entry>();
        private static readonly List<Entry> previews = new List<Entry>();
        private static List<Entry> files;
        internal static string Folder => Path.Combine(Paths.GameRootPath, "BigCityLegacy", "Vinyls", "SVG");

        internal static IReadOnlyList<Entry> Refresh()
        {
            Directory.CreateDirectory(Folder);
            var result = new List<Entry>();
            foreach (string path in Directory.EnumerateFiles(Folder).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
            {
                if (!string.Equals(Path.GetExtension(path), ".svg", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    if (new FileInfo(path).Length > SvgVinylXml.AssetBytes) throw new InvalidDataException("SVG exceeds 128 KiB.");
                    string source = File.ReadAllText(path, new UTF8Encoding(false, true));
                    SvgRaster.Validate(source);
                    Entry definition = Register(SvgVinylXml.Reference(source), source);
                    // The same artwork can have several filenames in the local picker.
                    result.Add(new Entry { Label = Path.GetFileName(path), Info = definition.Info });
                }
                catch (Exception error) { Plugin.Warn(Path.GetFileName(path) + ": " + error.Message); }
            }
            files = result;
            return files;
        }

        internal static List<Entry> RegisterCar(XmlElement root)
        {
            if (root == null) return null;
            // Older local saves used the same reference IDs but kept SVG files on disk.
            if (root[SvgVinylXml.Node] == null) return null;
            var registered = new List<Entry>();
            foreach (var pair in SvgVinylXml.ReadAssets(root))
                registered.Add(Register(pair.Key, pair.Value));
            return registered;
        }

        private static Entry Register(string id, string source)
        {
            if (known.TryGetValue(id, out var weak) && weak.TryGetTarget(out var existing)) return existing;
            var info = new CarPaintSprites.SpriteInfo { texutreName = id, texW = 1, texH = 1,
                isOwn = true, useCoins = true, type = CarPaintSprites.TypeVinil.Vinil };
            var entry = new Entry { Source = source, Info = info };
            known[id] = new WeakReference<Entry>(entry);
            definitions.Add(info, entry);
            return entry;
        }

        internal static CarPaintSprites.SpriteInfo Find(string id)
        {
            if (known.TryGetValue(id, out var weak) && weak.TryGetTarget(out var entry)) return entry.Info;
            if (files == null && !NetManager.isServer)
            {
                try { Refresh(); }
                catch (Exception error) { Plugin.Warn("Cannot scan SVG folder: " + error.Message); }
                if (known.TryGetValue(id, out weak) && weak.TryGetTarget(out entry)) return entry.Info;
            }
            return null;
        }

        internal static string Source(CarPaintSprites.SpriteInfo info) =>
            info != null && definitions.TryGetValue(info, out var entry) ? entry.Source : null;

        internal static bool Owns(CarPaintSprites.SpriteInfo info) => info != null && definitions.TryGetValue(info, out _);

        internal static Texture2D Texture(CarPaintSprites.SpriteInfo info)
        {
            if (NetManager.isServer || !definitions.TryGetValue(info, out var entry) || entry.Failed) return null;
            float now = Time.unscaledTime;
            entry.LastUse = now;
            if (entry.Texture) return entry.Texture;
            try
            {
                entry.Texture = Rasterize(entry, 1024);
                info.texW = entry.Texture.width;
                info.texH = entry.Texture.height;
                rendered.Add(entry);
                return entry.Texture;
            }
            catch (Exception error)
            {
                entry.Failed = true;
                Plugin.Warn("Cannot rasterize " + info.texutreName + ": " + error.Message);
                return null;
            }
        }

        internal static Texture2D Thumbnail(CarPaintSprites.SpriteInfo info, ref int budget)
        {
            if (!definitions.TryGetValue(info, out var entry) || entry.ThumbnailFailed) return null;
            entry.LastThumbnailUse = Time.unscaledTime;
            if (entry.Thumbnail) return entry.Thumbnail;
            if (budget <= 0) return null;
            budget--;
            try
            {
                entry.Thumbnail = Rasterize(entry, 256);
                previews.Add(entry);
                return entry.Thumbnail;
            }
            catch (Exception error)
            {
                entry.ThumbnailFailed = true;
                Plugin.Warn("Cannot preview " + info.texutreName + ": " + error.Message);
                return null;
            }
        }

        private static Texture2D Rasterize(Entry entry, int size)
        {
            var png = SvgRaster.Render(entry.Source, size).Png;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                { name = entry.Info.texutreName, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            try
            {
                if (!texture.LoadImage(png, true)) throw new InvalidDataException("Cannot decode rasterized SVG.");
                return texture;
            }
            catch
            {
                Object.Destroy(texture);
                throw;
            }
        }

        internal static void Trim()
        {
            float now = Time.unscaledTime;
            for (int i = rendered.Count - 1; i >= 0; i--)
            {
                var old = rendered[i];
                if (now - old.LastUse < 45) continue;
                Object.Destroy(old.Texture);
                old.Texture = null;
                rendered.RemoveAt(i);
            }
            for (int i = previews.Count - 1; i >= 0; i--)
            {
                var old = previews[i];
                if (now - old.LastThumbnailUse < 45) continue;
                Object.Destroy(old.Thumbnail);
                old.Thumbnail = null;
                previews.RemoveAt(i);
            }
            foreach (string id in known.Where(pair => !pair.Value.TryGetTarget(out _)).Select(pair => pair.Key).ToArray())
                known.Remove(id);
        }
    }
}
