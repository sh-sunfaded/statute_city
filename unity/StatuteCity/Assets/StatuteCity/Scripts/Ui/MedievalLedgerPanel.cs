using System;
using System.Globalization;
using StatuteCity.Core;
using TMPro;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// Medieval developer ledger (D12): hidden unless UiSettings.DeveloperMode is on. Because W is never handed to the UI,
    /// this panel shows only public district aggregates grouped by the 16 medieval axes; it has no raw weights or treasury.
    /// </summary>
    public sealed class MedievalLedgerPanel
    {
        public PaperPanel Paper { get; private set; }
        public bool Visible { get { return Paper != null && Paper.Root.gameObject.activeSelf; } }

        private readonly TextMeshProUGUI[] _values = new TextMeshProUGUI[MedievalConstants.AxisCount];
        private readonly TextMeshProUGUI[] _names = new TextMeshProUGUI[MedievalConstants.AxisCount];
        private TextMeshProUGUI _title;
        private JsonValue _publicState;

        public MedievalLedgerPanel(Transform parent)
        {
            Build(parent);
            RefreshVisibility();
        }

        private void Build(Transform parent)
        {
            Paper = UiFactory.Paper("MedievalLedger", parent, 14f, 8f);
            RectTransform c = Paper.Content;
            UiFactory.VStack(c, 2f);
            _title = UiFactory.Text("Title", c, UiFonts.SansRegular, UiTheme.SectionLabelSize, UiTheme.InkSoft, TextAlignmentOptions.TopLeft, 0.2f);
            _title.text = MedievalUiText.Loc("medieval.ledger.title", "16 axes: public district land value sum");
            for (int a = 0; a < MedievalConstants.AxisCount; a++)
            {
                var row = UiFactory.Rect("Axis" + a, c);
                UiFactory.Layout(row, 17f, 0f, 15f);
                _names[a] = UiFactory.Text("Label", row, UiFonts.SansRegular, UiTheme.LedgerLabelSize, UiTheme.InkSoft, TextAlignmentOptions.MidlineLeft);
                _names[a].textWrappingMode = TextWrappingModes.NoWrap;
                _names[a].overflowMode = TextOverflowModes.Ellipsis;
                UiFactory.ShrinkToFit(_names[a], 0.75f);
                _names[a].text = MedievalUiText.AxisName(a);
                _names[a].rectTransform.anchorMin = new Vector2(0f, 0f);
                _names[a].rectTransform.anchorMax = new Vector2(0.72f, 1f);
                _names[a].rectTransform.offsetMin = Vector2.zero;
                _names[a].rectTransform.offsetMax = Vector2.zero;
                _values[a] = UiFactory.Text("Value", row, UiFonts.SerifBold, UiTheme.LedgerValueSize, UiTheme.Ink, TextAlignmentOptions.MidlineRight);
                _values[a].rectTransform.anchorMin = new Vector2(0.72f, 0f);
                _values[a].rectTransform.anchorMax = new Vector2(1f, 1f);
                _values[a].rectTransform.offsetMin = Vector2.zero;
                _values[a].rectTransform.offsetMax = Vector2.zero;
                _values[a].text = "0";
            }
        }

        public void OnPublicState(JsonValue publicState)
        {
            _publicState = publicState;
            var sums = new long[MedievalConstants.AxisCount];
            JsonValue districts = publicState == null ? null : publicState.Get("districts");
            if (districts != null && districts.Kind == JsonKind.Array)
            {
                foreach (JsonValue d in districts.Items)
                {
                    JsonValue ax = d.Get("axis");
                    JsonValue lv = d.Get("landValue");
                    if (ax == null || ax.Kind != JsonKind.Integer || lv == null || lv.Kind != JsonKind.Integer) continue;
                    int a = (int)ax.IntValue;
                    if (a >= 0 && a < sums.Length) sums[a] += lv.IntValue;
                }
            }
            for (int a = 0; a < _values.Length; a++)
            {
                _values[a].text = sums[a].ToString(CultureInfo.InvariantCulture);
                _names[a].text = MedievalUiText.AxisName(a);
            }
            RefreshVisibility();
        }

        public void RefreshVisibility()
        {
            if (Paper == null || Paper.Root == null) return;
            bool show = UiSettings.DeveloperMode;
            if (Paper.Root.gameObject.activeSelf != show) Paper.Root.gameObject.SetActive(show);
        }

        public void ApplyLocale()
        {
            if (_title == null) return;
            _title.text = MedievalUiText.Loc("medieval.ledger.title", "16 axes: public district land value sum");
            for (int a = 0; a < _names.Length; a++) _names[a].text = MedievalUiText.AxisName(a);
        }

        public void ApplyTextScale()
        {
            if (Paper != null) ScaledText.ApplyAll(UiSettings.TextScale);
        }
    }
}
