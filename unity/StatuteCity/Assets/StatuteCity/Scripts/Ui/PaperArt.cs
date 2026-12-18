using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// Textures and sprites of the desk, drawn in code from the previous game's CSS (UI spec §5.1, "画像素材なしでも可"):
    /// the paper's three-layer gradient, the ruled lines, soft shadows, the seal's radial gradient, pips and the warning mark.
    /// The wood of the desk comes from the ambientCG texture in Resources when present, with a drawn fallback.
    /// Everything is created once and kept for the session. Main thread only.
    /// </summary>
    public static class PaperArt
    {
        private static Texture2D _paperGradient, _ruled, _shadow, _wood, _vignette, _hatch;
        private static Sprite _shadowSprite, _circle, _sealFace, _ring, _triangle, _rounded;

        /// <summary>
        /// The paper's gradients (styles.css .paper): white 28% highlight around (15%, 8%), brown 16% stain around (85%, 95%),
        /// over the paper colour. Stretched over a panel, like the CSS percentages.
        /// </summary>
        public static Texture2D PaperGradient
        {
            get
            {
                if (_paperGradient != null) return _paperGradient;
                const int w = 128, h = 128;
                var t = NewTexture("PaperGradient", w, h, TextureWrapMode.Clamp);
                var px = new Color32[w * h];
                Color brown = new Color(120f / 255f, 90f / 255f, 50f / 255f);
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float u = (x + 0.5f) / w, v = 1f - (y + 0.5f) / h;   // v from the top, as in CSS
                        Color c = UiTheme.Paper;
                        c = Over(c, Color.white, 0.28f * Falloff(u, v, 0.15f, 0.08f));
                        c = Over(c, brown, 0.16f * Falloff(u, v, 0.85f, 0.95f));
                        px[y * w + x] = c;
                    }
                }
                t.SetPixels32(px);
                t.Apply(false, true);
                return _paperGradient = t;
            }
        }

        /// <summary>Ruled lines (repeating-linear-gradient 0deg, ink 2.5% 1px every 3px). Tiled with RawImage.uvRect.</summary>
        public static Texture2D Ruled
        {
            get
            {
                if (_ruled != null) return _ruled;
                var t = NewTexture("Ruled", 4, 3, TextureWrapMode.Repeat);
                t.filterMode = FilterMode.Point;
                var px = new Color32[12];
                Color line = UiTheme.WithAlpha(UiTheme.Ink, 0.025f);
                for (int i = 0; i < 12; i++) px[i] = i < 4 ? (Color32)line : new Color32(0, 0, 0, 0);
                t.SetPixels32(px);
                t.Apply(false, true);
                return _ruled = t;
            }
        }

        /// <summary>A soft black rectangle with blurred edges for drop shadows (9-sliced).</summary>
        public static Sprite Shadow
        {
            get
            {
                if (_shadowSprite != null) return _shadowSprite;
                const int s = 64, blur = 24;
                _shadow = NewTexture("Shadow", s, s, TextureWrapMode.Clamp);
                var px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        float dx = Mathf.Min(x + 0.5f, s - x - 0.5f) / blur;
                        float dy = Mathf.Min(y + 0.5f, s - y - 0.5f) / blur;
                        float a = Smooth(Mathf.Clamp01(dx)) * Smooth(Mathf.Clamp01(dy));
                        px[y * s + x] = new Color(0f, 0f, 0f, a);
                    }
                }
                _shadow.SetPixels32(px);
                _shadow.Apply(false, true);
                return _shadowSprite = Sprite.Create(_shadow, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(blur, blur, blur, blur));
            }
        }

        /// <summary>A white rectangle with 2px rounded corners (border-radius: 2px), 9-sliced, tinted by Image.color.</summary>
        public static Sprite Rounded
        {
            get
            {
                if (_rounded != null) return _rounded;
                const int s = 16;
                var t = NewTexture("Rounded", s, s, TextureWrapMode.Clamp);
                var px = new Color32[s * s];
                const float r = 2f;
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        float cx = Mathf.Clamp(x + 0.5f, r, s - r), cy = Mathf.Clamp(y + 0.5f, r, s - r);
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                        px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r + 0.5f - d));
                    }
                }
                t.SetPixels32(px);
                t.Apply(false, true);
                return _rounded = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(4, 4, 4, 4));
            }
        }

        private static Sprite _inkRing, _inkBleed;

        /// <summary>
        /// The ring of a stamped imprint (white, tint vermilion): a hand-inked ring whose width and density wander a little,
        /// with grain where the ink did not take (UI spec §11 D6, the physical stamp).
        /// </summary>
        public static Sprite InkRing
        {
            get
            {
                if (_inkRing != null) return _inkRing;
                const int s = 192;
                var t = NewTexture("InkRing", s, s, TextureWrapMode.Clamp);
                var px = new Color32[s * s];
                float c = s / 2f;
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        float dx = x + 0.5f - c, dy = y + 0.5f - c;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float ang = Mathf.Atan2(dy, dx);
                        float wobble = (Mathf.PerlinNoise(3.1f + Mathf.Cos(ang) * 1.7f, 7.3f + Mathf.Sin(ang) * 1.7f) - 0.5f) * 5f;
                        float outer = c - 4f + wobble * 0.6f, inner = outer - 13f - wobble;
                        float ring = Mathf.Clamp01(outer - d) * Mathf.Clamp01(d - inner);
                        float density = 0.72f + 0.28f * Mathf.PerlinNoise(x * 0.045f + 11f, y * 0.045f + 5f);
                        float grain = Mathf.PerlinNoise(x * 0.42f + 2f, y * 0.42f + 9f) < 0.26f ? 0.35f : 1f;
                        px[y * s + x] = new Color(1f, 1f, 1f, ring * density * grain);
                    }
                }
                t.SetPixels32(px);
                t.Apply(false, true);
                return _inkRing = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
            }
        }

        /// <summary>
        /// Ink soaking into the paper around a fresh imprint (white, tint vermilion): a soft blot with a ragged edge that
        /// grows for a moment after the stamp lands.
        /// </summary>
        public static Sprite InkBleed
        {
            get
            {
                if (_inkBleed != null) return _inkBleed;
                const int s = 160;
                var t = NewTexture("InkBleed", s, s, TextureWrapMode.Clamp);
                var px = new Color32[s * s];
                float c = s / 2f;
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        float dx = (x + 0.5f - c) / c, dy = (y + 0.5f - c) / c;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float n = Mathf.PerlinNoise(x * 0.06f + 4f, y * 0.06f + 1f) * 0.6f + Mathf.PerlinNoise(x * 0.17f + 8f, y * 0.17f + 3f) * 0.4f;
                        float edge = d + (n - 0.5f) * 0.32f;
                        float a = 1f - Smooth(Mathf.Clamp01((edge - 0.55f) / 0.4f));
                        a *= 0.55f + 0.45f * n;
                        px[y * s + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                t.SetPixels32(px);
                t.Apply(false, true);
                return _inkBleed = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
            }
        }

        /// <summary>A white anti-aliased disc (tint with Image.color).</summary>
        public static Sprite Circle
        {
            get { return _circle != null ? _circle : (_circle = Disc("Circle", 128, null)); }
        }

        /// <summary>
        /// The seal's face: radial-gradient(circle at 35% 30%, #C0574A, vermilion 60%, #7E2A21) on a disc.
        /// </summary>
        public static Sprite SealFace
        {
            get
            {
                if (_sealFace != null) return _sealFace;
                return _sealFace = Disc("SealFace", 192, (u, v) =>
                {
                    // Distance from the light point, normalised so that the farthest edge is about 1 (CSS farthest-corner).
                    float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.35f, 0.30f)) / 0.92f;
                    if (d < 0.6f) return Color.Lerp(UiTheme.SealLight, UiTheme.Vermilion, d / 0.6f);
                    return Color.Lerp(UiTheme.Vermilion, UiTheme.SealDark, Mathf.Clamp01((d - 0.6f) / 0.4f));
                });
            }
        }

        /// <summary>A ring 1.5/11 thick (the pip of the previous game), white, tinted by Image.color.</summary>
        public static Sprite Ring
        {
            get
            {
                if (_ring != null) return _ring;
                const int s = 66;   // 6x of 11px so the 1.5px border is 9px
                var t = NewTexture("Ring", s, s, TextureWrapMode.Clamp);
                var px = new Color32[s * s];
                float r = s / 2f, inner = r - 9f;
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                        float a = Mathf.Clamp01(r - d) * Mathf.Clamp01(d - inner);
                        px[y * s + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                t.SetPixels32(px);
                t.Apply(false, true);
                return _ring = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
            }
        }

        /// <summary>A warning triangle (white, tint with Image.color) with an exclamation mark cut out.</summary>
        public static Sprite Triangle
        {
            get
            {
                if (_triangle != null) return _triangle;
                const int s = 96;
                var t = NewTexture("Triangle", s, s, TextureWrapMode.Clamp);
                var px = new Color32[s * s];
                Vector2 a = new Vector2(s * 0.5f, s - 6f), b = new Vector2(6f, 10f), c = new Vector2(s - 6f, 10f);
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float inside = Mathf.Min(EdgeDist(p, a, b), Mathf.Min(EdgeDist(p, b, c), EdgeDist(p, c, a)));
                        float alpha = Mathf.Clamp01(inside + 0.5f);
                        // exclamation mark: a bar and a dot near the centre line
                        float cx = Mathf.Abs(p.x - s * 0.5f);
                        bool bar = cx < 5f && p.y > 36f && p.y < 70f;
                        bool dot = Vector2.Distance(p, new Vector2(s * 0.5f, 24f)) < 6f;
                        if (bar || dot) alpha = 0f;
                        px[y * s + x] = new Color(1f, 1f, 1f, alpha);
                    }
                }
                t.SetPixels32(px);
                t.Apply(false, true);
                return _triangle = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
            }
        }

        /// <summary>The desk's wood: the ambientCG texture (CC0) in Resources/Ui/Desk/Wood when present, otherwise drawn streaks.</summary>
        public static Texture2D Wood
        {
            get
            {
                if (_wood != null) return _wood;
                var found = Resources.Load<Texture2D>("Ui/Desk/Wood");
                if (found != null)
                {
                    found.wrapMode = TextureWrapMode.Repeat;
                    return _wood = found;
                }
                // Fallback after .desk: repeating-linear-gradient(92deg, black 7% 0 2px, transparent 2px 11px) and a faint lighter one.
                const int w = 256, h = 256;
                var t = NewTexture("WoodDrawn", w, h, TextureWrapMode.Repeat);
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float along = x + y * 0.035f;   // about 92 degrees
                        Color c = Color.white;
                        if (Mathf.Repeat(along, 11f) < 2f) c = Over(c, Color.black, 0.07f * 3f);
                        if (Mathf.Repeat(along * 1.04f + 7f, 23f) < 1f) c = Over(c, new Color(1f, 0.9f, 0.75f), 0.03f * 3f);
                        px[y * w + x] = c;
                    }
                }
                t.SetPixels32(px);
                t.Apply(true, true);
                return _wood = t;
            }
        }

        /// <summary>Top light and darkened edges over the desk (radial-gradient(ellipse at 30% 0%, warm 8%) plus a vignette).</summary>
        public static Texture2D Vignette
        {
            get
            {
                if (_vignette != null) return _vignette;
                const int w = 128, h = 64;
                var t = NewTexture("Vignette", w, h, TextureWrapMode.Clamp);
                var px = new Color32[w * h];
                Color warm = new Color(1f, 220f / 255f, 170f / 255f);
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float u = (x + 0.5f) / w, v = 1f - (y + 0.5f) / h;
                        float light = 0.08f * Falloff(u, v, 0.30f, 0.0f);
                        float ex = (u - 0.5f) * 2f, ey = (v - 0.5f) * 2f;
                        float edge = Mathf.Clamp01((ex * ex + ey * ey - 0.45f) / 1.55f) * 0.55f;
                        // premultiplied-ish: dark edge first, warm light on top
                        Color c = new Color(0f, 0f, 0f, edge);
                        if (light > 0f)
                        {
                            float a = light + c.a * (1f - light);
                            Color rgb = (warm * light + c * c.a * (1f - light)) / Mathf.Max(a, 1e-4f);
                            c = new Color(rgb.r, rgb.g, rgb.b, a);
                        }
                        px[y * w + x] = c;
                    }
                }
                t.SetPixels32(px);
                t.Apply(false, true);
                return _vignette = t;
            }
        }

        /// <summary>Diagonal hatch (legend-construction: 45deg ink 2px / paper 4px), tiled.</summary>
        public static Texture2D Hatch
        {
            get
            {
                if (_hatch != null) return _hatch;
                const int s = 12;
                var t = NewTexture("Hatch", s, s, TextureWrapMode.Repeat);
                var px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        px[y * s + x] = (x + y) % 6 < 2 ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 1f, 1f, 0f);
                    }
                }
                t.SetPixels32(px);
                t.Apply(false, true);
                return _hatch = t;
            }
        }

        /// <summary>A glyph sprite of the previous game's building symbols (white strokes, Resources/Ui/Glyphs).</summary>
        public static Sprite Glyph(string name)
        {
            var tex = Resources.Load<Texture2D>("Ui/Glyphs/" + name);
            if (tex == null) return Circle;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        private static Sprite Disc(string name, int s, System.Func<float, float, Color> fill)
        {
            var t = NewTexture(name, s, s, TextureWrapMode.Clamp);
            var px = new Color32[s * s];
            float r = s / 2f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    float a = Mathf.Clamp01(r - d);
                    Color c = fill == null ? Color.white : fill((x + 0.5f) / s, 1f - (y + 0.5f) / s);
                    c.a = a;
                    px[y * s + x] = c;
                }
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        }

        private static Texture2D NewTexture(string name, int w, int h, TextureWrapMode wrap)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = wrap, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
        }

        /// <summary>An ellipse falloff like CSS radial-gradient(ellipse at cx cy, colour, transparent 55%).</summary>
        private static float Falloff(float u, float v, float cx, float cy)
        {
            float rx = Mathf.Max(cx, 1f - cx), ry = Mathf.Max(cy, 1f - cy);   // farthest-corner sizing
            float d = Mathf.Sqrt(((u - cx) / rx) * ((u - cx) / rx) + ((v - cy) / ry) * ((v - cy) / ry)) / 1.4142f;
            return 1f - Mathf.Clamp01(d / 0.55f);
        }

        private static float Smooth(float x)
        {
            return x * x * (3f - 2f * x);
        }

        private static Color Over(Color under, Color over, float alpha)
        {
            return new Color(Mathf.Lerp(under.r, over.r, alpha), Mathf.Lerp(under.g, over.g, alpha), Mathf.Lerp(under.b, over.b, alpha), 1f);
        }

        private static float EdgeDist(Vector2 p, Vector2 a, Vector2 b)
        {
            // Signed distance to the edge a->b; positive inside for a counter-clockwise triangle.
            Vector2 e = b - a;
            Vector2 n = new Vector2(-e.y, e.x).normalized;
            return Vector2.Dot(p - a, n);
        }
    }
}
