using System;
using UnityEngine;
using UnityEngine.UI;

namespace TacticalArena
{
    /// <summary>
    /// Shared look and building blocks of the interface.
    /// Sizes are pixels on a 1920x1080 canvas. Blue is always the local player, red the opponent.
    /// </summary>
    public partial class GameUIManager
    {
        // DARKROOM 35mm Palette: Silver Black, Film Grain Grey, Warm Tungsten, Safelight Crimson, Chemical NVG Green.
        private static readonly Color Blue = new Color32(0x2B, 0x2D, 0x32, 255);
        private static readonly Color Red = new Color32(0xE0, 0x1E, 0x28, 255);
        private static readonly Color Ink = new Color32(0x0B, 0x0B, 0x0D, 255);
        private static readonly Color InkHover = new Color32(0x26, 0x27, 0x2B, 255);
        private static readonly Color PaperHover = new Color32(0xE2, 0xE0, 0xDC, 255);
        private static readonly Color FilmSilver = new Color32(0xE6, 0xE4, 0xDF, 255);
        private static readonly Color FilmGrey = new Color32(0x6E, 0x70, 0x75, 255);
        private static readonly Color Tungsten = new Color32(0xFF, 0xE4, 0xB5, 255);
        private static readonly Color ChemGreen = new Color32(0x52, 0xF2, 0x7A, 255);
        private static readonly Color Danger = new Color32(0xE0, 0x1E, 0x28, 255);
        private static readonly Color Well = new Color(0.04f, 0.04f, 0.05f, 0.72f);
        private static readonly Color Rule = new Color(0.90f, 0.89f, 0.87f, 0.34f);
        private static readonly Color Clear = new Color(1f, 1f, 1f, 0f);

        private static readonly Vector2 TopLeft = new Vector2(0f, 1f), TopRight = new Vector2(1f, 1f), TopCenter = new Vector2(0.5f, 1f);
        private static readonly Vector2 BottomLeft = new Vector2(0f, 0f), BottomRight = new Vector2(1f, 0f), BottomCenter = new Vector2(0.5f, 0f);
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        private Font displayFont;   // Anton: headings and numbers
        private Font bodyFont;      // Archivo SemiBold: everything that is read
        private readonly Texture2D[] weaponIcons = new Texture2D[3];
        private Sprite ringSprite;
        private Texture2D fadeTexture, vignetteTexture;

