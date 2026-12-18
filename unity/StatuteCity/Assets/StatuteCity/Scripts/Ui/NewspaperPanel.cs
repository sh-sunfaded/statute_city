using System.Globalization;
using StatuteCity.Core;
using StatuteCity.Slm;
using TMPro;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// The newspaper (right column, UI spec §5.2): tilted -0.6°, masthead with a double rule, the front-page headline (23),
    /// a subhead, and the body in two columns; the SLM narration (1..200 characters, or the template sentence) fills the body.
    /// Newspaper text is all Noto Serif JP (decision D5).
    ///
    /// Loophole events (decision D2): the newspaper's own animation stops and a warning block (warning colour, a triangle and
    /// words) is shown above the headline. The seal's stamp keeps playing, and nothing else of the desk changes.
    /// </summary>
    public sealed class NewspaperPanel
    {
        private readonly CoreData _data;

        public PaperPanel Paper { get; private set; }

        private TextMeshProUGUI _masthead, _section, _issue, _headline, _subhead, _bodyLeft, _bodyRight, _source, _warningText;
        private RectTransform _warning;
        private Tween _fade;
        private int _shownRevision = -1;
        private GameState _lastState;
        private TurnReport _lastReport;
        private string _lastNarration = "";
        private bool _lastFromModel;

        public NewspaperPanel(Transform parent, CoreData data)
        {
            _data = data;
            Build(parent);
        }

        private void Build(Transform parent)
        {
            Paper = UiFactory.Paper("Newspaper", parent, 20f, 16f);   // .newspaper padding 16px 20px
            Paper.Sheet.localRotation = Quaternion.Euler(0f, 0f, DeskConstants.NewspaperTiltDeg);
            RectTransform c = Paper.Content;
            UiFactory.VStack(c, 4f);

            var mast = UiFactory.Rect("Masthead", c);
            UiFactory.Layout(mast, 20f, 0f, 20f);
            _masthead = UiFactory.Text("Name", mast, UiFonts.SerifBold, UiTheme.MastheadSize, UiTheme.Ink, TextAlignmentOptions.BottomLeft, 0.25f);
            UiFactory.Stretch(_masthead.rectTransform);
            _masthead.text = UiStrings.T("news.masthead");
            _issue = UiFactory.Text("Issue", mast, UiFonts.SerifRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft, TextAlignmentOptions.BottomRight, 0.1f);
            UiFactory.Stretch(_issue.rectTransform);
            UiFactory.DoubleRule("Rule", c, UiTheme.Ink);

            // the loophole warning (decision D2), hidden unless the last turn had a loophole event
            _warning = UiFactory.Rect("Warning", c);
            UiFactory.VStack(_warning, 0f, 40, 7, 8, 8);   // the block is as tall as its text
            var wbg = UiFactory.Image("Back", _warning, UiTheme.WithAlpha(UiTheme.Warning, 0.10f));
            UiFactory.Stretch(wbg.rectTransform);
            Free(wbg);
            var wframe = UiFactory.Image("Frame", _warning, UiTheme.Warning, PaperArt.Rounded, true);
            wframe.fillCenter = false;
            wframe.pixelsPerUnitMultiplier = 2f;   // 2-unit frame
            UiFactory.Stretch(wframe.rectTransform);
            Free(wframe);
            var tri = UiFactory.Image("Mark", _warning, UiTheme.Warning, PaperArt.Triangle);
            tri.rectTransform.anchorMin = tri.rectTransform.anchorMax = new Vector2(0f, 1f);
            tri.rectTransform.pivot = new Vector2(0f, 1f);
            tri.rectTransform.sizeDelta = new Vector2(24f, 24f);
            tri.rectTransform.anchoredPosition = new Vector2(8f, -8f);
            Free(tri);
            _warningText = UiFactory.Text("Text", _warning, UiFonts.SansMedium, UiTheme.NoteSize, UiTheme.Warning, TextAlignmentOptions.TopLeft, 0f, 1.5f);
            _warning.gameObject.SetActive(false);

            _section = UiFactory.Text("Section", c, UiFonts.SansRegular, UiTheme.SectionLabelSize, UiTheme.InkSoft, TextAlignmentOptions.TopLeft, 0.2f);
            _section.text = UiStrings.T("news.section");
            _headline = UiFactory.Text("Headline", c, UiFonts.SerifBold, UiTheme.HeadlineSize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.35f);
            _subhead = UiFactory.Text("Subhead", c, UiFonts.SerifBold, UiTheme.SubheadSize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.4f);
            // the headings keep their full height; the body below gives way (device check finding 1: the body ran over them)
            UiFactory.KeepHeight(_section);
            UiFactory.KeepHeight(_headline);
            UiFactory.KeepHeight(_subhead);
            UiFactory.KeepHeight(_warningText);
            UiFactory.Rule("FrontRule", c, UiTheme.InkFaint);

            // two columns: the left column overflows into the right one (TMP linked text), with a column rule between
            var cols = UiFactory.Rect("Columns", c);
            UiFactory.Layout(cols, -1f, 1f, 0f);   // the body gives way first when the column is short
            _bodyLeft = UiFactory.Text("Left", cols, UiFonts.SerifLight, UiTheme.NewsFrontBodySize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.7f);
            _bodyLeft.rectTransform.anchorMin = new Vector2(0f, 0f);
            _bodyLeft.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _bodyLeft.rectTransform.offsetMin = new Vector2(0f, 0f);
            _bodyLeft.rectTransform.offsetMax = new Vector2(-9f, 0f);
            _bodyRight = UiFactory.Text("Right", cols, UiFonts.SerifLight, UiTheme.NewsFrontBodySize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.7f);
            _bodyRight.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            _bodyRight.rectTransform.anchorMax = new Vector2(1f, 1f);
            _bodyRight.rectTransform.offsetMin = new Vector2(9f, 0f);
            _bodyRight.rectTransform.offsetMax = new Vector2(0f, 0f);
            _bodyLeft.overflowMode = TextOverflowModes.Linked;
            _bodyLeft.linkedTextComponent = _bodyRight;
            _bodyRight.overflowMode = TextOverflowModes.Ellipsis;
            var colRule = UiFactory.Image("ColumnRule", cols, UiTheme.InkFaint);
            colRule.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            colRule.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            colRule.rectTransform.sizeDelta = new Vector2(1f, 0f);

            _source = UiFactory.Text("Source", c, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);
            UiFactory.KeepHeight(_source);
        }

        /// <summary>
        /// The height the paper needs at a given width for its headings, the source line and two lines of body text
        /// (the desk gives the newspaper at least this much, so nothing overlaps).
        /// </summary>
        public float MinHeight(float width)
        {
            Paper.Root.sizeDelta = new Vector2(width, Paper.Root.sizeDelta.y);
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(Paper.Content);
            float headings = UnityEngine.UI.LayoutUtility.GetMinHeight(Paper.Content);
            float twoLines = 2f * UiTheme.NewsFrontBodySize * UiSettings.TextScale * 1.7f;
            return headings + twoLines + 16f * 2f + 8f;   // + padding top and bottom, + a little air
        }

        /// <summary>Redraws the issue. <paramref name="narration"/> is the latest SLM description (may be empty).</summary>
        public void OnState(GameState s, TurnReport report, int revision, string narration, bool fromModel)
        {
            _lastState = s;
            _lastReport = report;
            _lastNarration = narration ?? "";
            _lastFromModel = fromModel;
            bool newIssue = revision != _shownRevision;
            _shownRevision = revision;
            UpdateTexts();

            if (!newIssue) return;
            bool loophole = report != null && report.Loopholes != null && report.Loopholes.Count > 0;
            // paper-fade for a new issue, except during a loophole event (D2: the newspaper's animation stops)
            if (_fade != null) _fade.Kill();
            if (loophole)
            {
                Paper.Group.alpha = 1f;
                Paper.Sheet.anchoredPosition = Vector2.zero;
                return;
            }
            bool skippable = s.Turn >= UiSettings.RepeatSkipFromTurn;
            float rise = UiSettings.ReduceMotion ? 0f : DeskConstants.FadeRise;
            _fade = Tweens.Run(UiSettings.FadeSeconds, Ease.OutCubic, p =>
            {
                Paper.Group.alpha = p;
                Paper.Sheet.anchoredPosition = new Vector2(0f, -rise * (1f - p));
            }, null, skippable);
            DeskSounds.Paper();
        }

        /// <summary>Updates masthead, headings, warning and source for the current language (D10) without a new issue.</summary>
        public void ApplyLocale()
        {
            if (_masthead == null) return;
            _masthead.text = UiStrings.T("news.masthead");
            _section.text = UiStrings.T("news.section");
            if (_lastState != null) UpdateTexts();
        }

        private void UpdateTexts()
        {
            GameState s = _lastState;
            TurnReport report = _lastReport;
            if (s == null) return;
            _issue.text = UiStrings.T("news.issue", s.Turn);

            bool loophole = report != null && report.Loopholes != null && report.Loopholes.Count > 0;
            _warning.gameObject.SetActive(loophole);
            _subhead.gameObject.SetActive(!loophole);   // D2: the warning takes the room of the subhead
            if (loophole)
            {
                LoopholeEvent e = report.Loopholes[report.Loopholes.Count - 1];
                _warningText.text = UiStrings.T("news.warning", e.Ordinal, e.ValidCount, _data.Balance.LawLimit,
                    e.Excess, UiStrings.AxisName(e.RepresentativeAxis), Percent(e.Rate));
            }

            Headline(s, report, out string head, out string sub);
            _headline.text = head;
            _subhead.text = sub;
            UpdateBody();
        }

        /// <summary>Only the body changes (the narration arrives after the state changed).</summary>
        public void SetBody(string narration, bool fromModel)
        {
            _lastNarration = narration ?? "";
            _lastFromModel = fromModel;
            UpdateBody();
        }

        private void UpdateBody()
        {
            string narration = _lastNarration ?? "";
            // The narration body is the SLM newspaper description: it stays Japanese (UI spec §14).
            string body = narration.Length > 0 ? narration : "本日の市政に特段の動きなし。各地区は平常どおり。";
            if (_bodyLeft.text != body) _bodyLeft.text = body;
            _source.text = narration.Length == 0 ? "" : _lastFromModel ? UiStrings.T("news.source.model") : UiStrings.T("news.source.template");
        }

        private void Headline(GameState s, TurnReport report, out string head, out string sub)
        {
            if (s.RunEnded)
            {
                string ending = s.EndingId.HasValue ? UiStrings.EndingName(_data, s.EndingId.Value) : "";
                head = ending.Length > 0 ? UiStrings.T("news.head.ended_named", ending) : UiStrings.T("news.head.ended");
                sub = UiStrings.T("news.sub.ended", s.Turn);
                return;
            }
            if (report == null)
            {
                head = UiStrings.T("news.head.start");
                sub = UiStrings.T("news.sub.start");
                return;
            }
            if (report.Loopholes != null && report.Loopholes.Count > 0)
            {
                head = UiStrings.T("news.head.loophole");
                sub = UiStrings.T("news.sub.loophole");
                return;
            }
            int axis = -1, best = 0;
            if (report.DeltaAxis != null)
            {
                for (int a = 0; a < report.DeltaAxis.Length; a++)
                {
                    int m = System.Math.Abs(report.DeltaAxis[a]);
                    if (m > best) { best = m; axis = a; }
                }
            }
            head = axis < 0 ? UiStrings.T("news.head.noeffect") : UiStrings.T("news.head.axis", UiStrings.AxisName(axis));
            sub = report.OmnibusFired ? UiStrings.T("news.sub.omnibus") : UiStrings.T("news.sub.turn", report.Turn, s.ValidStatuteCount());
        }

        /// <summary>Takes an image out of the block's layout (it is placed by anchors).</summary>
        private static void Free(Component c)
        {
            c.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
        }

        private static string Percent(int rate)
        {
            // rate is fixed-point (SCALE 1000): 1000 = +100%
            return (rate / 10.0).ToString("+0.0;\u22120.0;0.0", CultureInfo.InvariantCulture) + "%";
        }
    }
}
