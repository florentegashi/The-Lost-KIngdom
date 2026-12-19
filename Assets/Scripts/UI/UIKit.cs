using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LostKingdom
{
    /// <summary>
    /// The Lost Kingdom design system: palette, fonts, generated sprites and uGUI builders.
    /// All menus and HUD elements are built through here so the style stays consistent.
    /// </summary>
    public static class UIKit
    {
        // Palette: dark forest ink, aged gold, parchment and a cool magical accent.
        public static readonly Color Ink = new Color(.035f, .045f, .045f, .9f);
        public static readonly Color InkSoft = new Color(.05f, .065f, .062f, .72f);
        public static readonly Color Gold = new Color(.87f, .73f, .45f);
        public static readonly Color GoldDim = new Color(.62f, .5f, .3f);
        public static readonly Color Parchment = new Color(.92f, .85f, .7f);
        public static readonly Color TextMain = new Color(.93f, .9f, .82f);
        public static readonly Color TextDim = new Color(.72f, .7f, .62f);
        public static readonly Color Magic = new Color(.5f, .88f, 1f);
        public static readonly Color Danger = new Color(.95f, .4f, .42f);

        static TMP_FontAsset titleFont, bodyFont;
        public static TMP_FontAsset TitleFont => titleFont ? titleFont : titleFont = LoadFont("Fonts/Cinzel");
        public static TMP_FontAsset BodyFont => bodyFont ? bodyFont : bodyFont = LoadFont("Fonts/EBGaramond");

        static TMP_FontAsset LoadFont(string path)
        {
            var font = Resources.Load<Font>(path);
            TMP_FontAsset asset = null;
            if (font)
            {
                asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
                if (asset) asset.name = font.name + " (runtime SDF)";
            }
            if (!asset) asset = TMP_Settings.defaultFontAsset;
            else if (TMP_Settings.defaultFontAsset) asset.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };
            return asset;
        }

        // ---------- canvases and layout ----------
        public static Canvas CreateCanvas(Transform parent, string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (parent) go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>()) return;
            new GameObject("Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        public static RectTransform Stretch(RectTransform rect, Transform parent)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor; rect.pivot = anchor == Vector2.zero ? Vector2.zero : rect.pivot;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size;
            return rect;
        }

        public static RectTransform PlacePivot(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor; rect.pivot = pivot;
            rect.anchoredPosition = position; rect.sizeDelta = size;
            return rect;
        }

        // ---------- primitives ----------
        public static TMP_Text Text(Transform parent, string value, float size, Color color, TextAlignmentOptions align, TMP_FontAsset font = null)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.font = font ? font : BodyFont; t.text = value; t.fontSize = size; t.color = color; t.alignment = align;
            t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        public static Image Image(Transform parent, Sprite sprite, Color color, string name = "Image")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = false;
            if (sprite && sprite.border != Vector4.zero) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        /// <summary>Dark translucent panel with a thin aged-gold frame.</summary>
        public static Image Panel(Transform parent, string name, Color? tint = null)
        {
            var img = Image(parent, PanelSprite(), tint ?? Ink, name);
            img.raycastTarget = true;
            return img;
        }

        public static Button Button(Transform parent, string label, UnityAction onClick, Vector2 size, bool primary = false)
        {
            var go = new GameObject(label + " button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(UIButtonFx));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = ButtonSprite(); img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = primary ? new Color(.16f, .13f, .08f, .92f) : new Color(.06f, .075f, .07f, .78f);
            var button = go.GetComponent<Button>();
            var colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(1.25f, 1.2f, 1.1f); colors.pressedColor = new Color(.8f, .78f, .7f); colors.selectedColor = new Color(1.15f, 1.12f, 1.05f); colors.disabledColor = new Color(1, 1, 1, .35f); colors.fadeDuration = .12f; colors.colorMultiplier = 1.4f;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(onClick);
            var text = Text(go.transform, label.ToUpperInvariant(), size.y > 56 ? 24 : 20, primary ? Gold : TextMain, TextAlignmentOptions.Center, TitleFont);
            Stretch(text.rectTransform, go.transform);
            text.characterSpacing = 4;
            go.GetComponent<UIButtonFx>().label = text;
            return button;
        }

        /// <summary>Single-line text field with a caption above it, used by the account screens.</summary>
        public static TMP_InputField Input(Transform parent, string label, TMP_InputField.ContentType type, int limit, float width = 560)
        {
            var row = Rect(parent, label + " field"); row.sizeDelta = new Vector2(width, 84);
            var caption = Text(row, label, 20, TextDim, TextAlignmentOptions.BottomLeft);
            PlacePivot(caption.rectTransform, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(width, 28));
            var box = Image(row, ButtonSprite(), new Color(.06f, .075f, .07f, .95f), "Box"); box.raycastTarget = true;
            PlacePivot(box.rectTransform, new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(width, 52));
            var area = Rect(box.transform, "Text area"); Stretch(area, box.transform); area.offsetMin = new Vector2(18, 6); area.offsetMax = new Vector2(-18, -6);
            area.gameObject.AddComponent<RectMask2D>();
            var text = Text(area, "", 25, TextMain, TextAlignmentOptions.MidlineLeft); Stretch(text.rectTransform, area); text.textWrappingMode = TextWrappingModes.NoWrap;
            box.gameObject.SetActive(false); // TMP_InputField reads its references when it is enabled.
            var field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area; field.textComponent = text; field.targetGraphic = box;
            field.lineType = TMP_InputField.LineType.SingleLine; field.contentType = type; field.characterLimit = limit; field.richText = false;
            field.customCaretColor = true; field.caretColor = Gold; field.caretWidth = 2; field.selectionColor = new Color(.62f, .5f, .3f, .55f);
            var colors = field.colors; colors.highlightedColor = new Color(1.2f, 1.2f, 1.1f); colors.selectedColor = new Color(1.4f, 1.35f, 1.2f); colors.disabledColor = new Color(1, 1, 1, .4f); colors.colorMultiplier = 1.3f; field.colors = colors;
            box.gameObject.SetActive(true);
            return field;
        }

        public static Slider Slider(Transform parent, string label, float min, float max, float value, UnityAction<float> changed, float width = 560)
        {
            var row = Rect(parent, label + " row"); row.sizeDelta = new Vector2(width, 54);
            var caption = Text(row, label, 24, TextMain, TextAlignmentOptions.MidlineLeft);
            PlacePivot(caption.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero, new Vector2(width * .42f, 50));
            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            var srt = sliderGo.GetComponent<RectTransform>(); srt.SetParent(row, false);
            PlacePivot(srt, new Vector2(1, .5f), new Vector2(1, .5f), Vector2.zero, new Vector2(width * .55f, 22));
            var bg = Image(srt, PillSprite(), new Color(.12f, .13f, .12f, .95f), "Track"); Stretch(bg.rectTransform, srt); bg.rectTransform.offsetMin = new Vector2(0, 7); bg.rectTransform.offsetMax = new Vector2(0, -7);
            var fillArea = Rect(srt, "Fill Area"); Stretch(fillArea, srt); fillArea.offsetMin = new Vector2(4, 7); fillArea.offsetMax = new Vector2(-12, -7);
            var fill = Image(fillArea, PillSprite(), GoldDim, "Fill"); Stretch(fill.rectTransform, fillArea);
            var handleArea = Rect(srt, "Handle Area"); Stretch(handleArea, srt); handleArea.offsetMin = new Vector2(10, 0); handleArea.offsetMax = new Vector2(-10, 0);
            var handle = Image(handleArea, DiamondSprite(), Gold, "Handle"); handle.rectTransform.sizeDelta = new Vector2(24, 24); handle.raycastTarget = true;
            var slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fill.rectTransform; slider.handleRect = handle.rectTransform; slider.targetGraphic = handle;
            slider.minValue = min; slider.maxValue = max; slider.value = value;
            if (changed != null) slider.onValueChanged.AddListener(changed);
            return slider;
        }

        public static Toggle Toggle(Transform parent, string label, bool value, UnityAction<bool> changed, float width = 560)
        {
            var row = new GameObject(label + " toggle", typeof(RectTransform), typeof(Toggle)).GetComponent<RectTransform>();
            row.SetParent(parent, false); row.sizeDelta = new Vector2(width, 54);
            var caption = Text(row, label, 24, TextMain, TextAlignmentOptions.MidlineLeft);
            PlacePivot(caption.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero, new Vector2(width * .7f, 50));
            var box = Image(row, ButtonSprite(), new Color(.08f, .09f, .085f, .95f), "Box"); box.raycastTarget = true;
            PlacePivot(box.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), Vector2.zero, new Vector2(34, 34));
            var check = Image(box.transform, DiamondSprite(), Gold, "Check"); Place(check.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(18, 18));
            var toggle = row.GetComponent<Toggle>(); toggle.targetGraphic = box; toggle.graphic = check; toggle.isOn = value;
            if (changed != null) toggle.onValueChanged.AddListener(changed);
            return toggle;
        }

        public static VerticalLayoutGroup Column(RectTransform rect, float spacing, TextAnchor align = TextAnchor.UpperCenter)
        {
            var v = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing; v.childAlignment = align; v.childControlWidth = false; v.childControlHeight = false; v.childForceExpandWidth = false; v.childForceExpandHeight = false;
            return v;
        }

        // ---------- generated sprites ----------
        static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        public static Sprite PanelSprite() => Rounded("panel", 64, 14, 1.6f, new Color(1, 1, 1, 1), new Color(.87f, .73f, .45f, 1), true);
        public static Sprite ButtonSprite() => Rounded("button", 48, 8, 1.3f, Color.white, new Color(.87f, .73f, .45f, 1), false);
        public static Sprite PillSprite() => Rounded("pill", 32, 15, 0, Color.white, Color.white, false);
        public static Sprite SoftSprite() => Rounded("soft", 64, 30, 0, Color.white, Color.white, false, 18);

        static Sprite Rounded(string key, int size, float radius, float border, Color fill, Color borderColor, bool innerShade, float feather = 1.2f)
        {
            if (Sprites.TryGetValue(key, out var cached) && cached) return cached;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "LK " + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            float half = size * .5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float px0 = Mathf.Abs(x + .5f - half) - (half - radius - 1), py0 = Mathf.Abs(y + .5f - half) - (half - radius - 1);
                    float outside = new Vector2(Mathf.Max(px0, 0), Mathf.Max(py0, 0)).magnitude + Mathf.Min(Mathf.Max(px0, py0), 0) - radius;
                    float alpha = Mathf.Clamp01(-outside / feather);
                    Color c = fill;
                    if (innerShade) { float v = y / (float)size; c = new Color(fill.r, fill.g, fill.b, 1) * Mathf.Lerp(.82f, 1.05f, v); c.a = 1; }
                    if (border > 0)
                    {
                        float edge = Mathf.Clamp01(1 - Mathf.Abs(outside + border * 1.4f) / border);
                        c = Color.Lerp(c, borderColor, edge * .9f);
                    }
                    c.a *= alpha;
                    px[y * size + x] = c;
                }
            tex.SetPixels(px); tex.Apply();
            float b = radius + 2;
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            Sprites[key] = sprite;
            return sprite;
        }

        /// <summary>Thin gold rule with a diamond in the centre, used under headings.</summary>
        public static Sprite Divider()
        {
            if (Sprites.TryGetValue("divider", out var cached) && cached) return cached;
            const int w = 512, h = 24;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float cx = Mathf.Abs(x - w * .5f), cy = Mathf.Abs(y - h * .5f);
                    float line = Mathf.Clamp01(1.2f - cy) * Mathf.Clamp01(1 - cx / (w * .5f)) * Mathf.Clamp01((cx - 18) / 6f);
                    float diamond = Mathf.Clamp01((9 - (cx + cy)) * .9f);
                    float ring = Mathf.Clamp01(1 - Mathf.Abs((cx + cy) - 12) * .8f) * Mathf.Clamp01(1 - cx / 14);
                    float a = Mathf.Max(line, Mathf.Max(diamond, ring));
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply();
            return Sprites["divider"] = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, .5f));
        }

        public static Sprite DiamondSprite()
        {
            if (Sprites.TryGetValue("diamond", out var cached) && cached) return cached;
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = (Mathf.Abs(x + .5f - s * .5f) + Mathf.Abs(y + .5f - s * .5f) * .78f) / (s * .5f);
                    float a = Mathf.Clamp01((1 - d) * 18);
                    float shade = Mathf.Lerp(.75f, 1.1f, (x + y) / (2f * s));
                    tex.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            tex.Apply();
            return Sprites["diamond"] = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f));
        }

        /// <summary>Faceted crystal icon used by the crystal counter and notifications.</summary>
        public static Sprite CrystalSprite()
        {
            if (Sprites.TryGetValue("crystal", out var cached) && cached) return cached;
            const int w = 64, h = 96;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + .5f) / w * 2 - 1, ny = (y + .5f) / h;
                    float halfWidth = ny < .3f ? ny / .3f * .78f : ny < .72f ? .78f : (1 - ny) / .28f * .78f;
                    float inside = halfWidth - Mathf.Abs(nx);
                    float a = Mathf.Clamp01(inside * 40);
                    float facet = nx < 0 ? .78f : 1.05f; if (ny > .72f) facet += .15f; if (Mathf.Abs(nx) < .05f) facet += .2f;
                    float edge = Mathf.Clamp01(1 - inside * 22);
                    float v = Mathf.Clamp01(facet + edge * .35f);
                    tex.SetPixel(x, y, new Color(v, v, v, a));
                }
            tex.Apply();
            return Sprites["crystal"] = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, .5f));
        }

        /// <summary>Radial vignette used to frame menus and cinematics.</summary>
        public static Sprite VignetteSprite()
        {
            if (Sprites.TryGetValue("vignette", out var cached) && cached) return cached;
            const int s = 256;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + .5f) / s * 2 - 1, dy = (y + .5f) / s * 2 - 1;
                    float d = Mathf.Sqrt(dx * dx * .8f + dy * dy);
                    tex.SetPixel(x, y, new Color(0, 0, 0, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, 1.35f, d))));
                }
            tex.Apply();
            return Sprites["vignette"] = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f));
        }

        public static Sprite GlowSprite()
        {
            if (Sprites.TryGetValue("glow", out var cached) && cached) return cached;
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(s * .5f, s * .5f)) / (s * .5f);
                    float a = Mathf.Pow(Mathf.Clamp01(1 - d), 2.2f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply();
            return Sprites["glow"] = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f));
        }
    }

    /// <summary>Subtle hover/selection feedback for menu buttons: label brightens, slight scale, soft click sound.</summary>
    public sealed class UIButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IPointerClickHandler, ISubmitHandler
    {
        public TMP_Text label;
        float target = 1, current = 1;
        Color baseColor;
        void Start() => RememberColor();
        // A button can be selected before its first frame, so the normal colour is read the first time it is needed.
        void RememberColor() { if (label && baseColor.a <= 0) baseColor = label.color; }
        void OnDisable() { target = current = 1; transform.localScale = Vector3.one; if (label && baseColor.a > 0) label.color = baseColor; }
        public void OnPointerEnter(PointerEventData e) { Hover(true); }
        public void OnPointerExit(PointerEventData e) { Hover(false); }
        public void OnSelect(BaseEventData e) { Hover(true); }
        public void OnDeselect(BaseEventData e) { Hover(false); }
        public void OnPointerClick(PointerEventData e) { Click(); }
        public void OnSubmit(BaseEventData e) { Click(); }
        void Click() { if (AudioDirector.Instance) AudioDirector.Instance.PlayUI(Sfx.UIClick); }
        void Hover(bool on)
        {
            var button = GetComponent<Button>();
            if (button && !button.interactable) return;
            RememberColor();
            target = on ? 1.035f : 1f;
            if (label) label.color = on ? Color.Lerp(baseColor, Color.white, .45f) : baseColor;
            if (on && AudioDirector.Instance) AudioDirector.Instance.PlayUI(Sfx.UIHover);
        }
        void Update()
        {
            current = Mathf.Lerp(current, target, 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime));
            transform.localScale = Vector3.one * current;
        }
    }
}
