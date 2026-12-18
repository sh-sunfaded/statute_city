using System.Collections.Generic;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// Geometry and material helpers for the terrain model (D13, UI spec §16): flat-shaded Unlit materials with baked
    /// vertex colours, no real-time lights or shadows; static plates, roads and buildings are merged into a handful of
    /// meshes. Main thread only.
    /// </summary>
    public static class DioramaArt
    {
        private static readonly Vector3 KeyLight = new Vector3(-0.45f, 0.80f, 0.38f).normalized;
        private static readonly Vector3 FillLight = new Vector3(0.25f, 0.35f, -0.90f).normalized;
        private static readonly Color GlyphInk = new Color(0.40f, 0.33f, 0.25f, 1f);
        private static Shader _shader;
        private static bool _shaderWarned;
        private static Texture2D _blob;
        private static readonly Dictionary<string, Texture2D> GlyphTextures = new Dictionary<string, Texture2D>();
        private static readonly Color SolidWhite = new Color(1f, 1f, 1f, 1f);

        /// <summary>Baked lighting in the desk's lamp direction: a bright top and readable front faces.</summary>
        public static Color Shade(Color baseColor, Vector3 normal, float alpha)
        {
            Vector3 n = normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.up;
            float key = Mathf.Max(0f, Vector3.Dot(n, KeyLight));
            float fill = Mathf.Max(0f, Vector3.Dot(n, FillLight));
            float shade = Mathf.Clamp(0.55f + 0.42f * key + 0.18f * fill, 0.45f, 1.05f);
            return new Color(baseColor.r * shade, baseColor.g * shade, baseColor.b * shade, alpha * baseColor.a);
        }

        public static Shader Shader
        {
            get
            {
                if (_shader != null) return _shader;
                _shader = UnityEngine.Shader.Find("Hidden/StatuteCity/Diorama");
                if (_shader == null && !_shaderWarned)
                {
                    _shaderWarned = true;
                    Debug.LogWarning("[StatuteCity] Diorama shader unavailable: the terrain model will not be drawn");
                }
                return _shader;
            }
        }

        public static Material MakeMaterial(Texture mainTexture, float glyphMix, int renderQueue)
        {
            Shader shader = Shader;
            if (shader == null) return null;
            var m = new Material(shader) { hideFlags = HideFlags.DontSave };
            m.SetTexture("_MainTex", mainTexture != null ? mainTexture : Texture2D.whiteTexture);
            m.SetColor("_GlyphInk", GlyphInk);
            m.SetFloat("_GlyphMix", glyphMix);
            m.SetColor("_Color", SolidWhite);
            m.renderQueue = renderQueue;
            return m;
        }

        public static Texture2D GlyphTexture(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (GlyphTextures.TryGetValue(name, out Texture2D tex) && tex != null) return tex;
            tex = Resources.Load<Texture2D>("Ui/Glyphs/" + name);
            if (tex == null) Debug.LogWarning("[StatuteCity] building glyph missing: Ui/Glyphs/" + name);
            GlyphTextures[name] = tex;
            return tex;
        }

        /// <summary>A soft round shadow blob drawn into a small texture (no real-time shadows; research loop 10).</summary>
        public static Texture2D BlobTexture
        {
            get
            {
                if (_blob != null) return _blob;
                const int s = 64;
                _blob = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "DioramaBlob", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                var px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        float dx = ((x + 0.5f) / s) * 2f - 1f;
                        float dy = ((y + 0.5f) / s) * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - r) * 1.45f));
                        px[y * s + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                    }
                }
                _blob.SetPixels32(px);
                _blob.Apply(false, true);
                return _blob;
            }
        }
    }

    /// <summary>Accumulates flat-shaded quads into one mesh with several submeshes (one material each).</summary>
    public sealed class DioramaMeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int>[] _triangles;

        public DioramaMeshBuilder(int submeshes)
        {
            _triangles = new List<int>[Mathf.Max(1, submeshes)];
            for (int i = 0; i < _triangles.Length; i++) _triangles[i] = new List<int>();
        }

        public int VertexCount { get { return _vertices.Count; } }

        public bool HasTriangles
        {
            get
            {
                for (int i = 0; i < _triangles.Length; i++) if (_triangles[i].Count > 0) return true;
                return false;
            }
        }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color color,
            Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, int submesh)
        {
            int baseIndex = _vertices.Count;
            Vector3 n = normal.normalized;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c); _vertices.Add(d);
            _normals.Add(n); _normals.Add(n); _normals.Add(n); _normals.Add(n);
            _uvs.Add(ua); _uvs.Add(ub); _uvs.Add(uc); _uvs.Add(ud);
            _colors.Add(color); _colors.Add(color); _colors.Add(color); _colors.Add(color);
            List<int> tris = _triangles[Mathf.Clamp(submesh, 0, _triangles.Length - 1)];
            tris.Add(baseIndex); tris.Add(baseIndex + 1); tris.Add(baseIndex + 2);
            tris.Add(baseIndex); tris.Add(baseIndex + 2); tris.Add(baseIndex + 3);
        }

        /// <summary>
        /// A box standing on y = <paramref name="y0"/>, centred at (cx, cz), turned by yawDeg around the vertical axis.
        /// The top face goes to <paramref name="topSubmesh"/> (0 = solid tint) and the four sides to
        /// <paramref name="sideSubmesh"/> (1..5 = the glyph side materials, 0 = solid tint).
        /// </summary>
        public void AddBox(float cx, float cz, float w, float d, float y0, float h, float yawDeg, Color baseColor, float alpha,
            int topSubmesh, int sideSubmesh, float uvX = 1f, float uvY = 1f)
        {
            Quaternion q = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 centre = new Vector3(cx, 0f, cz);
            float hx = w * 0.5f, hz = d * 0.5f, top = y0 + h;

            Vector3 P(float lx, float y, float lz) { return centre + q * new Vector3(lx, y, lz); }

            // top
            Color topColor = DioramaArt.Shade(baseColor, q * Vector3.up, alpha);
            AddQuad(
                P(-hx, top, hz), P(hx, top, hz), P(hx, top, -hz), P(-hx, top, -hz), q * Vector3.up, topColor,
                new Vector2(0f, uvY), new Vector2(uvX, uvY), new Vector2(uvX, 0f), new Vector2(0f, 0f), topSubmesh);

            // sides: front (-Z), back (+Z), left (-X), right (+X)
            AddSide(P, q, baseColor, alpha, sideSubmesh, uvX, uvY, new Vector3(0f, 0f, -1f),
                (-hx, y0, -hz), (hx, y0, -hz), (hx, top, -hz), (-hx, top, -hz));
            AddSide(P, q, baseColor, alpha, sideSubmesh, uvX, uvY, new Vector3(0f, 0f, 1f),
                (hx, y0, hz), (-hx, y0, hz), (-hx, top, hz), (hx, top, hz));
            AddSide(P, q, baseColor, alpha, sideSubmesh, uvX, uvY, new Vector3(-1f, 0f, 0f),
                (-hx, y0, hz), (-hx, y0, -hz), (-hx, top, -hz), (-hx, top, hz));
            AddSide(P, q, baseColor, alpha, sideSubmesh, uvX, uvY, new Vector3(1f, 0f, 0f),
                (hx, y0, -hz), (hx, y0, hz), (hx, top, hz), (hx, top, -hz));
        }

        private void AddSide(System.Func<float, float, float, Vector3> P, Quaternion q, Color baseColor, float alpha,
            int submesh, float uvX, float uvY, Vector3 normalLocal,
            (float x, float y, float z) a, (float x, float y, float z) b, (float x, float y, float z) c, (float x, float y, float z) d)
        {
            Vector3 n = q * normalLocal;
            Color color = DioramaArt.Shade(baseColor, n, alpha);
            AddQuad(P(a.x, a.y, a.z), P(b.x, b.y, b.z), P(c.x, c.y, c.z), P(d.x, d.y, d.z), n, color,
                new Vector2(0f, 0f), new Vector2(uvX, 0f), new Vector2(uvX, uvY), new Vector2(0f, uvY), submesh);
        }

        /// <summary>A flat blended blob shadow quad on the XZ plane.</summary>
        public void AddShadow(float cx, float cz, float w, float d, float y, float yawDeg, Color color)
        {
            Quaternion q = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 centre = new Vector3(cx, y, cz);
            float hx = w * 0.5f, hz = d * 0.5f;
            Vector3 P(float lx, float lz) { return centre + q * new Vector3(lx, 0f, lz); }
            AddQuad(P(-hx, hz), P(hx, hz), P(hx, -hz), P(-hx, -hz), Vector3.up, color,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f), 0);
        }

        public void Build(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            mesh.subMeshCount = _triangles.Length;
            for (int i = 0; i < _triangles.Length; i++) mesh.SetTriangles(_triangles[i], i);
            mesh.RecalculateBounds();
        }
    }
}
