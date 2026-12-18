using System;
using System.Collections.Generic;
using System.Globalization;
using StatuteCity.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// The map as a three-dimensional terrain model on the desk (D13, UI spec §16), replacing the 2D MapPanel. The model
    /// stands on the desk plane (y = 0) in the centre column, built from Wood066 for its plinth, three zone plates in the
    /// D3 manual palette on a land slab (UI spec §3: land #7A8B5A, water #5A7A8B, road #9C8460), thin road and waterway
    /// plates, and flat-shaded building boxes whose side textures are the five building glyphs. Building counts follow
    /// the zone indicator ratio (1..12; 1.25x or more uses the dense kind), buildings added this turn are translucent
    /// (0.45, under construction), and hidden facts are never drawn (I-32). Zone names are world-space TMP labels on the
    /// model; the paper sheet below it keeps the title, the per-zone indicator and interpretation, and the legend.
    /// Flat shading is baked into vertex colours (no real-time lights or shadows); static plates, roads and all buildings
    /// are merged into a handful of meshes (well under a hundred objects). Presentation only.
    /// </summary>
    public sealed class MapDiorama
    {
        private const int MaxBuildings = 12;
        private const int Submeshes = 6;   // 0 solid, 1..5 the five glyph side materials
        private const float PaperPadX = 14f;
        private const float PaperPadY = 8f;
        /// <summary>The reference model's initial yaw (imperial-decree ReliefModel DEFAULT_CAMERA yaw -18 degrees), applied to the model on the desk.</summary>
        private const float ModelYawDeg = -18f;
        private static readonly Color Plaster = new Color(0.93f, 0.89f, 0.81f, 1f);

        public PaperPanel Paper { get; private set; }

        private readonly DeskStage _stage;
        private readonly Balance _balance;
        private readonly Transform _modelRoot;
        private DioramaPlan _plan;
        private uint _lastSeed;
        private bool _builtSeed;
        private string _terrainRoleSig;

        private Mesh _plinthMesh, _terrainMesh, _opaqueMesh, _transMesh, _shadowMesh;
        private MeshRenderer _plinthRenderer, _terrainRenderer, _opaqueRenderer, _transRenderer, _shadowRenderer;
        private Material _matTerrain, _matPlinth, _matShadow;
        private Material[] _opaqueMats, _transMats;
        private readonly TextMeshPro[] _zoneLabels = new TextMeshPro[3];
        private readonly TextMeshProUGUI[] _zoneNameText = new TextMeshProUGUI[3];
        private readonly TextMeshProUGUI[] _zoneFigureText = new TextMeshProUGUI[3];
        private TextMeshProUGUI _title, _note;
        private readonly List<TextMeshProUGUI> _legendTexts = new List<TextMeshProUGUI>();
        private readonly List<string> _legendKeys = new List<string>();

        private long[] _baseIndicators;
        private readonly string[] _zoneRoles = { "industrial", "commercial", "residential" };
        private readonly long[] _zoneIndicator = new long[3];
        private readonly string[] _zonePct = new string[3];
        private readonly int[] _zoneStrictness = new int[3];
        private readonly int[] _shown = new int[3];
        private readonly int[] _seenTurn = { -1, -1, -1 };
        private bool _hasFigures;
        private bool _hasReportTurn;
        private int _reportTurn;

        public MapDiorama(Transform parent, DeskStage stage, CoreData data)
        {
            _stage = stage;
            _balance = data.Balance;
            var modelGo = new GameObject("MapDioramaModel");
            modelGo.layer = DeskStage.DeskLayer;
            modelGo.transform.SetParent(stage.ModelRoot, false);
            modelGo.transform.localPosition = Vector3.zero;
            modelGo.transform.localRotation = Quaternion.identity;
            modelGo.transform.localScale = Vector3.one;
            _modelRoot = modelGo.transform;

            BuildMaterials();
            BuildMeshes();
            BuildPlinth();
            CreateLabels();
            BuildPaper(parent);
            _modelRoot.gameObject.SetActive(false);
        }

        public static Color TintOf(string role)
        {
            switch (role)
            {
                case "residential": return UiTheme.TintHousing;
                case "commercial": return UiTheme.TintEconomy;
                case "industrial": return UiTheme.TintInfrastructure;
                default: return UiTheme.TintSecurity;
            }
        }

        private static int GlyphIndexOf(string role, bool dense)
        {
            switch (role)
            {
                case "residential": return dense ? 1 : 0;   // tenement / residential
                case "commercial": return dense ? 3 : 2;    // granary / market
                default: return 4;                          // workshop
            }
        }

        private void BuildMaterials()
        {
            _matTerrain = DioramaArt.MakeMaterial(null, 0f, 2000);
            _matPlinth = DioramaArt.MakeMaterial(PaperArt.Wood, 0f, 2000);
            _matShadow = DioramaArt.MakeMaterial(DioramaArt.BlobTexture, 0f, 2990);
            _opaqueMats = new Material[Submeshes];
            _transMats = new Material[Submeshes];
            _opaqueMats[0] = DioramaArt.MakeMaterial(null, 0f, 2000);
            _transMats[0] = DioramaArt.MakeMaterial(null, 0f, 3000);
            for (int i = 0; i < DioramaGlyphs.ActiveNames.Length && i + 1 < Submeshes; i++)
            {
                Texture2D glyph = DioramaArt.GlyphTexture(DioramaGlyphs.ActiveNames[i]);
                _opaqueMats[i + 1] = DioramaArt.MakeMaterial(glyph, 1f, 2000);
                _transMats[i + 1] = DioramaArt.MakeMaterial(glyph, 1f, 3000);
            }
        }

        private void BuildMeshes()
        {
            _plinthMesh = NewMesh("DioramaPlinth");
            _terrainMesh = NewMesh("DioramaTerrain");
            _opaqueMesh = NewMesh("DioramaBuildings");
            _transMesh = NewMesh("DioramaConstruction");
            _shadowMesh = NewMesh("DioramaShadows");
        }

        private static Mesh NewMesh(string name)
        {
            return new Mesh { name = name, hideFlags = HideFlags.DontSave };
        }

        private MeshRenderer MakeRenderer(string name, Mesh mesh, Material[] materials)
        {
            var go = new GameObject(name);
            go.layer = DeskStage.DeskLayer;
            go.transform.SetParent(_modelRoot, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = materials;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return mr;
        }

        private void BuildPlinth()
        {
            var b = new DioramaMeshBuilder(1);
            Color woodTint = new Color(0.62f, 0.50f, 0.37f, 1f);
            b.AddBox(0f, 0f, DioramaLayout.PlinthW, DioramaLayout.PlinthD, 0f, DioramaLayout.PlinthH, 0f, woodTint, 1f, 0, 0, 2.4f, 2.6f);
            b.Build(_plinthMesh);
            _plinthRenderer = MakeRenderer("Plinth", _plinthMesh, new[] { _matPlinth });
            _terrainRenderer = MakeRenderer("Terrain", _terrainMesh, new[] { _matTerrain });
            _opaqueRenderer = MakeRenderer("Buildings", _opaqueMesh, _opaqueMats);
            _shadowRenderer = MakeRenderer("Shadows", _shadowMesh, new[] { _matShadow });
            _transRenderer = MakeRenderer("Construction", _transMesh, _transMats);
        }

        private void CreateLabels()
        {
            for (int z = 0; z < 3; z++)
            {
                var go = new GameObject("ZoneLabel" + z, typeof(RectTransform));
                go.layer = DeskStage.DeskLayer;
                go.transform.SetParent(_modelRoot, false);
                var tmp = go.AddComponent<TextMeshPro>();
                tmp.font = UiFonts.SerifBold;
                tmp.fontSize = 150f;   // TextMeshPro 3D scales non-orthographic text by 0.1: 150 -> 15 canvas units
                tmp.color = UiTheme.Ink;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Overflow;
                tmp.rectTransform.sizeDelta = new Vector2(DioramaLayout.ZoneW + 26f, 26f);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                go.transform.localPosition = new Vector3(DioramaLayout.ZoneCenterX[z], DioramaLayout.ZoneTop + 1.6f, DioramaLayout.LabelZ);
                _zoneLabels[z] = tmp;
            }
        }

        private void BuildPaper(Transform parent)
        {
            Paper = UiFactory.Paper("MapInfo", parent, PaperPadX, PaperPadY);
            RectTransform c = Paper.Content;
            UiFactory.VStack(c, 4f);
            _title = UiFactory.Text("Title", c, UiFonts.SansRegular, UiTheme.PanelTitleSize, UiTheme.InkSoft, TextAlignmentOptions.TopLeft, 0.3f);
            _title.text = UiStrings.T("map.title");

            var figures = UiFactory.Rect("Figures", c);
            var fh = UiFactory.HStack(figures, 10f, TextAnchor.UpperLeft);
            fh.childForceExpandWidth = true;
            for (int z = 0; z < 3; z++)
            {
                var col = UiFactory.Rect("Zone" + z, figures);
                UiFactory.VStack(col, 0f);
                var le = col.gameObject.AddComponent<LayoutElement>();
                le.flexibleWidth = 1f;
                le.minWidth = 60f;
                _zoneNameText[z] = UiFactory.Text("Name", col, UiFonts.SerifBold, 14f, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0.08f);
                _zoneNameText[z].textWrappingMode = TextWrappingModes.NoWrap;
                _zoneNameText[z].overflowMode = TextOverflowModes.Ellipsis;
                UiFactory.ShrinkToFit(_zoneNameText[z], 0.8f);
                _zoneFigureText[z] = UiFactory.Text("Figures", col, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.35f);
            }

            _note = UiFactory.Text("Note", c, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);

            var legend = UiFactory.Rect("Legend", c);
            UiFactory.VStack(legend, 2f);
            var row1 = UiFactory.Rect("LegendRow1", legend);
            UiFactory.HStack(row1, 12f);
            var row2 = UiFactory.Rect("LegendRow2", legend);
            UiFactory.HStack(row2, 12f);
            LegendEntry(row1, "map.legend.residential", UiTheme.TintHousing, "residential");
            LegendEntry(row1, "map.legend.commercial", UiTheme.TintEconomy, "market");
            LegendEntry(row1, "map.legend.industrial", UiTheme.TintInfrastructure, "workshop");
            LegendEntry(row2, "map.legend.road", UiTheme.Road, null);
            LegendEntry(row2, "map.legend.water", UiTheme.Water, null);
            var faint = LegendEntry(row2, "map.legend.construction", UiTheme.Paper, "residential");
            faint.color = UiTheme.WithAlpha(UiTheme.Ink, 0.45f);
        }

        private UnityEngine.UI.Image LegendEntry(RectTransform parent, string key, Color tint, string glyph)
        {
            var e = UiFactory.Rect("Legend" + key, parent);
            UiFactory.HStack(e, 4f);
            var sw = UiFactory.Image("Swatch", e, tint);
            var le = sw.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 12f;
            le.preferredHeight = 12f;
            var frame = UiFactory.Image("Frame", sw.transform, UiTheme.InkSoft, PaperArt.Rounded, true);
            frame.fillCenter = false;
            frame.pixelsPerUnitMultiplier = 4f;
            UiFactory.Stretch(frame.rectTransform);
            UnityEngine.UI.Image icon = sw;
            if (glyph != null)
            {
                icon = UiFactory.Image("Glyph", e, UiTheme.Ink, PaperArt.Glyph(glyph));
                icon.preserveAspect = true;
                var gl = icon.gameObject.AddComponent<LayoutElement>();
                gl.preferredWidth = 16f;
                gl.preferredHeight = 16f;
            }
            var t = UiFactory.Text("Name", e, UiFonts.SansRegular, UiTheme.NoteSize, UiTheme.Ink, TextAlignmentOptions.MidlineLeft);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.text = UiStrings.T(key);
            _legendTexts.Add(t);
            _legendKeys.Add(key);
            return icon;
        }

        /// <summary>Height the paper sheet needs at this width for the title, zone figures, note and legend.</summary>
        public float MeasureHeight(float width)
        {
            float cw = Mathf.Max(120f, width - PaperPadX * 2f);
            float colW = Mathf.Max(40f, (cw - 20f) / 3f);
            float h = PreferredHeight(_title, cw) + 4f;
            float columns = 0f;
            for (int z = 0; z < 3; z++)
            {
                float nameH = PreferredHeight(_zoneNameText[z], colW);
                float figH = PreferredHeight(_zoneFigureText[z], colW);
                columns = Mathf.Max(columns, nameH + figH);
            }
            h += columns + 4f;
            h += PreferredHeight(_note, cw) + 4f;
            float legacyRow = Mathf.Max(18f, UiTheme.NoteSize * UiSettings.TextScale * 1.4f);
            h += legacyRow * 2f + 2f;
            return Mathf.Ceil(h) + PaperPadY * 2f;
        }

        private static float PreferredHeight(TMP_Text text, float width)
        {
            if (text == null) return 0f;
            string s = text.text;
            if (string.IsNullOrEmpty(s)) return text.fontSize * 1.15f;
            Vector2 size = text.GetPreferredValues(s, width, 0f);
            if (size.y > 0f) return size.y;
            int lines = 1 + s.Split('\n').Length - 1;
            return lines * text.fontSize * 1.3f;
        }

        /// <summary>
        /// Places the paper sheet at the bottom of the column and the 3D model in the space above it. Coordinates are in
        /// the desk's body space (x, y from its top-left, y downwards); <paramref name="bodyTop"/> and the canvas size
        /// convert the model centre to the desk plane.
        /// </summary>
        public void ShowColumn(float x, float y, float w, float h, float bodyTop, float paperW, float paperH)
        {
            float measured = MeasureHeight(w);
            float infoH = measured > 50f ? measured : 140f;
            infoH = Mathf.Clamp(infoH, 80f, Mathf.Max(80f, h - 60f));   // never squeeze the sheet's own text out
            UiFactory.Place(Paper.Root, x, y + h - infoH, w, infoH);
            Paper.Root.gameObject.SetActive(true);

            float modelH = Mathf.Max(40f, h - infoH - 4f);
            float cx = x + w * 0.5f - paperW * 0.5f;
            float cy = paperH * 0.5f - bodyTop - (y + modelH * 0.5f);
            float yawRad = ModelYawDeg * Mathf.Deg2Rad;
            float boundW = DioramaLayout.PlinthW * Mathf.Cos(yawRad) + DioramaLayout.PlinthD * Mathf.Sin(Mathf.Abs(yawRad));
            float boundD = DioramaLayout.PlinthW * Mathf.Sin(Mathf.Abs(yawRad)) + DioramaLayout.PlinthD * Mathf.Cos(yawRad);
            float fit = Mathf.Min((w - 14f) / boundW, (modelH - 8f) / boundD);
            fit = Mathf.Clamp(fit, 0.10f, 1.40f);
            _modelRoot.localPosition = new Vector3(cx, 0f, cy);
            _modelRoot.localRotation = Quaternion.Euler(0f, ModelYawDeg, 0f);
            _modelRoot.localScale = new Vector3(fit, fit, fit);
            _modelRoot.gameObject.SetActive(true);
        }

        /// <summary>Hides the sheet and the model (the map is on another tab in the one-column layout).</summary>
        public void Hide()
        {
            if (Paper != null && Paper.Root != null) Paper.Root.gameObject.SetActive(false);
            if (_modelRoot != null) _modelRoot.gameObject.SetActive(false);
        }

        public void ApplyLocale()
        {
            if (_title == null) return;
            _title.text = UiStrings.T("map.title");
            for (int i = 0; i < _legendTexts.Count; i++) _legendTexts[i].text = UiStrings.T(_legendKeys[i]);
            UpdateFigures();
        }

        public void OnState(GameState s, TurnReport report)
        {
            if (s == null) return;
            if (_baseIndicators == null || s.Turn == Constants.FirstTurn)
            {
                _baseIndicators = new long[s.Zones.Length];
                for (int z = 0; z < s.Zones.Length; z++) _baseIndicators[z] = s.Zones[z].Indicator;
            }
            for (int z = 0; z < s.Zones.Length && z < 3; z++) _zoneRoles[z] = s.Zones[z].Role;

            uint seed = unchecked((uint)s.Seed);
            string roleSig = _zoneRoles[0] + "|" + _zoneRoles[1] + "|" + _zoneRoles[2];
            if (!_builtSeed || seed != _lastSeed || roleSig != _terrainRoleSig)
            {
                _builtSeed = true;
                _lastSeed = seed;
                _terrainRoleSig = roleSig;
                _plan = DioramaLayout.Build(seed);
                BuildTerrain(s, _plan);
            }

            var opaque = new DioramaMeshBuilder(Submeshes);
            var trans = new DioramaMeshBuilder(Submeshes);
            var shadows = new DioramaMeshBuilder(1);
            shadows.AddShadow(8f, -6f, DioramaLayout.PlinthW + 26f, DioramaLayout.PlinthD + 26f, 0.08f, 0f, new Color(0f, 0f, 0f, 0.45f));

            for (int z = 0; z < s.Zones.Length && z < 3; z++)
            {
                ZoneState zs = s.Zones[z];
                string role = zs.Role;
                // presentation only: floats never flow back into the core
                double ratio = _baseIndicators[z] <= 0 ? 1.0 : (double)zs.Indicator / _baseIndicators[z];
                int count = Mathf.Clamp((int)Math.Round(6.0 * ratio), 1, MaxBuildings);
                bool dense = ratio >= 1.25;
                int previous = _seenTurn[z] == s.Turn - 1 ? _shown[z] : count;
                Color tint = Color.Lerp(Plaster, TintOf(role), 0.5f);
                int glyph = GlyphIndexOf(role, dense);
                for (int i = 0; i < count; i++)
                {
                    bool construction = i >= previous;
                    DioramaMeshBuilder b = construction ? trans : opaque;
                    float alpha = construction ? 0.45f : 1f;
                    DioramaParcel p = _plan.Parcels[z][i];
                    AddBuildingShape(b, p, role, dense, alpha, tint, glyph);
                    AddBuildingShadow(shadows, p, role, dense, construction);
                }
                _shown[z] = count;
                _seenTurn[z] = s.Turn;

                _zoneIndicator[z] = zs.Indicator;
                _zonePct[z] = ((ratio - 1.0) * 100.0).ToString("+0.0;\u22120.0;±0.0", CultureInfo.InvariantCulture) + "%";
                _zoneStrictness[z] = zs.Strictness;
            }
            _hasFigures = true;
            _hasReportTurn = report != null;
            _reportTurn = report != null ? report.Turn : 0;

            opaque.Build(_opaqueMesh);
            trans.Build(_transMesh);
            shadows.Build(_shadowMesh);
            _opaqueRenderer.enabled = opaque.HasTriangles;
            _transRenderer.enabled = trans.HasTriangles;
            _shadowRenderer.enabled = shadows.HasTriangles;

            UpdateFigures();
        }

        private void BuildTerrain(GameState s, DioramaPlan plan)
        {
            var b = new DioramaMeshBuilder(1);
            // land slab on the plinth
            b.AddBox(0f, 0f, DioramaLayout.LandW, DioramaLayout.LandD, DioramaLayout.LandY, DioramaLayout.LandT, 0f, UiTheme.Land, 1f, 0, 0);
            // the three zone plates in the D3 manual palette
            for (int z = 0; z < 3 && z < s.Zones.Length; z++)
            {
                b.AddBox(DioramaLayout.ZoneCenterX[z], DioramaLayout.ZoneZ, DioramaLayout.ZoneW, DioramaLayout.ZoneDepth,
                    DioramaLayout.ZoneY, DioramaLayout.ZoneT, 0f, TintOf(s.Zones[z].Role), 1f, 0, 0);
            }
            // roads (merged into the same static mesh)
            foreach (DioramaRoad road in plan.Roads)
            {
                b.AddBox(road.X, road.Z, road.W, road.D, DioramaLayout.ZoneY, DioramaLayout.RoadT, road.AngleDeg, UiTheme.Road, 1f, 0, 0);
            }
            // waterway: the strip on the right and the meandering river along the back edge
            b.AddBox(DioramaLayout.WaterX0 + DioramaLayout.WaterW * 0.5f, 0f, DioramaLayout.WaterW, DioramaLayout.LandD - 8f,
                DioramaLayout.ZoneY, DioramaLayout.WaterT, 0f, UiTheme.Water, 1f, 0, 0);
            float y = DioramaLayout.ZoneY + DioramaLayout.WaterT + 0.05f;
            Color waterTop = DioramaArt.Shade(UiTheme.Water, Vector3.up, 1f);
            for (int i = 0; i + 1 < plan.River.Count; i++)
            {
                DioramaRiverPoint p0 = plan.River[i], p1 = plan.River[i + 1];
                float dx = p1.X - p0.X, dz = p1.Z - p0.Z;
                float len = Mathf.Sqrt(dx * dx + dz * dz);
                if (len < 1e-4f) continue;
                float nx = -dz / len, nz = dx / len;
                float w0 = p0.Width * 0.5f, w1 = p1.Width * 0.5f;
                Vector3 a = new Vector3(p0.X + nx * w0, y, p0.Z + nz * w0);
                Vector3 bq = new Vector3(p0.X - nx * w0, y, p0.Z - nz * w0);
                Vector3 c = new Vector3(p1.X - nx * w1, y, p1.Z - nz * w1);
                Vector3 d = new Vector3(p1.X + nx * w1, y, p1.Z + nz * w1);
                b.AddQuad(a, bq, c, d, Vector3.up, waterTop, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), 0);
            }
            b.Build(_terrainMesh);
            _terrainRenderer.enabled = b.HasTriangles;
        }

        private static void AddBuildingShape(DioramaMeshBuilder b, DioramaParcel p, string role, bool dense, float alpha, Color tint, int glyph)
        {
            float s = p.Scale;
            float y = DioramaLayout.ZoneTop;
            switch (role)
            {
                case "residential":
                    if (!dense)
                    {
                        PutBox(b, p, 0f, 0f, 19f * s, 21f * s, y, 50f * s, alpha, tint, glyph);
                        PutBox(b, p, 0f, 0f, 11f * s, 12f * s, y + 50f * s, 14f * s, alpha, tint, -1);
                    }
                    else
                    {
                        PutBox(b, p, 0f, 6f * s, 24f * s, 9f * s, y, 40f * s, alpha, tint, glyph);
                        PutBox(b, p, 0f, -6f * s, 24f * s, 9f * s, y, 40f * s, alpha, tint, glyph);
                    }
                    break;
                case "commercial":
                    if (!dense)
                    {
                        PutBox(b, p, 0f, 3f * s, 22f * s, 14f * s, y, 22f * s, alpha, tint, glyph);
                        PutBox(b, p, -8f * s, -9f * s, 6f * s, 6f * s, y, 28f * s, alpha, tint, -1);
                        PutBox(b, p, 8f * s, -9f * s, 6f * s, 6f * s, y, 28f * s, alpha, tint, -1);
                    }
                    else
                    {
                        PutBox(b, p, 0f, 0f, 24f * s, 20f * s, y, 52f * s, alpha, tint, glyph);
                        PutBox(b, p, 0f, 0f, 16f * s, 12f * s, y + 52f * s, 10f * s, alpha, tint, -1);
                    }
                    break;
                default:   // industrial
                    if (!dense)
                    {
                        PutBox(b, p, 0f, 0f, 24f * s, 20f * s, y, 34f * s, alpha, tint, glyph);
                        PutBox(b, p, -8f * s, 6f * s, 6f * s, 6f * s, y + 34f * s, 64f * s, alpha, tint, -1);
                    }
                    else
                    {
                        PutBox(b, p, 0f, 0f, 25f * s, 22f * s, y, 42f * s, alpha, tint, glyph);
                        PutBox(b, p, -8f * s, 7f * s, 7f * s, 7f * s, y + 42f * s, 74f * s, alpha, tint, -1);
                        PutBox(b, p, 7f * s, -5f * s, 8f * s, 10f * s, y, 26f * s, alpha, tint, -1);
                    }
                    break;
            }
        }

        /// <summary>Adds a box of a building in the parcel's local frame (rotated by the parcel's hash angle).</summary>
        private static void PutBox(DioramaMeshBuilder b, DioramaParcel p, float lx, float lz, float w, float d, float y0, float h,
            float alpha, Color tint, int glyph)
        {
            Quaternion q = Quaternion.Euler(0f, p.AngleDeg, 0f);
            Vector3 off = q * new Vector3(lx, 0f, lz);
            int side = glyph >= 0 ? 1 + glyph : 0;
            b.AddBox(p.X + off.x, p.Z + off.z, w, d, y0, h, p.AngleDeg, tint, alpha, 0, side);
        }

        private static void AddBuildingShadow(DioramaMeshBuilder b, DioramaParcel p, string role, bool dense, bool construction)
        {
            float w, d;
            switch (role)
            {
                case "residential":
                    w = dense ? 28f : 23f; d = dense ? 25f : 25f; break;
                case "commercial":
                    w = dense ? 28f : 25f; d = dense ? 24f : 25f; break;
                default:
                    w = dense ? 28f : 27f; d = dense ? 25f : 24f; break;
            }
            float s = p.Scale;
            Quaternion q = Quaternion.Euler(0f, p.AngleDeg, 0f);
            Vector3 off = q * new Vector3(3.2f, 0f, -2.4f);
            float alpha = construction ? 0.16f : 0.30f;
            b.AddShadow(p.X + off.x, p.Z + off.z, w * s, d * s, DioramaLayout.ZoneTop + 0.12f, p.AngleDeg, new Color(0f, 0f, 0f, alpha));
        }

        private void UpdateFigures()
        {
            for (int z = 0; z < 3; z++)
            {
                string role = _zoneRoles[z];
                if (_zoneLabels[z] != null) _zoneLabels[z].text = UiStrings.ZoneName(role);
                if (_zoneNameText[z] != null) _zoneNameText[z].text = UiStrings.ZoneName(role);
                if (_zoneFigureText[z] != null)
                {
                    _zoneFigureText[z].text = _hasFigures
                        ? UiStrings.T("map.figures", _zoneIndicator[z].ToString("N0", CultureInfo.InvariantCulture), _zonePct[z], Strictness(_zoneStrictness[z]))
                        : "";
                }
            }
            if (_note != null)
            {
                _note.text = _hasReportTurn ? UiStrings.T("map.note.turn", _reportTurn) : UiStrings.T("map.note.empty");
            }
        }

        private string Strictness(int strictness)
        {
            if (strictness > _balance.StrictAbove) return UiStrings.T("strict.strict");
            if (strictness < _balance.LaxBelow) return UiStrings.T("strict.lax");
            return UiStrings.T("strict.standard");
        }
    }
}
