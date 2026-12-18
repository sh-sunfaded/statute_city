using System;
using StatuteCity.Core;
using TMPro;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>Medieval newspaper. It displays only the allowlisted public state and the advisory narration text.</summary>
    public sealed class MedievalNewspaperPanel
    {
        public PaperPanel Paper { get; private set; }
        public string BodyText { get { return _body == null ? "" : _body.text; } }
        public string HeadlineText { get { return _headline == null ? "" : _headline.text; } }

        private TextMeshProUGUI _masthead, _issue, _headline, _subhead, _body, _source;
        private JsonValue _publicState;
        private string _narration = "";
        private bool _fromModel;

        public MedievalNewspaperPanel(Transform parent)
        {
            Build(parent);
        }

        private void Build(Transform parent)
        {
            Paper = UiFactory.Paper("MedievalNewspaper", parent, 20f, 16f);
            Paper.Sheet.localRotation = Quaternion.Euler(0f, 0f, DeskConstants.NewspaperTiltDeg);
            RectTransform c = Paper.Content;
            UiFactory.VStack(c, 4f);

            _masthead = UiFactory.Text("Name", c, UiFonts.SerifBold, UiTheme.MastheadSize, UiTheme.Ink, TextAlignmentOptions.BottomLeft, 0.25f);
            _masthead.text = MedievalUiText.Loc("medieval.news.masthead", UiSettings.Japanese ? "中世都市新聞" : "Medieval City Gazette");
            UiFactory.DoubleRule("Rule", c, UiTheme.Ink);
            _issue = UiFactory.Text("Issue", c, UiFonts.SerifRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);
            _headline = UiFactory.Text("Headline", c, UiFonts.SerifBold, UiTheme.HeadlineSize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.35f);
            _subhead = UiFactory.Text("Subhead", c, UiFonts.SerifBold, UiTheme.SubheadSize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.4f);
            _body = UiFactory.Text("Body", c, UiFonts.SerifLight, UiTheme.NewsFrontBodySize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.7f);
            _source = UiFactory.Text("Source", c, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);
            UiFactory.KeepHeight(_headline);
            UiFactory.KeepHeight(_subhead);
            UpdateTexts();
        }

        public void OnPublicState(JsonValue publicState, JsonValue report, string narration, bool fromModel)
        {
            _publicState = publicState;
            _narration = narration ?? "";
            _fromModel = fromModel;
            UpdateTexts();
        }

        public void SetNarration(string narration, bool fromModel)
        {
            _narration = narration ?? "";
            _fromModel = fromModel;
            UpdateTexts();
        }

        private void UpdateTexts()
        {
            if (_masthead == null) return;
            _masthead.text = MedievalUiText.Loc("medieval.news.masthead", UiSettings.Japanese ? "中世都市新聞" : "Medieval City Gazette");
            int turn = _publicState == null ? 0 : IntOf(_publicState.Get("turn"));
            _issue.text = MedievalUiText.FormatCount("medieval.news.issue", "Medieval city chronicle, turn {0}", turn);
            _headline.text = MedievalUiText.Loc("medieval.news.headline", "City record");
            _subhead.text = _publicState != null && BoolOf(_publicState.Get("runEnded"))
                ? MedievalUiText.Loc("medieval.news.ended", "The run has ended")
                : MedievalUiText.Loc("medieval.news.subhead", "Confirmed public facts and advisory narration");
            _body.text = string.IsNullOrEmpty(_narration)
                ? MedievalUiText.Loc("medieval.news.empty", "No confirmed narration yet.")
                : _narration;
            _source.text = _fromModel
                ? MedievalUiText.Loc("medieval.news.source.model", "Narration: primary model (advisory)")
                : MedievalUiText.Loc("medieval.news.source.template", "Narration: deterministic template (advisory)");
        }

        public void ApplyLocale()
        {
            UpdateTexts();
        }

        public void ApplyTextScale()
        {
            // ScaledText on every TMP component applies the saved scale; no extra pass is needed here.
        }

        private static bool BoolOf(JsonValue v) { return v != null && v.Kind == JsonKind.Bool && v.BoolValue; }
        private static int IntOf(JsonValue v) { return v != null && v.Kind == JsonKind.Integer ? (int)v.IntValue : 0; }
    }
}
