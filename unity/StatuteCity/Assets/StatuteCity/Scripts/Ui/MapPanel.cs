using System.Globalization;
using StatuteCity.Core;
using StatuteCity.Slm;
using TMPro;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// The spread map (centre column, UI spec §5.5), replacing CityView's own meshes: three zone tiles on land, separated by
    /// roads, with a waterway; each zone has its fixed tint (decision D3), a building glyph from the previous game and its name
    /// at the top of the tile (W2 §9 overlap fix), so it is told apart by colour, shape and text. The number of glyphs follows
    /// the zone indicator; glyphs added this turn are drawn faint (opacity 0.45, "under construction"). Hidden facts of the
    /// game are not drawn (I-32). The legend repeats colour swatch and name.
    /// </summary>
    public sealed class MapPanel
    {
        private const int MaxGlyphs = 12;   // 4 x 3 grid

        public PaperPanel Paper { get; private set; }

        private readonly Zone[] _zones = new Zone[Constants.ZoneCount];
        private long[] _baseIndicators;
        private RectTransform _map;
        private TextMeshProUGUI _note;

        private sealed class Zone
        {
            public RectTransform Tile;
            public UnityEngine.UI.Image Fill;
            public TextMeshProUGUI Name, Figures;
            public UnityEngine.UI.Image[] Glyphs;
            public int Shown;
            public int Turn;
        }

        private readonly Balance _balance;

        public MapPanel(Transform parent, Balance balance)
        {
            _balance = balance;
            Build(parent);
        }

        /// <summary>Tint, glyph and dense glyph per zone role (manual palette, decision D3).</summary>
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

        private static string GlyphOf(string role, bool dense)
        {
            switch (role)
            {
                case "residential": return dense ? "tenement" : "residential";
                case "commercial": return dense ? "granary" : "market";
                default: return "workshop";
            }
        }

        private void Build(Transform parent)
        {
            Paper = UiFactory.Paper("Map", parent, 16f, 12f);
            Paper.Sheet.localRotation = Quaternion.Euler(0f, 0f, DeskConstants.MapTiltDeg);
            RectTransform c = Paper.Content;
            UiFactory.VStack(c, 8f);

            var title = UiFactory.Text("Title", c, UiFonts.SansRegular, UiTheme.PanelTitleSize, UiTheme.InkSoft, TextAlignmentOptions.TopLeft, 0.3f);
            title.text = "地図　市街の見取り図";

            // the map itself: land with a waterway on the right and roads between the zones
            var land = UiFactory.Image("Land", c, UiTheme.Land);
            UiFactory.Layout(land, -1f, 1f, 160f);
            _map = land.rectTransform;
            var water = UiFactory.Image("Water", _map, UiTheme.Water);
            water.rectTransform.anchorMin = new Vector2(0.9f, 0f);
            water.rectTransform.anchorMax = new Vector2(1f, 1f);
            water.rectTransform.offsetMin = water.rectTransform.offsetMax = Vector2.zero;
            var waterLabel = UiFactory.Text("WaterLabel", water.transform, UiFonts.SerifRegular, UiTheme.SmallNoteSize, UiTheme.Paper, TextAlignmentOptions.Center);
            UiFactory.Stretch(waterLabel.rectTransform);
            waterLabel.text = "水\n路";
            var road = UiFactory.Image("RoadMain", _map, UiTheme.Road);
            road.rectTransform.anchorMin = new Vector2(0f, 0f);
            road.rectTransform.anchorMax = new Vector2(0.9f, 0f);
            road.rectTransform.pivot = new Vector2(0.5f, 0f);
            road.rectTransform.sizeDelta = new Vector2(0f, 10f);
            road.rectTransform.anchoredPosition = new Vector2(0f, 14f);

            for (int z = 0; z < Constants.ZoneCount; z++)
            {
                float x0 = 0.9f * z / Constants.ZoneCount, x1 = 0.9f * (z + 1) / Constants.ZoneCount;
                var tile = UiFactory.Rect("Zone" + z, _map);
                tile.anchorMin = new Vector2(x0, 0f);
                tile.anchorMax = new Vector2(x1, 1f);
                tile.offsetMin = new Vector2(z == 0 ? 8f : 5f, 32f);
                tile.offsetMax = new Vector2(-5f, -8f);
                if (z > 0)
                {
                    var side = UiFactory.Image("RoadSide" + z, _map, UiTheme.Road);
                    side.rectTransform.anchorMin = new Vector2(x0, 0f);
                    side.rectTransform.anchorMax = new Vector2(x0, 1f);
                    side.rectTransform.sizeDelta = new Vector2(10f, 0f);
                    side.rectTransform.anchoredPosition = Vector2.zero;
                    side.transform.SetSiblingIndex(1);
                }
                var zone = new Zone { Tile = tile };
                zone.Fill = UiFactory.Image("Fill", tile, UiTheme.TintSecurity);
                UiFactory.Stretch(zone.Fill.rectTransform);
                var edge = UiFactory.Image("Edge", tile, UiTheme.WithAlpha(UiTheme.Ink, 0.35f), PaperArt.Rounded, true);
                edge.fillCenter = false;
                edge.pixelsPerUnitMultiplier = 4f;
                UiFactory.Stretch(edge.rectTransform);

                // name at the top of the tile (W2 §9), figures at the bottom, glyphs in between
                zone.Name = UiFactory.Text("Name", tile, UiFonts.SerifBold, UiTheme.ZoneNameSize, UiTheme.Ink, TextAlignmentOptions.Top, 0.1f);
                zone.Name.rectTransform.anchorMin = new Vector2(0f, 1f);
                zone.Name.rectTransform.anchorMax = new Vector2(1f, 1f);
                zone.Name.rectTransform.pivot = new Vector2(0.5f, 1f);
                zone.Name.rectTransform.sizeDelta = new Vector2(-8f, 24f);
                zone.Name.rectTransform.anchoredPosition = new Vector2(0f, -6f);
                zone.Figures = UiFactory.Text("Figures", tile, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.Ink, TextAlignmentOptions.Bottom);
                zone.Figures.rectTransform.anchorMin = new Vector2(0f, 0f);
                zone.Figures.rectTransform.anchorMax = new Vector2(1f, 0f);
                zone.Figures.rectTransform.pivot = new Vector2(0.5f, 0f);
                zone.Figures.rectTransform.sizeDelta = new Vector2(-8f, 34f);
                zone.Figures.rectTransform.anchoredPosition = new Vector2(0f, 6f);

                var grid = UiFactory.Rect("Glyphs", tile);
                UiFactory.Stretch(grid, 10f, 34f, 10f, 44f);
                var g = grid.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
                g.cellSize = new Vector2(26f, 26f);
                g.spacing = new Vector2(6f, 6f);
                g.childAlignment = TextAnchor.MiddleCenter;
                g.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
                g.constraintCount = 4;
                zone.Glyphs = new UnityEngine.UI.Image[MaxGlyphs];
                for (int i = 0; i < MaxGlyphs; i++)
                {
                    zone.Glyphs[i] = UiFactory.Image("Glyph" + i, grid, UiTheme.Ink, PaperArt.Circle);
                    zone.Glyphs[i].preserveAspect = true;
                    zone.Glyphs[i].gameObject.SetActive(false);
                }
                _zones[z] = zone;
            }

            _note = UiFactory.Text("Note", c, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);
            BuildLegend(c);
        }

        private void BuildLegend(RectTransform c)
        {
            var legend = UiFactory.Rect("Legend", c);
            var flow = UiFactory.HStack(legend, 14f);
            flow.childAlignment = TextAnchor.MiddleLeft;
            UiFactory.Layout(legend, 20f, 0f, 20f);
            Entry(legend, "住宅", UiTheme.TintHousing, "residential");
            Entry(legend, "商業", UiTheme.TintEconomy, "market");
            Entry(legend, "工業", UiTheme.TintInfrastructure, "workshop");
            Entry(legend, "道路", UiTheme.Road, null);
            Entry(legend, "水路", UiTheme.Water, null);
            var faint = Entry(legend, "普請中", UiTheme.Paper, "residential");
            faint.color = UiTheme.WithAlpha(UiTheme.Ink, 0.45f);
        }

        /// <summary>One legend entry: colour swatch (12 units, framed) + glyph (shape) + name (text).</summary>
        private static UnityEngine.UI.Image Entry(RectTransform parent, string name, Color tint, string glyph)
        {
            var e = UiFactory.Rect("Legend" + name, parent);
            UiFactory.HStack(e, 4f);
            var sw = UiFactory.Image("Swatch", e, tint);
            var le = sw.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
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
                var gl = icon.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                gl.preferredWidth = 16f;
                gl.preferredHeight = 16f;
            }
            var t = UiFactory.Text("Name", e, UiFonts.SansRegular, UiTheme.NoteSize, UiTheme.Ink, TextAlignmentOptions.MidlineLeft);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.text = name;
            return icon;
        }

        public void OnState(GameState s, TurnReport report)
        {
            if (_baseIndicators == null || s.Turn == Constants.FirstTurn)
            {
                _baseIndicators = new long[s.Zones.Length];
                for (int z = 0; z < s.Zones.Length; z++) _baseIndicators[z] = s.Zones[z].Indicator;
            }
            for (int z = 0; z < s.Zones.Length && z < _zones.Length; z++)
            {
                ZoneState zs = s.Zones[z];
                Zone v = _zones[z];
                v.Fill.color = TintOf(zs.Role);
                v.Name.text = SlmPrompts.ZoneName(zs.Role) + "地区";
                // presentation only: floats never flow back into the core
                double ratio = _baseIndicators[z] <= 0 ? 1.0 : (double)zs.Indicator / _baseIndicators[z];
                int count = Mathf.Clamp((int)System.Math.Round(6.0 * ratio), 1, MaxGlyphs);
                bool dense = ratio >= 1.25;
                Sprite sprite = PaperArt.Glyph(GlyphOf(zs.Role, dense));
                // glyphs that appeared this turn are "under construction" (opacity 0.45)
                int previous = v.Turn == s.Turn - 1 ? v.Shown : count;
                for (int i = 0; i < MaxGlyphs; i++)
                {
                    var img = v.Glyphs[i];
                    bool on = i < count;
                    img.gameObject.SetActive(on);
                    if (!on) continue;
                    img.sprite = sprite;
                    img.color = UiTheme.WithAlpha(UiTheme.Ink, i >= previous ? 0.45f : 1f);
                }
                v.Shown = count;
                v.Turn = s.Turn;

                string pct = ((ratio - 1.0) * 100.0).ToString("+0.0;\u22120.0;±0.0", CultureInfo.InvariantCulture) + "%";
                v.Figures.text = "指標 " + zs.Indicator.ToString("N0", CultureInfo.InvariantCulture) + "  (" + pct + ")\n解釈 " + Strictness(zs.Strictness);
            }
            _note.text = report == null ? "条文を公布すると、各地区の指標が動く" : "第" + report.Turn + "期の公布後";
        }

        /// <summary>The interpretation strictness of a zone in words (balance ruleStrictness strictAbove / laxBelow).</summary>
        private string Strictness(int strictness)
        {
            if (strictness > _balance.StrictAbove) return "厳格";
            if (strictness < _balance.LaxBelow) return "緩やか";
            return "標準";
        }
    }
}
