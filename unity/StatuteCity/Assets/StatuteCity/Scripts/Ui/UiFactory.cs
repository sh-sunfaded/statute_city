using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace StatuteCity.Game.Ui
{
    /// <summary>Keeps a text's base size so the player's text scale (1 / 1.15 / 1.3) can be applied at any time.</summary>
    public sealed class ScaledText : MonoBehaviour
    {
        private static readonly List<ScaledText> All = new List<ScaledText>();

        public float BaseSize;
        public TMP_Text Text;

        /// <summary>Above 0: the text may shrink down to this share of its size to fit its box (UiFactory.ShrinkToFit).</summary>
        public float MinRatio;

        public static void ApplyAll(float scale)
        {
            foreach (ScaledText s in All)
            {
                if (s != null && s.Text != null) s.Apply(scale);
            }
        }

        public void Apply(float scale)
        {
            float size = BaseSize * scale;
            Text.fontSize = size;
            Text.enableAutoSizing = MinRatio > 0f;
            if (MinRatio > 0f)
            {
                Text.fontSizeMax = size;
                Text.fontSizeMin = size * MinRatio;
            }
        }

        private void Awake()
        {
            All.Add(this);
        }

        private void OnDestroy()
        {
            All.Remove(this);
        }
    }

    /// <summary>A sheet of paper on the desk (UI spec §5.1): two shadows, the paper colour, its gradients and ruled lines.</summary>
    public sealed class PaperPanel
    {
        public RectTransform Root;     // positioned by the desk layout
        public RectTransform Sheet;    // the paper itself (rotated for the newspaper)
        public RectTransform Content;  // padded area for the panel's contents
        public CanvasGroup Group;      // for paper-fade
        public UnityEngine.UI.Image[] Shadows;
        public UnityEngine.UI.RawImage Ruled;
        public float Lift;             // canvas units above the desk (the paper's thickness and the gap to its shadow)
    }

    /// <summary>Small helpers that build uGUI objects in code (the project builds its scene at startup, no prefabs).</summary>
    public static class UiFactory
    {
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent != null ? parent.gameObject.layer : 5;   // 5 = UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Stretches to the parent with offsets (left, top, right, bottom) inside it.</summary>
        public static RectTransform Stretch(RectTransform rt, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Anchors at the top-left corner of the parent; position and size in canvas units, y downwards.</summary>
        public static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static UnityEngine.UI.Image Image(string name, Transform parent, Color color, Sprite sprite = null, bool sliced = false)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static UnityEngine.UI.RawImage Raw(string name, Transform parent, Texture texture, Color color)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<UnityEngine.UI.RawImage>();
            img.texture = texture;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft, float letterSpacingEm = 0f, float cssLineHeight = 0f)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = size * UiSettings.TextScale;
            t.color = color;
            t.alignment = align;
            t.characterSpacing = UiTheme.Em(letterSpacingEm);
            if (cssLineHeight > 0f) t.lineSpacing = UiTheme.LineHeight(cssLineHeight);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.richText = true;
            var s = rt.gameObject.AddComponent<ScaledText>();
            s.BaseSize = size;
            s.Text = t;
            return t;
        }

        /// <summary>
        /// Lets a one-line label in a fixed-width column shrink (down to <paramref name="minRatio"/> of its size) instead of
        /// ending in "…" at a large text scale (PC play check F9: 「福祉/教育/…」 at 1.3).
        /// </summary>
        public static void ShrinkToFit(TMP_Text text, float minRatio)
        {
            var s = text.GetComponent<ScaledText>();
            if (s == null) return;
            s.MinRatio = minRatio;
            s.Apply(UiSettings.TextScale);
        }

        /// <summary>A paper sheet with its shadows (styles.css .paper: 0 2px 3px black 25% and 0 10px 24px black 30%).</summary>
        public static PaperPanel Paper(string name, Transform parent, float padX, float padY)
        {
            var p = new PaperPanel();
            p.Root = Rect(name, parent);
            p.Group = p.Root.gameObject.AddComponent<CanvasGroup>();
            p.Sheet = Stretch(Rect("Sheet", p.Root));

            var near = Image("ShadowNear", p.Sheet, new Color(0f, 0f, 0f, 0.25f), PaperArt.Shadow, true);
            Stretch(near.rectTransform, -3f, -3f + 2f, -3f, -3f - 2f);
            near.pixelsPerUnitMultiplier = 24f / 3f;   // the sprite's 24px blur drawn as a 3-unit blur
            var far = Image("ShadowFar", p.Sheet, new Color(0f, 0f, 0f, 0.30f), PaperArt.Shadow, true);
            Stretch(far.rectTransform, -24f, -24f + 10f, -24f, -24f - 10f);
            far.transform.SetAsFirstSibling();
            p.Shadows = new[] { near, far };

            var body = Image("Paper", p.Sheet, UiTheme.Paper, PaperArt.Rounded, true);
            Stretch(body.rectTransform);
            var grad = Raw("Gradient", p.Sheet, PaperArt.PaperGradient, Color.white);
            Stretch(grad.rectTransform, 1f, 1f, 1f, 1f);
            p.Ruled = Raw("Ruled", p.Sheet, PaperArt.Ruled, Color.white);
            Stretch(p.Ruled.rectTransform, 1f, 1f, 1f, 1f);
            p.Ruled.gameObject.AddComponent<TileToSize>().Unit = new Vector2(4f, 3f);
            // the inset highlight (0 1px 0 white 30% inset)
            var hl = Image("Highlight", p.Sheet, new Color(1f, 1f, 1f, 0.30f));
            hl.rectTransform.anchorMin = new Vector2(0f, 1f);
            hl.rectTransform.anchorMax = new Vector2(1f, 1f);
            hl.rectTransform.pivot = new Vector2(0.5f, 1f);
            hl.rectTransform.offsetMin = new Vector2(2f, -1f);
            hl.rectTransform.offsetMax = new Vector2(-2f, 0f);

            p.Content = Stretch(Rect("Content", p.Sheet), padX, padY, padX, padY);
            return p;
        }

        /// <summary>
        /// Puts a paper's contents in a vertical scroll view (UI spec §2: the side columns may scroll). The returned content is
        /// at least as tall as the paper, so flexible children still stretch when there is room; when there is not, the
        /// contents keep their preferred heights and scroll instead of overlapping.
        /// </summary>
        public static RectTransform ScrollContent(PaperPanel p)
        {
            return ScrollIn(p.Content);
        }

        /// <summary>
        /// A scroll view over the upper part of a paper and a footer pinned to its bottom (the footer is as tall as its
        /// contents, the scroll view takes the rest, at least 48 units). Used where something must stay in view on a short
        /// paper: the RIA preview next to the seal, the ledger's folded detail bars (device check findings 2, 3 and 5).
        /// </summary>
        public static RectTransform ScrollWithFooter(PaperPanel p, float spacing, out RectTransform footer)
        {
            VStack(p.Content, spacing);
            var upper = Rect("Upper", p.Content);
            Layout(upper, 0f, 1f, 48f);
            footer = Rect("Footer", p.Content);
            return ScrollIn(upper);
        }

        private static RectTransform ScrollIn(RectTransform host)
        {
            var scroll = host.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20f;
            var viewport = Stretch(Rect("Viewport", host));
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var hit = viewport.gameObject.AddComponent<UnityEngine.UI.Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);   // catches drags for the scroll
            var c = Rect("Rows", viewport);
            c.anchorMin = new Vector2(0f, 1f);
            c.anchorMax = new Vector2(1f, 1f);
            c.pivot = new Vector2(0.5f, 1f);
            c.sizeDelta = Vector2.zero;
            var fit = c.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fit.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            var fill = c.gameObject.AddComponent<FillViewport>();
            fill.Viewport = viewport;
            scroll.viewport = viewport;
            scroll.content = c;
            return c;
        }

        /// <summary>A flat text button. The touch area is at least 48 units high even when the visible label is smaller.</summary>
        public static UnityEngine.UI.Button Button(string name, Transform parent, string label, TMP_FontAsset font, float size,
            Color textColor, Color background, UnityAction onClick, out TextMeshProUGUI text)
        {
            var bg = Image(name, parent, background, PaperArt.Rounded, true);
            bg.raycastTarget = true;
            var b = bg.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = bg;
            var colors = b.colors;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.disabledColor = new Color(0.7f, 0.7f, 0.7f, 0.6f);
            colors.fadeDuration = 0.08f;
            b.colors = colors;
            if (onClick != null) b.onClick.AddListener(onClick);
            text = Text("Label", bg.transform, font, size, textColor, TextAlignmentOptions.Center);
            Stretch(text.rectTransform, 6f, 0f, 6f, 0f);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.text = label;
            return b;
        }

        /// <summary>
        /// Lays a paper on the 3D desk (UI spec §11 D6): the sheet floats <paramref name="lift"/> units above the desk, its
        /// shadows stay on the desk (offset away from the lamp at the top left), and its front and side edges hang down to the
        /// desk so the paper shows a little thickness. Edges are drawn before the sheet, so the sheet hides them where they overlap.
        /// </summary>
        public static void Raise(PaperPanel p, float lift)
        {
            p.Lift = lift;
            Vector3 a = p.Sheet.anchoredPosition3D;
            p.Sheet.anchoredPosition3D = new Vector3(a.x, a.y, -lift);
            foreach (var sh in p.Shadows)
            {
                RectTransform rt = sh.rectTransform;
                rt.anchoredPosition3D = new Vector3(rt.anchoredPosition3D.x + lift * 0.8f, rt.anchoredPosition3D.y, lift);
            }
            int index = p.Shadows.Length;
            Edge(p.Sheet, "EdgeFront", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, lift), Quaternion.Euler(-90f, 0f, 0f), 0.70f, index++);
            Edge(p.Sheet, "EdgeLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0.5f), new Vector2(lift, 0f), Quaternion.Euler(0f, 90f, 0f), 0.84f, index++);
            Edge(p.Sheet, "EdgeRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(lift, 0f), Quaternion.Euler(0f, -90f, 0f), 0.62f, index);
        }

        private static void Edge(RectTransform sheet, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size, Quaternion rotation, float shade, int sibling)
        {
            var img = Image(name, sheet, new Color(UiTheme.Paper.r * shade, UiTheme.Paper.g * shade, UiTheme.Paper.b * shade, 1f));
            RectTransform rt = img.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition3D = Vector3.zero;
            rt.localRotation = rotation;
            rt.SetSiblingIndex(sibling);
        }

        /// <summary>Keeps a text at least as tall as its lines in a layout group (a squeezed headline would overlap the body).</summary>
        public static void KeepHeight(TMP_Text text)
        {
            var k = text.gameObject.AddComponent<MinIsPreferred>();
            k.Text = text;
        }

        public static UnityEngine.UI.LayoutElement Layout(Component c, float preferredHeight = -1f, float flexibleHeight = -1f, float minHeight = -1f)
        {
            var le = c.gameObject.GetComponent<UnityEngine.UI.LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredHeight = preferredHeight;
            le.flexibleHeight = flexibleHeight;
            le.minHeight = minHeight;
            return le;
        }

        public static UnityEngine.UI.VerticalLayoutGroup VStack(RectTransform rt, float spacing, int padL = 0, int padT = 0, int padR = 0, int padB = 0)
        {
            var v = rt.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padL, padR, padT, padB);
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            v.childAlignment = TextAnchor.UpperLeft;
            return v;
        }

        public static UnityEngine.UI.HorizontalLayoutGroup HStack(RectTransform rt, float spacing, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var h = rt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            h.childAlignment = align;
            return h;
        }

        /// <summary>A double rule (border-bottom: 3px double ink): two 1px lines with a 1px gap.</summary>
        public static RectTransform DoubleRule(string name, Transform parent, Color color)
        {
            var rt = Rect(name, parent);
            Layout(rt, 3f, 0f, 3f);
            var a = Image("Top", rt, color);
            a.rectTransform.anchorMin = new Vector2(0f, 1f);
            a.rectTransform.anchorMax = new Vector2(1f, 1f);
            a.rectTransform.pivot = new Vector2(0.5f, 1f);
            a.rectTransform.sizeDelta = new Vector2(0f, 1f);
            var b = Image("Bottom", rt, color);
            b.rectTransform.anchorMin = new Vector2(0f, 0f);
            b.rectTransform.anchorMax = new Vector2(1f, 0f);
            b.rectTransform.pivot = new Vector2(0.5f, 0f);
            b.rectTransform.sizeDelta = new Vector2(0f, 1f);
            return rt;
        }

        public static UnityEngine.UI.Image Rule(string name, Transform parent, Color color, float thickness = 1f)
        {
            var img = Image(name, parent, color);
            Layout(img, thickness, 0f, thickness);
            return img;
        }

        public static string Signed(int fixedPoint)
        {
            // presentation only: fixed-point weights (SCALE 1000) shown with two decimals
            float v = fixedPoint / 1000f;
            return (v >= 0f ? "+" : "\u2212") + Math.Abs(v).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Keeps a RawImage's uvRect tiled so its texture repeats every Unit canvas units (for the ruled lines and the wood).</summary>
    [RequireComponent(typeof(UnityEngine.UI.RawImage))]
    public sealed class TileToSize : MonoBehaviour
    {
        public Vector2 Unit = new Vector2(64f, 64f);
        private UnityEngine.UI.RawImage _img;
        private Vector2 _last;

        private void LateUpdate()
        {
            if (_img == null) _img = GetComponent<UnityEngine.UI.RawImage>();
            Vector2 size = ((RectTransform)transform).rect.size;
            if (size == _last) return;
            _last = size;
            _img.uvRect = new Rect(0f, 0f, size.x / Mathf.Max(1f, Unit.x), size.y / Mathf.Max(1f, Unit.y));
        }
    }
}

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// Makes a scroll view's content at least as tall as its viewport: a LayoutElement at priority 0 offers the viewport height
    /// as a preferred height next to the layout group's own, and the larger wins.
    /// </summary>
    public sealed class FillViewport : MonoBehaviour
    {
        public RectTransform Viewport;
        private UnityEngine.UI.LayoutElement _le;
        private float _last = -1f;

        private void LateUpdate()
        {
            if (Viewport == null) return;
            if (_le == null)
            {
                _le = gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                _le.layoutPriority = 0;
            }
            float h = Viewport.rect.height;
            if (Mathf.Approximately(h, _last)) return;
            _last = h;
            _le.preferredHeight = h;
            UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }
    }
}

namespace StatuteCity.Game.Ui
{
    /// <summary>Offers a text's preferred height as its minimum height to the layout system (above the text's own values).</summary>
    public sealed class MinIsPreferred : UnityEngine.EventSystems.UIBehaviour, UnityEngine.UI.ILayoutElement
    {
        public TMP_Text Text;

        public void CalculateLayoutInputHorizontal() { }
        public void CalculateLayoutInputVertical() { }
        public float minWidth { get { return -1f; } }
        public float preferredWidth { get { return -1f; } }
        public float flexibleWidth { get { return -1f; } }
        public float minHeight { get { return Text != null && Text.isActiveAndEnabled ? Text.preferredHeight : -1f; } }
        public float preferredHeight { get { return -1f; } }
        public float flexibleHeight { get { return -1f; } }
        public int layoutPriority { get { return 2; } }
    }
}
