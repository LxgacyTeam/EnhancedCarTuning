using System;
using System.Collections.Generic;
using System.IO;
using EnhancedCarTuning.Appearance.Vinyls;
using EnhancedCarTuning.Localization;
using EnhancedCarTuning.Resources;
using EnhancedCarTuning.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace EnhancedCarTuning.Appearance.UI
{
    internal sealed class SvgVinylPicker : MonoBehaviour
    {
        private const float HeaderHeight = 62;
        private static readonly Color32 ActiveTab = new Color32(80, 84, 84, 255);
        private static readonly Color32 InactiveTab = new Color32(44, 49, 50, 255);

        private sealed class StockTile
        {
            internal CarPaintSprite Sprite;
            internal MenuMaskArea Mask;
        }

        private sealed class SvgTile
        {
            internal RectTransform Rect;
            internal MenuButtonEvent Button;
            internal RawImage Preview;
            internal CarPaintSprites.SpriteInfo Info;
        }

        private readonly List<StockTile> stockTiles = new List<StockTile>();
        private readonly List<SvgTile> svgTiles = new List<SvgTile>();
        private CarGarageUI garage;
        private RectTransform root, stockGrid, uploadedGrid, toolbar, viewport;
        private MenuSroll_Area scroll;
        private MenuMaskArea gridMask;
        private Graphic standard, uploaded;
        private Text status;
        private Font font;
        private SvgTile addTile;
        private Texture2D addTexture;
        private bool resizeStockBar;
        private RectTransform bar;
        private Vector2 stockBarSize, stockBarPosition;
        private bool showingUploaded;
        private bool initialized;
        private bool? pendingTab;
        private int requestedFrame;
        private int columns;
        private float rowHeight, laidOutWidth, standardScroll;

        internal void Initialize(CarGarageUI owner)
        {
            garage = owner;
            root = (RectTransform)transform;
            stockGrid = (RectTransform)garage.paintSpriteSrc.transform.parent;
            font = EmbeddedAssets.UiFont("BebasNeue");
            if (!font) font = UnityEngine.Resources.GetBuiltinResource<Font>("Arial.ttf");
            scroll = root.GetComponent<MenuSroll_Area>();
            if (scroll && scroll.scroll_root != stockGrid) scroll = null;
            if (scroll && scroll.bar)
            {
                bar = (RectTransform)scroll.bar.transform;
                stockBarSize = bar.sizeDelta;
                stockBarPosition = bar.anchoredPosition;
                resizeStockBar = scroll.resizeBar;
                scroll.resizeBar = false;
                FitScrollbar();
            }
            viewport = CreateRect("ECT.VinylViewport", root);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(0, -HeaderHeight);
            gridMask = viewport.gameObject.AddComponent<MenuMaskArea>();
            MoveStockTiles();

            uploadedGrid = CreateRect("ECT.UploadedVinyls", stockGrid.parent);
            NativeMenuFactory.CopyRect(stockGrid, uploadedGrid);
            uploadedGrid.anchoredPosition = Vector2.zero;
            uploadedGrid.gameObject.SetActive(false);
            addTile = NewSvgTile("Add SVG", OpenFolder);
            var bytes = ResourceContainer.Read("add-vinyl-icon.png");
            if (bytes != null)
            {
                addTexture = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                if (addTexture.LoadImage(bytes))
                {
                    // Match transparent texels to the black edge of the plus icon.
                    var pixels = addTexture.GetPixels32();
                    for (int i = 0; i < pixels.Length; i++)
                        if (pixels[i].a == 0) pixels[i] = new Color32(0, 0, 0, 0);
                    addTexture.SetPixels32(pixels);
                    addTexture.Apply(false, true);
                    addTile.Preview.texture = addTexture;
                }
            }
            if (!addTile.Preview.texture)
                NewLabel(TopRect("Plus", addTile.Rect, 0, 1, 0, 76), 64).text = "+";
            addTile.Rect.gameObject.SetActive(true);

            toolbar = TopRect("ECT.VinylTabs", root, 0, 1, 0, HeaderHeight);
            var background = toolbar.gameObject.AddComponent<Image>();
            background.color = new Color32(23, 26, 27, 249);
            background.raycastTarget = false;
            standard = NewTab("Standard", "Стандартные", "Standard", 0, .17f, false);
            uploaded = NewTab("Uploaded", "Загруженные", "Uploaded", .17f, .34f, true);
            status = NewLabel(TopRect("ECT.SvgStatus", root, .35f, .66f, 4, 52), 25);
            status.transform.SetAsLastSibling();
            status.gameObject.SetActive(false);
            toolbar.SetAsLastSibling();
            status.transform.SetAsLastSibling();
            initialized = true;
            SetTab(false);
        }

        private void MoveStockTiles()
        {
            foreach (var sprite in stockGrid.GetComponentsInChildren<CarPaintSprite>(true))
            {
                if (!sprite || sprite == garage.paintSpriteSrc || sprite.transform.parent != stockGrid) continue;
                stockTiles.Add(new StockTile { Sprite = sprite, Mask = sprite.maskArea });
                sprite.maskArea = gridMask;
                ((RectTransform)sprite.transform).anchoredPosition -= new Vector2(0, HeaderHeight);
            }
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform TopRect(string name, Transform parent, float from, float to, float y, float height)
        {
            var rect = CreateRect(name, parent);
            rect.anchorMin = new Vector2(from, 1);
            rect.anchorMax = new Vector2(to, 1);
            rect.offsetMin = new Vector2(3, -y - height);
            rect.offsetMax = new Vector2(-3, -y);
            return rect;
        }

        private Text NewLabel(RectTransform rect, int size)
        {
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = size;
            label.color = Color.white;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return label;
        }

        private Graphic NewTab(string name, string ru, string en, float from, float to, bool target)
        {
            var rect = TopRect(name, toolbar, from, to, 5, 52);
            rect.gameObject.SetActive(false);
            var background = rect.gameObject.AddComponent<Image>();
            var label = NewLabel(TopRect("Label", rect, 0, 1, 0, 52), 30);
            label.text = ECTLocalization.IsRussian ? ru : en;
            AddButton(rect, () => { pendingTab = target; requestedFrame = Time.frameCount; });
            rect.gameObject.SetActive(true);
            return background;
        }

        private static MenuButtonEvent AddButton(RectTransform rect, Action action)
        {
            var button = rect.gameObject.AddComponent<MenuButtonEvent>();
            button.notHideBackGround = true;
            button.canChangeColor = false;
            button.isStaickPos = true;
            button.isSkipSaves = true;
            button.OnClickEvent = new UnityEvent();
            button.OnClickEvent.AddListener(() => action());
            button.InitParent();
            return button;
        }

        private void SetTab(bool showUploaded)
        {
            if (showUploaded != showingUploaded && scroll)
            {
                if (showUploaded) standardScroll = scroll.scrollAlpha_100;
                scroll.scroll_root = showUploaded ? uploadedGrid : stockGrid;
                scroll.scrollAlpha_100 = showUploaded ? 0 : standardScroll;
                scroll.velocity = 0;
                if (MenuSroll_Area.nowScrolling == scroll) MenuSroll_Area.nowScrolling = null;
            }

            showingUploaded = showUploaded;
            stockGrid.gameObject.SetActive(!showUploaded);
            uploadedGrid.gameObject.SetActive(showUploaded);
            standard.color = showUploaded ? InactiveTab : ActiveTab;
            uploaded.color = showUploaded ? ActiveTab : InactiveTab;
            status.gameObject.SetActive(false);
            if (!showUploaded) return;

            uploadedGrid.anchoredPosition = Vector2.zero;
            IReadOnlyList<SvgVinylCatalog.Entry> files;
            try { files = SvgVinylCatalog.Refresh(); }
            catch (Exception error)
            {
                files = Array.Empty<SvgVinylCatalog.Entry>();
                Plugin.Warn("Cannot scan SVG folder: " + error.Message);
            }
            FillGrid(files);
            if (files.Count == 0) ShowStatus(ECTLocalization.IsRussian ? "Папка SVG пуста" : "No SVG files");
        }

        private void FillGrid(IReadOnlyList<SvgVinylCatalog.Entry> files)
        {
            for (int i = 0; i < files.Count; i++)
            {
                if (i == svgTiles.Count)
                {
                    int slot = i;
                    svgTiles.Add(NewSvgTile("SVG." + i, () => Select(slot)));
                }
                var tile = svgTiles[i];
                tile.Info = files[i].Info;
                tile.Rect.name = files[i].Label;
                tile.Preview.texture = null;
                tile.Preview.enabled = false;
                tile.Rect.gameObject.SetActive(true);
            }
            for (int i = svgTiles.Count - 1; i >= files.Count; i--)
            {
                var tile = svgTiles[i];
                RemoveButton(tile.Button);
                tile.Rect.SetParent(null, false);
                tile.Rect.gameObject.SetActive(false);
                Destroy(tile.Rect.gameObject);
                svgTiles.RemoveAt(i);
            }
            LayoutGrid();
            if (svgTiles.Count > 0) UpdatePreviews();
        }

        private SvgTile NewSvgTile(string name, Action action)
        {
            var rect = CreateRect(name, uploadedGrid);
            rect.gameObject.SetActive(false);
            var background = rect.gameObject.AddComponent<RawImage>();
            var normal = garage.paintSpriteSrc.panel;
            background.color = normal ? normal.color : new Color(0, 0, 0, .38f);
            if (normal)
            {
                background.texture = normal.texture;
                background.uvRect = normal.uvRect;
                background.material = normal.material;
            }
            var previewRect = CreateRect("Preview", rect);
            previewRect.anchorMin = previewRect.anchorMax = new Vector2(.5f, .5f);
            var preview = previewRect.gameObject.AddComponent<RawImage>();
            preview.raycastTarget = false;
            var button = AddButton(rect, action);
            button.maskArea = gridMask;
            return new SvgTile { Rect = rect, Button = button, Preview = preview };
        }

        private void LayoutGrid()
        {
            Vector2 size = ((RectTransform)garage.paintSpriteSrc.transform).rect.size;
            size.x = Mathf.Max(1, size.x);
            size.y = Mathf.Max(1, size.y);
            laidOutWidth = root.rect.width;
            float width = Mathf.Max(size.x, stockGrid.rect.width);
            columns = Mathf.Max(1, Mathf.FloorToInt(width / size.x));
            float gap = (width - size.x * columns) / (columns + 1);
            rowHeight = size.y + gap;
            for (int i = 0; i <= svgTiles.Count; i++)
            {
                var rect = i == 0 ? addTile.Rect : svgTiles[i - 1].Rect;
                rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                rect.pivot = new Vector2(0, 1);
                rect.sizeDelta = size;
                rect.anchoredPosition = new Vector2(gap + (i % columns) * (size.x + gap),
                    -HeaderHeight - (i / columns) * rowHeight);
            }
            addTile.Preview.rectTransform.sizeDelta = Vector2.one * Mathf.Min(size.x, size.y) * .68f;
        }

        private void UpdatePreviews()
        {
            if (columns == 0 || rowHeight <= 0) return;
            float offset = uploadedGrid.anchoredPosition.y;
            int first = Mathf.Max(0, (Mathf.FloorToInt(offset / rowHeight) - 1) * columns - 1);
            int last = Mathf.Min(svgTiles.Count, (Mathf.CeilToInt((offset + root.rect.height) / rowHeight) + 1) * columns - 1);
            int budget = 2;
            for (int i = first; i < last; i++)
            {
                var tile = svgTiles[i];
                var icon = SvgVinylCatalog.Thumbnail(tile.Info, ref budget);
                if (!icon || icon == tile.Preview.texture) continue;
                tile.Preview.texture = icon;
                Vector2 limits = tile.Rect.rect.size - new Vector2(18, 18);
                float scale = Mathf.Min(limits.x / icon.width, limits.y / icon.height);
                tile.Preview.rectTransform.sizeDelta = new Vector2(icon.width, icon.height) * Mathf.Max(0, scale);
                tile.Preview.enabled = true;
            }
        }

        private void LateUpdate()
        {
            if (!initialized) return;
            FitScrollbar();
            // Keep the new grid and its input handlers out of the tab click's release frame.
            if (pendingTab.HasValue && Time.frameCount != requestedFrame)
            {
                bool tab = pendingTab.Value;
                pendingTab = null;
                if (tab != showingUploaded) SetTab(tab);
            }
            if (!showingUploaded) return;
            if (!Mathf.Approximately(laidOutWidth, root.rect.width)) LayoutGrid();
            UpdatePreviews();
        }

        private void FitScrollbar()
        {
            if (!bar) return;
            float height = (resizeStockBar ? root.rect.height : stockBarSize.y) - HeaderHeight;
            bar.sizeDelta = new Vector2(stockBarSize.x, Mathf.Max(0f, height));
            bar.anchoredPosition = stockBarPosition - Vector2.up * HeaderHeight * bar.pivot.y;
        }

        private void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(SvgVinylCatalog.Folder);
                LegacyHelpers.OpenFolder(SvgVinylCatalog.Folder);
            }
            catch (Exception error)
            {
                Plugin.Warn("Cannot open SVG folder: " + error.Message);
                ShowStatus(ECTLocalization.IsRussian ? "Не удалось открыть папку SVG" : "Cannot open SVG folder");
            }
        }

        internal bool IsHeaderPress()
        {
            if (!toolbar || !isActiveAndEnabled) return false;
            if (Input.touchCount > 0) return toolbar.isMouseIntersect(Input.GetTouch(0).position);
            return (Input.GetMouseButtonDown(0) || Input.GetMouseButtonUp(0)) && toolbar.isMouseIntersect(Input.mousePosition);
        }

        private void ShowStatus(string message)
        {
            status.text = message;
            status.gameObject.SetActive(true);
        }

        private void Select(int slot)
        {
            if (!showingUploaded || !garage.carPaint || slot >= svgTiles.Count) return;
            var info = svgTiles[slot].Info;
            if (!SvgVinylCatalog.Texture(info))
            {
                ShowStatus(ECTLocalization.IsRussian ? "Ошибка SVG" : "Cannot render SVG");
                return;
            }
            var item = garage.editItem;
            garage.GetComponent<GarageTuningPanel>()?.FlushVinyls();
            garage.CarPaint_UI2EditEitem();
            float longest = .3f;
            if (item == null || garage.paintShowAsAdd)
                item = garage.carPaint.AddItem(info);
            else
                longest = item.size_y * Mathf.Max(1, item.acpect);
            item.SetSpriteInfo(info);
            item.acpect = info.GetSizeAcpect();
            item.size_y = longest / Mathf.Max(1, item.acpect);
            garage.SetLastSetItem(item);
            garage.carPaint.UpImage();
            garage.paintSprites.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (initialized && stockGrid && uploadedGrid && standard && uploaded && status) SetTab(false);
        }

        private void OnDisable() => pendingTab = null;

        private static void RemoveButton(MenuButtonEvent button)
        {
            if (!button) return;
            if (button.focusManger && button.focusManger.curActive == button) button.focusManger.ResetActive();
            var group = button.GetComponentInParent<MenuGroup>();
            if (group) group.buttons.Remove(button);
        }

        private void OnDestroy()
        {
            if (initialized && stockGrid && uploadedGrid && standard && uploaded && status) SetTab(false);
            foreach (var tile in stockTiles)
            {
                if (!tile.Sprite) continue;
                tile.Sprite.maskArea = tile.Mask;
                ((RectTransform)tile.Sprite.transform).anchoredPosition += new Vector2(0, HeaderHeight);
            }
            if (toolbar)
                foreach (var button in toolbar.GetComponentsInChildren<MenuButtonEvent>(true)) RemoveButton(button);
            foreach (var tile in svgTiles) RemoveButton(tile.Button);
            if (addTile != null) RemoveButton(addTile.Button);
            if (addTexture) Destroy(addTexture);
            if (bar)
            {
                if (scroll) scroll.resizeBar = resizeStockBar;
                bar.sizeDelta = stockBarSize;
                bar.anchoredPosition = stockBarPosition;
            }
            if (viewport) Destroy(viewport.gameObject);
            if (toolbar) Destroy(toolbar.gameObject);
            if (uploadedGrid) Destroy(uploadedGrid.gameObject);
            if (status) Destroy(status.gameObject);
        }
    }
}
