using System.Globalization;
using StatuteCity.Core;
using StatuteCity.Slm;
using TMPro;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// The ledger of the sixteen axes (right column under the newspaper, UI spec §5.6), in three tiers (decision D1):
    /// immediate = fiscal, public safety and the loophole threshold; to check = economy and society; detail = the other seven,
    /// folded by default. Each axis row has its name (sans 12, ink-soft), value (serif bold 18), change (sans 11) and a weight
    /// bar on the paper (an ink-faint groove filled vermilion for positive and ink for negative, with ticks at the end
    /// threshold). While the detail tier is folded its seven bars stay visible as small columns, so all sixteen bars always show.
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

        /// <summary>Axis row height: sixteen bars, three tiers and the threshold fit a 1280x720 desk without scrolling.</summary>
        private const float RowHeight = 20f;

        private readonly Balance _balance;
        private readonly Row[] _rows = new Row[Constants.AxisCount];
        private readonly Mini[] _minis = new Mini[Constants.AxisCount];
        private readonly UnityEngine.UI.Image[] _pips;
        private TextMeshProUGUI _lawValue, _lawNote, _detailToggle;
        private RectTransform _detailRows, _detailMinis;
        private bool _detailOpen;
        private int[] _lastW;      // weights of the last state drawn
        private int[] _deltaBase;  // weights before the current turn, for the change column
        private int _lastTurn = -1;

        public PaperPanel Paper { get; private set; }

        private sealed class Row
        {
            public TextMeshProUGUI Value, Delta;
            public RectTransform Fill;
        }

        private sealed class Mini
        {
            public RectTransform Fill;
            public UnityEngine.UI.Image FillImage;
        }

        public LedgerPanel(Transform parent, Balance balance)
        {
            _balance = balance;
            _pips = new UnityEngine.UI.Image[Mathf.Max(1, balance.LawLimit)];
            Build(parent);
        }

        private void Build(Transform parent)
        {
            Paper = UiFactory.Paper("Ledger", parent, 16f, 10f);
            // The ledger scrolls when the column is too short (UI spec §2: the side columns may scroll). The detail toggle and
            // the seven folded bars are pinned to the bottom so all sixteen bars stay in view (D1; device check finding 3).
            var c = UiFactory.ScrollWithFooter(Paper, 2f, out RectTransform footer);
            UiFactory.VStack(c, 1f);
            UiFactory.VStack(footer, 0f);
            UiFactory.Rule("FooterRule", footer, UiTheme.InkFaint);

            var title = UiFactory.Text("Title", c, UiFonts.SansRegular, UiTheme.PanelTitleSize, UiTheme.InkSoft, TextAlignmentOptions.TopLeft, 0.3f);
            title.text = "台帳　十六分野の重み";

            Section(c, "即時");
            foreach (int a in Immediate) AxisRow(c, a);
            LawRow(c);

            Section(c, "要確認　経済");
            foreach (int a in Economy) AxisRow(c, a);
            Section(c, "要確認　社会");
            foreach (int a in Society) AxisRow(c, a);

            // detail: a toggle header, the folded bars, and the rows shown when open
            var head = UiFactory.Button("DetailToggle", footer, "", UiFonts.SansRegular, UiTheme.SectionLabelSize, UiTheme.InkSoft,
                new Color(0f, 0f, 0f, 0f), ToggleDetail, out _detailToggle);
            _detailToggle.alignment = TextAlignmentOptions.MidlineLeft;
            _detailToggle.characterSpacing = UiTheme.Em(0.2f);
            _detailToggle.rectTransform.offsetMin = new Vector2(0f, 0f);
            UiFactory.Layout(head, 26f, 0f, 26f);   // a touchable header even though the label is small (the folded bars below are part of the toggle too)
            _detailMinis = UiFactory.Rect("Folded", footer);
            UiFactory.Layout(_detailMinis, 42f, 0f, 42f);
            var minis = UiFactory.HStack(_detailMinis, 6f, TextAnchor.LowerLeft);
            minis.childControlHeight = true;
            minis.childForceExpandHeight = true;
            foreach (int a in Detail) MiniBar(_detailMinis, a);
            _detailRows = UiFactory.Rect("DetailRows", c);
            UiFactory.VStack(_detailRows, 1f);
            foreach (int a in Detail) AxisRow(_detailRows, a);
            SetDetail(false);
        }

        private static void Section(RectTransform parent, string label)
        {
            var t = UiFactory.Text("Section", parent, UiFonts.SansRegular, UiTheme.SectionLabelSize, UiTheme.InkSoft, TextAlignmentOptions.BottomLeft, 0.2f);
            t.text = label;
            UiFactory.Layout(t, 16f, 0f, 16f);
        }

        private void AxisRow(RectTransform parent, int axis)
        {
            var row = UiFactory.Rect("Axis" + axis, parent);
            UiFactory.Layout(row, RowHeight, 0f, RowHeight);
            var label = UiFactory.Text("Label", row, UiFonts.SansRegular, UiTheme.LedgerLabelSize, UiTheme.InkSoft, TextAlignmentOptions.MidlineLeft);
            Columns(label.rectTransform, 0f, 90f);   // a small gap before the value column
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;   // only if even the shrunk text does not fit
            UiFactory.ShrinkToFit(label, 0.75f);
            label.text = SlmPrompts.AxisName(axis);
            var value = UiFactory.Text("Value", row, UiFonts.SerifBold, UiTheme.LedgerValueSize, UiTheme.Ink, TextAlignmentOptions.MidlineRight);
            Columns(value.rectTransform, 96f, 56f);
            value.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.ShrinkToFit(value, 0.8f);   // at 1.3 "+0.00" would run left into the label
            var delta = UiFactory.Text("Delta", row, UiFonts.SansRegular, UiTheme.LedgerDeltaSize, UiTheme.InkSoft, TextAlignmentOptions.MidlineLeft);
            Columns(delta.rectTransform, 158f, 44f);
            delta.textWrappingMode = TextWrappingModes.NoWrap;

            var bar = UiFactory.Rect("Bar", row);
            bar.anchorMin = new Vector2(0f, 0.5f);
            bar.anchorMax = new Vector2(1f, 0.5f);
            bar.pivot = new Vector2(0f, 0.5f);
            bar.offsetMin = new Vector2(206f, -4f);
            bar.offsetMax = new Vector2(0f, 4f);
            var groove = UiFactory.Image("Groove", bar, UiTheme.InkFaint, PaperArt.Rounded, true);
            UiFactory.Stretch(groove.rectTransform);
            Tick(bar, 0.5f, UiTheme.InkSoft, 1f);
            float t = _balance.EndThreshold / (float)Constants.WeightMax;   // end threshold (0.8) on both sides
            Tick(bar, 0.5f - t * 0.5f, UiTheme.WithAlpha(UiTheme.Warning, 0.7f), 1f);
            Tick(bar, 0.5f + t * 0.5f, UiTheme.WithAlpha(UiTheme.Warning, 0.7f), 1f);
            var fill = UiFactory.Image("Fill", bar, UiTheme.Vermilion);
            _rows[axis] = new Row { Value = value, Delta = delta, Fill = fill.rectTransform };
        }

        private static void Tick(RectTransform bar, float x, Color color, float width)
        {
            var tick = UiFactory.Image("Tick", bar, color);
            tick.rectTransform.anchorMin = new Vector2(x, 0f);
            tick.rectTransform.anchorMax = new Vector2(x, 1f);
            tick.rectTransform.sizeDelta = new Vector2(width, 4f);
            tick.rectTransform.anchoredPosition = Vector2.zero;
        }

        private static void Columns(RectTransform rt, float x, float w)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            // Taller than the row by 8 above and below: at text scale 1.3 a line is taller than the row, and TMP's ellipsis
            // mode hides a line that does not fit vertically. The text is centred, so the rows still read evenly.
            rt.offsetMin = new Vector2(x, -8f);
            rt.offsetMax = new Vector2(x + w, 8f);
        }

        /// <summary>The loophole threshold row: valid statutes against LAW_LIMIT as pips (11 units, filled vermilion).</summary>
        private void LawRow(RectTransform parent)
        {
            var row = UiFactory.Rect("LawLimit", parent);
            UiFactory.Layout(row, 38f, 0f, 38f);
            var line = UiFactory.Rect("Line", row);
            line.anchorMin = new Vector2(0f, 1f);
            line.anchorMax = new Vector2(1f, 1f);
            line.pivot = new Vector2(0f, 1f);
            line.offsetMin = new Vector2(0f, -RowHeight);
            line.offsetMax = Vector2.zero;
            var label = UiFactory.Text("Label", line, UiFonts.SansRegular, UiTheme.LedgerLabelSize, UiTheme.InkSoft, TextAlignmentOptions.MidlineLeft);
            Columns(label.rectTransform, 0f, 96f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.ShrinkToFit(label, 0.75f);
            label.text = "脱法の閾値";
            _lawValue = UiFactory.Text("Value", line, UiFonts.SerifBold, UiTheme.LedgerValueSize, UiTheme.Ink, TextAlignmentOptions.MidlineRight);
            Columns(_lawValue.rectTransform, 96f, 56f);
            _lawValue.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.ShrinkToFit(_lawValue, 0.8f);
            var pips = UiFactory.Rect("Pips", row);
            pips.anchorMin = new Vector2(0f, 0f);
            pips.anchorMax = new Vector2(1f, 0f);
            pips.pivot = new Vector2(0f, 0f);
            pips.offsetMin = new Vector2(0f, 2f);
            pips.offsetMax = new Vector2(0f, 15f);
            var h = UiFactory.HStack(pips, 3f);
            h.childControlWidth = false;
            h.childControlHeight = false;
            for (int i = 0; i < _pips.Length; i++)
            {
                var pip = UiFactory.Image("Pip" + i, pips, UiTheme.WithAlpha(UiTheme.Ink, 0.45f), PaperArt.Ring);
                pip.rectTransform.sizeDelta = new Vector2(11f, 11f);
                _pips[i] = pip;
            }
            _lawNote = UiFactory.Text("Note", line, UiFonts.SansRegular, UiTheme.LedgerDeltaSize, UiTheme.InkSoft, TextAlignmentOptions.MidlineLeft);
            _lawNote.rectTransform.anchorMin = new Vector2(0f, 0f);
            _lawNote.rectTransform.anchorMax = new Vector2(1f, 1f);
            _lawNote.rectTransform.offsetMin = new Vector2(160f, 0f);
            _lawNote.rectTransform.offsetMax = Vector2.zero;
            _lawNote.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private void MiniBar(RectTransform parent, int axis)
        {
            var col = UiFactory.Rect("Mini" + axis, parent);
            var le = col.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredWidth = 30f;
            var groove = UiFactory.Image("Groove", col, UiTheme.InkFaint, PaperArt.Rounded, true);
            groove.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            groove.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            groove.rectTransform.offsetMin = new Vector2(-3f, 18f);   // room for the label at text scale 1.3
            groove.rectTransform.offsetMax = new Vector2(3f, 0f);
            var fill = UiFactory.Image("Fill", groove.transform, UiTheme.Vermilion);
            var label = UiFactory.Text("No", col, UiFonts.SansRegular, UiTheme.SectionLabelSize, UiTheme.InkSoft, TextAlignmentOptions.Bottom);
            label.rectTransform.anchorMin = new Vector2(0f, 0f);
            label.rectTransform.anchorMax = new Vector2(1f, 0f);
            label.rectTransform.pivot = new Vector2(0.5f, 0f);
            label.rectTransform.sizeDelta = new Vector2(0f, 16f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = ShortName(axis);
            _minis[axis] = new Mini { Fill = fill.rectTransform, FillImage = fill };
        }

        /// <summary>Two-character names for the folded bars (the full name is in the opened rows).</summary>
        private static string ShortName(int axis)
        {
            string n = SlmPrompts.AxisName(axis);
            int slash = n.IndexOf('/');
            string first = slash > 0 ? n.Substring(0, slash) : n;
            return first.Length > 2 ? first.Substring(0, 2) : first;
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
            _detailToggle.text = (open ? "－ " : "＋ ") + "詳細　残り " + Detail.Length + " 分野" + (open ? " (たたむ)" : " (開く)");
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
            int valid = s.ValidStatuteCount();
            int limit = _balance.LawLimit;
            _lawValue.text = valid.ToString(CultureInfo.InvariantCulture) + "/" + limit.ToString(CultureInfo.InvariantCulture);
            for (int i = 0; i < _pips.Length; i++)
            {
                bool filled = i < valid;
                _pips[i].sprite = filled ? PaperArt.Circle : PaperArt.Ring;
                _pips[i].color = filled ? UiTheme.Vermilion : UiTheme.WithAlpha(UiTheme.Ink, 0.45f);
            }
            int over = valid - limit;
            _lawNote.text = (over > 0 ? "<color=" + UiTheme.Tag(UiTheme.Warning) + ">上限を" + over + "件超過</color>" : "上限まで残り" + (-over) + "件") +
                            "・脱法" + s.LoopholeCount + "回";
        }
    }
}