        private void LoadKit()
        {
            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            displayFont = Resources.Load<Font>("UI/Fonts/Anton-Regular");
            bodyFont = Resources.Load<Font>("UI/Fonts/Archivo-SemiBold");
            if (displayFont == null) displayFont = fallback;
            if (bodyFont == null) bodyFont = fallback;
            for (int i = 0; i < 3; i++) weaponIcons[i] = Resources.Load<Texture2D>("UI/Weapon_" + i);

            const int s = 128;
            Texture2D ring = new Texture2D(s, s, TextureFormat.RGBA32, false);
            fadeTexture = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            vignetteTexture = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float r = new Vector2(x - c, y - c).magnitude;
                    ring.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(62f - r) * Mathf.Clamp01(r - 51f)));
                    float edge = Mathf.Max(Mathf.Abs(x - c), Mathf.Abs(y - c)) / c;
                    vignetteTexture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1.05f, edge))));
                }
            }
            for (int y = 0; y < 64; y++) fadeTexture.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, y / 63f)));
            ring.Apply(); fadeTexture.Apply(); vignetteTexture.Apply();
            ringSprite = Sprite.Create(ring, new Rect(0, 0, s, s), Center);
        }

        // --- Layout -----------------------------------------------------------------------------

        /// <summary>Fixed-size box. x and y are the distance from the given corner or edge, inwards.</summary>
        private static RectTransform At(Transform parent, string name, Vector2 corner, float x, float y, float w, float h)
        {
            RectTransform rt = NewRect(parent, name);
            rt.anchorMin = rt.anchorMax = rt.pivot = corner;
            rt.anchoredPosition = new Vector2(corner.x > 0.9f ? -x : x, corner.y > 0.9f ? -y : y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>Box stretched between two anchors with margins in pixels.</summary>
        private static RectTransform Stretch(Transform parent, string name, Vector2 min, Vector2 max, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            RectTransform rt = NewRect(parent, name);
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        private static RectTransform Fill(Transform parent, string name) => Stretch(parent, name, Vector2.zero, Vector2.one);

        /// <summary>Full-width row at a distance from the top of its parent.</summary>
        private static RectTransform Row(Transform parent, string name, float top, float height)
        {
            RectTransform rt = Stretch(parent, name, TopLeft, TopRight);
            rt.offsetMin = new Vector2(0, -top - height); rt.offsetMax = new Vector2(0, -top);
            return rt;
        }

        private static RectTransform NewRect(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        // --- Graphics ---------------------------------------------------------------------------

        private static Image Paint(RectTransform rt, Color color, bool blocksMouse = false)
        {
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = blocksMouse;
            return img;
        }

        /// <summary>Draws a crisp 4-edge hairline border inside the given RectTransform.</summary>
        private static void Frame(RectTransform rt, Color color, float thickness = 1.5f)
        {
            Paint(Stretch(rt, "BorderT", TopLeft, TopRight, 0, -thickness, 0, 0), color);
            Paint(Stretch(rt, "BorderB", BottomLeft, BottomRight, 0, 0, 0, -thickness), color);
            Paint(Stretch(rt, "BorderL", BottomLeft, TopLeft, 0, 0, -thickness, 0), color);
            Paint(Stretch(rt, "BorderR", BottomRight, TopRight, -thickness, 0, 0, 0), color);
        }

        private static RawImage Picture(RectTransform rt, Texture tex, Color color)
        {
            RawImage img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Photo that covers its parent at any screen shape without stretching.</summary>
        private static RectTransform Cover(Transform parent, string resource)
        {
            parent.gameObject.AddComponent<RectMask2D>();
            Texture2D tex = Resources.Load<Texture2D>(resource);
            RectTransform rt = Fill(parent, "Photo");
            Picture(rt, tex, tex != null ? Color.white : Clear);
            AspectRatioFitter fit = rt.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = tex != null ? (float)tex.width / tex.height : 1f;
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            return rt;
        }

        private RawImage Icon(Transform parent, int weapon, Vector2 corner, float x, float y, float width)
        {
            RawImage img = Picture(At(parent, "Icon", corner, x, y, width, width * 0.5f), weaponIcons[weapon], Color.white);
            return img;
        }

        private static Text Label(RectTransform rt, Font font, string content, int size, TextAnchor align, Color color)
        {
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.supportRichText = false;  // player names come from the other computer
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private Text Body(RectTransform rt, string content, int size, TextAnchor align = TextAnchor.MiddleLeft) => Label(rt, bodyFont, content, size, align, Color.white);
        private Text Heading(RectTransform rt, string content, int size, TextAnchor align = TextAnchor.MiddleLeft) => Label(rt, displayFont, content, size, align, Color.white);

        /// <summary>Shrinks long text (player names) so that it stays inside its box.</summary>
        private static Text ShrinkToFit(Text t)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = t.fontSize;
            t.resizeTextMinSize = 12;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        /// <summary>Keeps white HUD graphics readable on sky and sand.</summary>
        private static T OnScene<T>(T graphic) where T : Graphic
        {
            Outline o = graphic.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.30f);
            o.effectDistance = new Vector2(1.5f, 1.5f);
            Shadow s = graphic.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.45f);
            s.effectDistance = new Vector2(0f, -3f);
            return graphic;
        }

        private static void Line(RectTransform row) => Paint(Stretch(row, "Line", TopLeft, TopRight, 0, -2, 0, 0), Rule);

        // --- Controls ---------------------------------------------------------------------------

        private static Button Clickable(Graphic target, Color normal, Color hover, Action onClick)
        {
            target.raycastTarget = true;
            target.color = Color.white;
            Button b = target.gameObject.AddComponent<Button>();
            b.targetGraphic = target;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            Tint(b, normal, hover);
            b.onClick.AddListener(() => onClick?.Invoke());
            return b;
        }

        private static void Tint(Selectable s, Color normal, Color hover)
        {
            ColorBlock c = s.colors;
            c.normalColor = c.selectedColor = normal;
            c.highlightedColor = hover;
            c.pressedColor = Color.Lerp(normal, hover, 0.5f);
            c.fadeDuration = 0.06f;
            s.colors = c;
        }

        /// <summary>Solid button with a large label. White on the blue side, black on the red side.</summary>
        private Button SolidButton(RectTransform rt, string label, int size, bool dark, Action onClick)
        {
            Button b = Clickable(Paint(rt, Color.white), dark ? Ink : Color.white, dark ? InkHover : PaperHover, onClick);
            Heading(Stretch(rt, "Label", Vector2.zero, Vector2.one, 24, 0, 24, 0), label, size, TextAnchor.MiddleCenter).color = dark ? Color.white : Ink;
            return b;
        }

        /// <summary>Text that can be clicked. The whole box reacts, not only the letters.</summary>
        private static Button TextButton(Text label, Action onClick)
        {
            Paint(Fill(label.transform, "HitArea"), Clear, true);
            Button b = Clickable(label, Color.white, new Color(1f, 1f, 1f, 0.68f), onClick);
            return b;
        }

        private Slider SliderControl(Transform row, float min, float max, bool whole, float right, Action<float> onChange)
        {
            RectTransform rt = At(row, "Slider", new Vector2(1f, 0.5f), right, 0, 290, 44);
            Paint(rt, Clear, true);
            Paint(Stretch(rt, "Track", new Vector2(0, 0.5f), new Vector2(1, 0.5f), 0, -6, 0, -6), Well);
            RectTransform fill = NewRect(Stretch(rt, "FillArea", new Vector2(0, 0.5f), new Vector2(1, 0.5f), 0, -6, 0, -6), "Fill");
            fill.sizeDelta = Vector2.zero;
            Paint(fill, Color.white);
            RectTransform handle = NewRect(Fill(rt, "HandleArea"), "Handle");
            handle.sizeDelta = new Vector2(10, -12);
            Image knob = Paint(handle, Color.white, true);

            Slider s = rt.gameObject.AddComponent<Slider>();
            s.navigation = new Navigation { mode = Navigation.Mode.None };
            s.fillRect = fill; s.handleRect = handle; s.targetGraphic = knob;
            Tint(s, Color.white, PaperHover);
            s.minValue = min; s.maxValue = max; s.wholeNumbers = whole;
            s.onValueChanged.AddListener(v => onChange(v));
            return s;
        }
    }
}
