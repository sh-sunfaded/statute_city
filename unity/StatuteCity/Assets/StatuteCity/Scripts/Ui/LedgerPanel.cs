using System.Collections.Generic;
using System.Globalization;
using StatuteCity.Core;
using TMPro;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// The ledger of the sixteen axes (D1 three tiers, D12): only shown in developer mode, as a paper band right under the
    /// header (UI spec §2/§5.6/§15). Immediate = fiscal, public safety and the loophole threshold; to check = economy and
    /// society; detail = the other seven, folded by default. Every row has its name (sans 12, ink-soft), value (serif bold
    /// 18), change (sans 11) and a weight bar on the paper (an ink-faint groove filled vermilion for positive and ink for
    /// negative, with ticks at the end threshold). While detail is folded its seven bars stay visible as small columns.
    /// </summary>
    public sealed class LedgerPanel
    {
        /// <summary>D1: immediate axes (fiscal 0, public safety 5).</summary>
        public static readonly int[] Immediate = { 0, 5 };
        /// <summary>D1: to check, economy (finance 1, commerce 9, foreign trade 11, employment 12).</summary>
        public static readonly int[] Economy = { 1, 9, 11, 12 };
        /// <summary>D1: to check, society (welfare 6, population/housing 8, social security 13).</summary>
        public static readonly int[] Society = { 6, 8, 13 };
        /// <summary>D1: detail, folded by default (land use 2, building 3, transport 4, environment 7, culture 10, energy 14, science 15).</summary>
        public static readonly int[] Detail = { 2, 3, 4, 7, 10, 14, 15 };

        private const float PadX = 14f;
        private const float PadY = 8f;
        private const float TitleH = 16f;
        private const float GroupGap = 10f;
        private const float SectionH = 15f;
        private const float RowH = 20f;
        private const float LawRowH = 38f;
        private const float DetailToggleH = 24f;
        private const float MiniH = 42f;

        /// <summary>Height of the paper when the detail tier is folded / open (the desk lays out the body below it).</summary>
        public const float FoldedHeight = 132f;
        public const float OpenHeight = 206f;

        private readonly Balance _balance;
        private readonly Row[] _rows = new Row[Constants.AxisCount];
        private readonly TextMeshProUGUI[] _axisLabels = new TextMeshProUGUI[Constants.AxisCount];
        private readonly Mini[] _minis = new Mini[Constants.AxisCount];
        private readonly UnityEngine.UI.Image[] _pips;
        private readonly RectTransform[] _groups = new RectTransform[4];
        private RectTransform _content, _detailRows, _detailMinis, _lawRow, _lawLine, _pipsRow;
        private TextMeshProUGUI _title, _lawLabel, _lawValue, _lawNote, _detailToggle;
        private readonly TextMeshProUGUI[] _sections = new TextMeshProUGUI[3];
        private UnityEngine.UI.Button _detailButton;
        private bool _detailOpen;
        private int[] _lastW;
        private int[] _deltaBase;
        private int _lastTurn = -1;
        private int _lastValid, _lastLoopholes;

        public PaperPanel Paper { get; private set; }
        public float BandHeight { get { return (_detailOpen ? OpenHeight : FoldedHeight) * LayoutScale; } }

        private static float LayoutScale
        {
            get { return 1f + (UiSettings.TextScale - 1f) * 0.55f; }
        }

        private sealed class Row
        {
            public RectTransform Root;
            public TextMeshProUGUI Label, Value, Delta;
            public RectTransform Bar, Fill;
        }

        private sealed class Mini
        {
            public RectTransform Root;
            public RectTransform Fill;
            public UnityEngine.UI.Image FillImage;
            public TextMeshProUGUI Label;
        }

        public LedgerPanel(Transform parent, Balance balance)
        {
            _balance = balance;
            _pips = new UnityEngine.UI.Image[Mathf.Max(1, balance.LawLimit)];
            Build(parent);
        }

        private void Build(Transform parent)
        {
            Paper = UiFactory.Paper("Ledger", parent, PadX, PadY);
            _content = Paper.Content;

            _title = UiFactory.Text("Title", _content, UiFonts.SansRegular, UiTheme.PanelTitleSize, UiTheme.InkSoft, TextAlignmentOptions.TopLeft, 0.3f);
            _title.text = UiStrings.T("ledger.title");
            _title.textWrappingMode = TextWrappingModes.NoWrap;

            for (int g = 0; g < _groups.Length; g++)
            {
                _groups[g] = UiFactory.Rect("Group" + g, _content);
            }
            _sections[0] = Section(_groups[0], "ledger.section.immediate");
            _sections[1] = Section(_groups[1], "ledger.section.economy");
            _sections[2] = Section(_groups[2], "ledger.section.society");

            AxisRow(_groups[0], 0);
            AxisRow(_groups[0], 5);
            LawRow(_groups[0]);
            foreach (int a in Economy) AxisRow(_groups[1], a);
            foreach (int a in Society) AxisRow(_groups[2], a);

            // detail: a toggle header, the folded bars, and the rows shown when open
            _detailButton = UiFactory.Button("DetailToggle", _groups[3], "", UiFonts.SansRegular, UiTheme.SectionLabelSize, UiTheme.InkSoft,
                new Color(0f, 0f, 0f, 0f), ToggleDetail, out _detailToggle);
            _detailToggle.alignment = TextAlignmentOptions.MidlineLeft;
            _detailToggle.characterSpacing = UiTheme.Em(0.2f);
            _detailToggle.textWrappingMode = TextWrappingModes.NoWrap;
            _detailMinis = UiFactory.Rect("Folded", _groups[3]);
            foreach (int a in Detail) MiniBar(_detailMinis, a);
            _detailRows = UiFactory.Rect("DetailRows", _groups[3]);
            foreach (int a in Detail) AxisRow(_detailRows, a);
            SetDetail(false);
        }

        private TextMeshProUGUI Section(RectTransform parent, string key)
        {
            var t = UiFactory.Text("Section", parent, UiFonts.SansRegular, UiTheme.SectionLabelSize, UiTheme.InkSoft, TextAlignmentOptions.BottomLeft, 0.2f);
            t.text = UiStrings.T(key);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        private void AxisRow(RectTransform parent, int axis)
        {
            var row = UiFactory.Rect("Axis" + axis, parent);
            var r = new Row { Root = row };
            r.Label = UiFactory.Text("Label", row, UiFonts.SansRegular, UiTheme.LedgerLabelSize, UiTheme.InkSoft, TextAlignmentOptions.MidlineLeft);
            r.Label.textWrappingMode = TextWrappingModes.NoWrap;
            r.Label.overflowMode = TextOverflowModes.Ellipsis;
            UiFactory.ShrinkToFit(r.Label, 0.75f);
            r.Label.text = UiStrings.AxisName(axis);
            _axisLabels[axis] = r.Label;
            r.Value = UiFactory.Text("Value", row, UiFonts.SerifBold, UiTheme.LedgerValueSize, UiTheme.Ink, TextAlignmentOptions.MidlineRight);
            r.Value.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.ShrinkToFit(r.Value, 0.8f);
            r.Delta = UiFactory.Text("Delta", row, UiFonts.SansRegular, UiTheme.LedgerDeltaSize, UiTheme.InkSoft, TextAlignmentOptions.MidlineLeft);
            r.Delta.textWrappingMode = TextWrappingModes.NoWrap;
            r.Delta.overflowMode = TextOverflowModes.Overflow;

            var bar = UiFactory.Rect("Bar", row);
            r.Bar = bar;
            var groove = UiFactory.Image("Groove", bar, UiTheme.InkFaint, PaperArt.Rounded, true);
            UiFactory.Stretch(groove.rectTransform);
            Tick(bar, 0.5f, UiTheme.InkSoft, 1f);
            float t = _balance.EndThreshold / (float)Constants.WeightMax;
            Tick(bar, 0.5f - t * 0.5f, UiTheme.WithAlpha(UiTheme.Warning, 0.7f), 1f);
            Tick(bar, 0.5f + t * 0.5f, UiTheme.WithAlpha(UiTheme.Warning, 0.7f), 1f);
            var fill = UiFactory.Image("Fill", bar, UiTheme.Vermilion);
            r.Fill = fill.rectTransform;
            _rows[axis] = r;
        }

        private static void Tick(RectTransform bar, float x, Color color, float width)
        {
            var tick = UiFactory.Image("Tick", bar, color);
            tick.rectTransform.anchorMin = new Vector2(x, 0f);
            tick.rectTransform.anchorMax = new Vector2(x, 1f);
            tick.rectTransform.sizeDelta = new Vector2(width, 4f);
            tick.rectTransform.anchoredPosition = Vector2.zero;
        }

        /// <summary>The loophole threshold row: valid statutes against LAW_LIMIT as pips (11 units, filled vermilion).</summary>
        private void LawRow(RectTransform parent)
        {
            _lawRow = UiFactory.Rect("LawLimit", parent);
            _lawLine = UiFactory.Rect("Line", _lawRow);
            _lawLabel = UiFactory.Text("Label", _lawLine, UiFonts.SansRegular, UiTheme.LedgerLabelSize, UiTheme.InkSoft, TextAlignmentOptions.MidlineLeft);
            _lawLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _lawLabel.overflowMode = TextOverflowModes.Ellipsis;
            UiFactory.ShrinkToFit(_lawLabel, 0.75f);
            _lawLabel.text = UiStrings.T("ledger.law");
            _lawValue = UiFactory.Text("Value", _lawLine, UiFonts.SerifBold, UiTheme.LedgerValueSize, UiTheme.Ink, TextAlignmentOptions.MidlineRight);
            _lawValue.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.ShrinkToFit(_lawValue, 0.8f);
            _lawNote = UiFactory.Text("Note", _lawLine, UiFonts.SansRegular, UiTheme.LedgerDeltaSize, UiTheme.InkSoft, TextAlignmentOptions.MidlineLeft);
            _lawNote.textWrappingMode = TextWrappingModes.NoWrap;
            _lawNote.overflowMode = TextOverflowModes.Overflow;
            UiFactory.ShrinkToFit(_lawNote, 0.65f);

            _pipsRow = UiFactory.Rect("Pips", _lawRow);
            var h = UiFactory.HStack(_pipsRow, 3f);
            h.childControlWidth = false;
            h.childControlHeight = false;
            for (int i = 0; i < _pips.Length; i++)
            {
                var pip = UiFactory.Image("Pip" + i, _pipsRow, UiTheme.WithAlpha(UiTheme.Ink, 0.45f), PaperArt.Ring);
                pip.rectTransform.sizeDelta = new Vector2(11f, 11f);
                _pips[i] = pip;
            }
        }

        private void MiniBar(RectTransform parent, int axis)
        {
            var col = UiFactory.Rect("Mini" + axis, parent);
            var groove = UiFactory.Image("Groove", col, UiTheme.InkFaint, PaperArt.Rounded, true);
            var fill = UiFactory.Image("Fill", groove.transform, UiTheme.Vermilion);
            var label = UiFactory.Text("No", col, UiFonts.SansRegular, UiTheme.SectionLabelSize, UiTheme.InkSoft, TextAlignmentOptions.Bottom);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = UiStrings.AxisShort(axis);
            _minis[axis] = new Mini { Root = col, Fill = fill.rectTransform, FillImage = fill, Label = label };
        }

        private void ToggleDetail()
        {
            SetDetail(!_detailOpen);
        }

        private void SetDetail(bool open)
        {
            _detailOpen = open;
            _detailRows.gameObject.SetActive(open);
            _detailMinis.gameObject.SetActive(!open);
            _detailToggle.text = UiStrings.T(open ? "ledger.detail.open" : "ledger.detail.closed", Detail.Length);
        }

        /// <summary>
        /// Places the band in the paper's content area (called by the desk after it sets the paper's size) and lays out the
        /// four tiers horizontally.
        /// </summary>
        public void Reflow(float width, float height)
        {
            float f = LayoutScale;
            float titleH = TitleH * f;
            float sectionH = SectionH * f;
            float rowH = RowH * f;
            float lawH = LawRowH * f;
            float toggleH = DetailToggleH * f;
            float miniH = MiniH * f;
            float cw = Mathf.Max(160f, width - PadX * 2f);
            float ch = Mathf.Max(40f, height - PadY * 2f);
            UiFactory.Place(_title.rectTransform, 0f, 0f, cw, titleH);
            float top = titleH + 3f;
            float gh = ch - top;
            float avail = cw - GroupGap * 3f;
            float[] weights = { 0.27f, 0.27f, 0.23f, 0.23f };
            float x = 0f;
            float[] gw = new float[4];
            for (int g = 0; g < 4; g++)
            {
                gw[g] = Mathf.Max(120f, avail * weights[g]);
                UiFactory.Place(_groups[g], x, top, gw[g], gh);
                x += gw[g] + GroupGap;
            }

            // immediate (with the law row), economy and society
            for (int g = 0; g < 3; g++) UiFactory.Place(_sections[g].rectTransform, 0f, 0f, gw[g], sectionH);
            float y = sectionH;
            LayoutRow(_rows[0].Root, gw[0], y, rowH); y += rowH;
            LayoutRow(_rows[5].Root, gw[0], y, rowH);
            LayoutLawRow(gw[0], sectionH + rowH * 2f, rowH, lawH);
            y = sectionH;
            foreach (int a in Economy) { LayoutRow(_rows[a].Root, gw[1], y, rowH); y += rowH; }
            y = sectionH;
            foreach (int a in Society) { LayoutRow(_rows[a].Root, gw[2], y, rowH); y += rowH; }

            // detail tier
            UiFactory.Place((RectTransform)_detailButton.transform, 0f, 0f, gw[3], toggleH);
            UiFactory.Place(_detailMinis, 0f, toggleH, gw[3], miniH);
            UiFactory.Place(_detailRows, 0f, toggleH, gw[3], rowH * Detail.Length);
            for (int i = 0; i < Detail.Length; i++)
            {
                LayoutRow(_rows[Detail[i]].Root, gw[3], i * rowH, rowH);
                Mini m = _minis[Detail[i]];
                float mw = gw[3] / Detail.Length;
                UiFactory.Place(m.Root, i * mw, 0f, mw, miniH);
                float grooveX = (mw - 6f) * 0.5f;
                UiFactory.Place((RectTransform)m.Root.GetChild(0), grooveX, 0f, 6f, miniH - 18f * f);
                m.Fill.anchorMin = new Vector2(0f, 0f);
                m.Fill.anchorMax = new Vector2(1f, 0.5f);
                m.Fill.offsetMin = m.Fill.offsetMax = Vector2.zero;
                UiFactory.Place(m.Label.rectTransform, 0f, miniH - 16f * f, mw, 16f * f);
            }
        }

        private static void LayoutRow(RectTransform row, float w, float y, float rowH)
        {
            UiFactory.Place(row, 0f, y, w, rowH);
            float labelW = Mathf.Clamp(w * 0.40f, 72f, 116f);
            float valueW = 52f;
            float deltaW = 36f;
            float deltaX = labelW + valueW + 4f;
            float barX = deltaX + deltaW + 4f;
            float barW = Mathf.Max(16f, w - barX);
            var children = row;
            UiFactory.Place((RectTransform)children.GetChild(0), 0f, 0f, labelW, rowH);
            UiFactory.Place((RectTransform)children.GetChild(1), labelW, 0f, valueW, rowH);
            UiFactory.Place((RectTransform)children.GetChild(2), deltaX, 0f, deltaW, rowH);
            UiFactory.Place((RectTransform)children.GetChild(3), barX, (rowH - 6f) * 0.5f, barW, 6f);
        }

        private void LayoutLawRow(float w, float y, float rowH, float lawH)
        {
            UiFactory.Place(_lawRow, 0f, y, w, lawH);
            UiFactory.Place(_lawLine, 0f, 0f, w, rowH);
            float labelW = Mathf.Clamp(w * 0.34f, 60f, 104f);
            float valueW = 46f;
            UiFactory.Place(_lawLabel.rectTransform, 0f, 0f, labelW, rowH);
            UiFactory.Place(_lawValue.rectTransform, labelW, 0f, valueW, rowH);
            UiFactory.Place(_lawNote.rectTransform, labelW + valueW + 3f, 0f, Mathf.Max(20f, w - labelW - valueW - 3f), rowH);
            UiFactory.Place(_pipsRow, 0f, rowH + 2f, w, 14f);
            var h = _pipsRow.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            if (h != null)
            {
                h.childAlignment = TextAnchor.MiddleLeft;
                h.padding = new RectOffset(0, 0, 1, 1);
            }
            for (int i = 0; i < _pips.Length; i++)
            {
                _pips[i].rectTransform.sizeDelta = new Vector2(11f, 11f);
            }
        }

        /// <summary>Updates the labels and note when the UI language changes (D10).</summary>
        public void ApplyLocale()
        {
            if (_title == null) return;
            _title.text = UiStrings.T("ledger.title");
            _sections[0].text = UiStrings.T("ledger.section.immediate");
            _sections[1].text = UiStrings.T("ledger.section.economy");
            _sections[2].text = UiStrings.T("ledger.section.society");
            for (int a = 0; a < Constants.AxisCount; a++)
            {
                if (_axisLabels[a] != null) _axisLabels[a].text = UiStrings.AxisName(a);
            }
            foreach (int a in Detail) if (_minis[a] != null && _minis[a].Label != null) _minis[a].Label.text = UiStrings.AxisShort(a);
            _lawLabel.text = UiStrings.T("ledger.law");
            SetDetail(_detailOpen);
            UpdateLawNote();
        }

        private void UpdateLawNote()
        {
            if (_lawNote == null) return;
            int limit = _balance.LawLimit;
            int over = _lastValid - limit;
            string lim = over > 0
                ? "<color=" + UiTheme.Tag(UiTheme.Warning) + ">" + UiStrings.T("ledger.law.over", over) + "</color>"
                : UiStrings.T("ledger.law.remaining", -over);
            _lawNote.text = lim + UiStrings.T("ledger.law.loophole", _lastLoopholes);
        }

        public void OnState(GameState s)
        {
            if (_lastW == null || s.Turn == Constants.FirstTurn || s.Turn < _lastTurn)
            {
                _deltaBase = (int[])s.W.Clone();   // a new run (or a restore): no change to show yet
            }
            else if (s.Turn != _lastTurn)
            {
                _deltaBase = _lastW;               // the change shown is against the previous turn's weights
            }
            _lastW = (int[])s.W.Clone();
            _lastTurn = s.Turn;
            int[] before = _deltaBase;
            for (int a = 0; a < Constants.AxisCount; a++)
            {
                int w = s.W[a];
                // presentation only: floats never flow back into the core
                float half = Mathf.Clamp(w / (float)Constants.WeightMax, -1f, 1f) * 0.5f;
                Row r = _rows[a];
                if (r != null)
                {
                    r.Value.text = UiFactory.Signed(w);
                    int d = w - before[a];
                    r.Delta.text = d == 0 ? "" : (d > 0 ? "▲" : "▼") + UiFactory.Signed(d).Substring(1);
                    r.Fill.anchorMin = new Vector2(Mathf.Min(0.5f, 0.5f + half), 0f);
                    r.Fill.anchorMax = new Vector2(Mathf.Max(0.5f, 0.5f + half), 1f);
                    r.Fill.offsetMin = r.Fill.offsetMax = Vector2.zero;
                    r.Fill.GetComponent<UnityEngine.UI.Image>().color = w >= 0 ? UiTheme.Vermilion : UiTheme.Ink;
                }
                Mini m = _minis[a];
                if (m != null)
                {
                    m.Fill.anchorMin = new Vector2(0f, Mathf.Min(0.5f, 0.5f + half));
                    m.Fill.anchorMax = new Vector2(1f, Mathf.Max(0.5f, 0.5f + half));
                    m.Fill.offsetMin = m.Fill.offsetMax = Vector2.zero;
                    m.FillImage.color = w >= 0 ? UiTheme.Vermilion : UiTheme.Ink;
                }
            }
            _lastValid = s.ValidStatuteCount();
            _lastLoopholes = s.LoopholeCount;
            int limit = _balance.LawLimit;
            _lawValue.text = _lastValid.ToString(CultureInfo.InvariantCulture) + "/" + limit.ToString(CultureInfo.InvariantCulture);
            for (int i = 0; i < _pips.Length; i++)
            {
                bool filled = i < _lastValid;
                _pips[i].sprite = filled ? PaperArt.Circle : PaperArt.Ring;
                _pips[i].color = filled ? UiTheme.Vermilion : UiTheme.WithAlpha(UiTheme.Ink, 0.45f);
            }
            UpdateLawNote();
        }
    }
}
