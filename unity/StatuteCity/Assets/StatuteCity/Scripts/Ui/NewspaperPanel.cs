using System.Globalization;
using System.Text;
using StatuteCity.Core;
using StatuteCity.Slm;
using TMPro;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// The newspaper (right column, UI spec §5.2): tilted paper with a masthead, double rule, front-page headline,
    /// subhead, two-column lead story, and a set of brief articles generated deterministically from the current city
    /// record. The expanded edition is English and reports only values present in GameState and TurnReport; it never
    /// invents events or reads hidden state. Loophole warnings keep their existing priority (D2).
    /// </summary>
    public sealed class NewspaperPanel
    {
        private readonly CoreData _data;

        public PaperPanel Paper { get; private set; }

        private TextMeshProUGUI _masthead, _section, _issue, _headline, _subhead, _bodyLeft, _bodyRight, _source, _warningText;
        private TextMeshProUGUI _cityDeskBody, _actsBody, _watchBody, _marketBody, _noticeBody, _aboutBody;
        private TextMeshProUGUI _cityDeskHead, _actsHead, _watchHead, _marketHead, _noticeHead, _aboutHead;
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
            Paper = UiFactory.Paper("Newspaper", parent, 20f, 16f);
            Paper.Sheet.localRotation = Quaternion.Euler(0f, 0f, DeskConstants.NewspaperTiltDeg);
            RectTransform c = Paper.Content;
            UiFactory.VStack(c, 2f);

            var mast = UiFactory.Rect("Masthead", c);
            UiFactory.Layout(mast, 20f, 0f, 20f);
            _masthead = UiFactory.Text("Name", mast, UiFonts.SerifBold, UiTheme.MastheadSize, UiTheme.Ink, TextAlignmentOptions.BottomLeft, 0.25f);
            UiFactory.Stretch(_masthead.rectTransform);
            _masthead.text = "The Statute Daily";
            _issue = UiFactory.Text("Issue", mast, UiFonts.SerifRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft, TextAlignmentOptions.BottomRight, 0.1f);
            UiFactory.Stretch(_issue.rectTransform);
            UiFactory.DoubleRule("Rule", c, UiTheme.Ink);

            _warning = UiFactory.Rect("Warning", c);
            UiFactory.VStack(_warning, 0f, 40, 7, 8, 8);
            var wbg = UiFactory.Image("Back", _warning, UiTheme.WithAlpha(UiTheme.Warning, 0.10f));
            UiFactory.Stretch(wbg.rectTransform);
            Free(wbg);
            var wframe = UiFactory.Image("Frame", _warning, UiTheme.Warning, PaperArt.Rounded, true);
            wframe.fillCenter = false;
            wframe.pixelsPerUnitMultiplier = 2f;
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
            _section.text = "Front page · City edition";
            _headline = UiFactory.Text("Headline", c, UiFonts.SerifBold, UiTheme.HeadlineSize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.35f);
            _subhead = UiFactory.Text("Subhead", c, UiFonts.SerifBold, UiTheme.SubheadSize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.4f);
            UiFactory.KeepHeight(_section);
            UiFactory.KeepHeight(_headline);
            UiFactory.KeepHeight(_subhead);
            UiFactory.KeepHeight(_warningText);
            UiFactory.Rule("FrontRule", c, UiTheme.InkFaint);

            var cols = UiFactory.Rect("Columns", c);
            UiFactory.Layout(cols, 168f, 0f, 155f);
            _bodyLeft = UiFactory.Text("Left", cols, UiFonts.SerifLight, 11.5f, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.3f);
            _bodyLeft.rectTransform.anchorMin = new Vector2(0f, 0f);
            _bodyLeft.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _bodyLeft.rectTransform.offsetMin = new Vector2(0f, 0f);
            _bodyLeft.rectTransform.offsetMax = new Vector2(-9f, 0f);
            _bodyRight = UiFactory.Text("Right", cols, UiFonts.SerifLight, 11.5f, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.3f);
            _bodyRight.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            _bodyRight.rectTransform.anchorMax = new Vector2(1f, 1f);
            _bodyRight.rectTransform.offsetMin = new Vector2(9f, 0f);
            _bodyRight.rectTransform.offsetMax = new Vector2(0f, 0f);
            _bodyLeft.overflowMode = TextOverflowModes.Ellipsis;
            _bodyRight.overflowMode = TextOverflowModes.Ellipsis;
            var colRule = UiFactory.Image("ColumnRule", cols, UiTheme.InkFaint);
            colRule.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            colRule.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            colRule.rectTransform.sizeDelta = new Vector2(1f, 0f);

            UiFactory.Rule("DeskRule", c, UiTheme.InkFaint);
            BriefRow(c, 62f, "CITY DESK", out _cityDeskHead, out _cityDeskBody, "ACTS OF COUNCIL", out _actsHead, out _actsBody);
            UiFactory.Rule("WatchRule", c, UiTheme.InkFaint);
            BriefRow(c, 86f, "DISTRICT WATCH", out _watchHead, out _watchBody, "MARKET BOARD", out _marketHead, out _marketBody);
            UiFactory.Rule("NoticeRule", c, UiTheme.InkFaint);
            BriefRow(c, 50f, "PUBLIC NOTICE", out _noticeHead, out _noticeBody, "ABOUT THIS EDITION", out _aboutHead, out _aboutBody);

            _source = UiFactory.Text("Source", c, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);
            UiFactory.KeepHeight(_source);
        }

        private void BriefRow(RectTransform parent, float height, string leftTitle, out TextMeshProUGUI leftHead, out TextMeshProUGUI leftBody,
            string rightTitle, out TextMeshProUGUI rightHead, out TextMeshProUGUI rightBody)
        {
            var row = UiFactory.Rect("Briefs", parent);
            UiFactory.Layout(row, height, 0f, height);

            leftHead = BriefHeading(row, "LeftHead", 0f, 0.48f, leftTitle);
            leftBody = BriefBody(row, "LeftBody", 0f, 0.48f);
            rightHead = BriefHeading(row, "RightHead", 0.52f, 1f, rightTitle);
            rightBody = BriefBody(row, "RightBody", 0.52f, 1f);
        }

        private static TextMeshProUGUI BriefHeading(Transform row, string name, float x0, float x1, string text)
        {
            var t = UiFactory.Text(name, row, UiFonts.SansMedium, UiTheme.SectionLabelSize, UiTheme.InkSoft, TextAlignmentOptions.TopLeft, 0.16f);
            t.rectTransform.anchorMin = new Vector2(x0, 1f);
            t.rectTransform.anchorMax = new Vector2(x1, 1f);
            t.rectTransform.pivot = new Vector2(0f, 1f);
            t.rectTransform.offsetMin = Vector2.zero;
            t.rectTransform.offsetMax = Vector2.zero;
            t.rectTransform.sizeDelta = new Vector2(0f, 12f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.text = text;
            return t;
        }

        private static TextMeshProUGUI BriefBody(Transform row, string name, float x0, float x1)
        {
            var t = UiFactory.Text(name, row, UiFonts.SansRegular, 9f, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.15f);
            t.rectTransform.anchorMin = new Vector2(x0, 0f);
            t.rectTransform.anchorMax = new Vector2(x1, 1f);
            t.rectTransform.offsetMin = new Vector2(0f, 0f);
            t.rectTransform.offsetMax = new Vector2(0f, -13f);
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        public float MinHeight(float width)
        {
            Paper.Root.sizeDelta = new Vector2(width, Paper.Root.sizeDelta.y);
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(Paper.Content);
            return 620f;
        }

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

        public void ApplyLocale()
        {
            if (_masthead == null) return;
            if (_lastState != null) UpdateTexts();
        }

        private void UpdateTexts()
        {
            GameState s = _lastState;
            TurnReport report = _lastReport;
            if (s == null) return;
            _issue.text = UiStrings.T("news.issue", s.Turn);
            _masthead.text = "The Statute Daily";

            bool loophole = report != null && report.Loopholes != null && report.Loopholes.Count > 0;
            _warning.gameObject.SetActive(loophole);
            _subhead.gameObject.SetActive(!loophole);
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
            UpdateBriefs(s, report);
        }

        public void SetBody(string narration, bool fromModel)
        {
            _lastNarration = narration ?? "";
            _lastFromModel = fromModel;
            UpdateBody();
        }

        private void UpdateBody()
        {
            GameState s = _lastState;
            if (s == null) return;
            string narration = _lastNarration ?? "";
            if (narration.Length == 0) narration = EnglishFallback(s, _lastReport);
            string body = narration + "\n" + LeadSummary(s, _lastReport);
            SplitColumns(body, out string left, out string right);
            if (_bodyLeft.text != left) _bodyLeft.text = left;
            if (_bodyRight.text != right) _bodyRight.text = right;
            _source.text = _lastNarration.Length == 0 ? "Article: city desk report" : _lastFromModel
                ? "Article: language-model narration (for reading only; not applied to the game)"
                : "Article: template text · city desk report";
        }

        private static void SplitColumns(string body, out string left, out string right)
        {
            int half = body.Length / 2;
            int cut = -1;
            int best = int.MaxValue;
            int lo = System.Math.Max(1, half - 28);
            int hi = System.Math.Min(body.Length - 1, half + 28);
            for (int i = lo; i <= hi; i++)
            {
                if (!char.IsWhiteSpace(body[i])) continue;
                int d = System.Math.Abs(i - half);
                if (d < best) { best = d; cut = i; }
            }
            if (cut < 0) cut = System.Math.Max(1, System.Math.Min(body.Length - 1, half));
            left = body.Substring(0, cut).TrimEnd();
            right = body.Substring(cut).TrimStart();
        }

        private static string EnglishFallback(GameState s, TurnReport report)
        {
            return "The city record for turn " + s.Turn.ToString(CultureInfo.InvariantCulture) + " is now published.";
        }

        private string LeadSummary(GameState s, TurnReport report)
        {
            var sb = new StringBuilder();
            int rules = report == null || report.Rules == null ? 0 : report.Rules.Count;
            sb.Append("Session ").Append((s.Turn - 1).ToString(CultureInfo.InvariantCulture))
              .Append(": ").Append(rules.ToString(CultureInfo.InvariantCulture)).Append(" new · ")
              .Append(s.ValidStatuteCount().ToString(CultureInfo.InvariantCulture)).Append(" valid · ")
              .Append(s.LoopholeCount.ToString(CultureInfo.InvariantCulture)).Append(" loopholes. ");
            int best = 0;
            for (int i = 1; i < s.Zones.Length; i++) if (s.Zones[i].Indicator > s.Zones[best].Indicator) best = i;
            if (s.Zones.Length > 0)
                sb.Append(UiStrings.ZoneName(s.Zones[best].Role)).Append(" leads at ")
                  .Append(s.Zones[best].Indicator.ToString("N0", CultureInfo.InvariantCulture)).Append('.');
            return sb.ToString();
        }

        private void UpdateBriefs(GameState s, TurnReport report)
        {
            Balance bal = _data.Balance;
            var city = new StringBuilder();
            for (int i = 0; i < s.Zones.Length; i++)
            {
                if (i > 0) city.Append('\n');
                ZoneState z = s.Zones[i];
                city.Append(UiStrings.ZoneName(z.Role)).Append(' ').Append(z.Indicator.ToString("N0", CultureInfo.InvariantCulture))
                    .Append(" · ").Append(StrictnessWord(z.Strictness, bal));
            }
            _cityDeskBody.text = city.ToString();

            var acts = new StringBuilder();
            if (report != null && report.Rules != null && report.Rules.Count > 0)
            {
                for (int i = 0; i < report.Rules.Count && i < 4; i++)
                {
                    Rule r = report.Rules[i];
                    if (i > 0) acts.Append("  ");
                    acts.Append("Art. ").Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append(": ")
                        .Append(r.Axis >= 0 ? UiStrings.AxisName(r.Axis) : "No field").Append(' ').Append(Signed(r.Delta)).Append('.');
                }
            }
            else
            {
                acts.Append("No new statute moved a field this session.");
            }
            acts.Append(" Valid: ").Append(s.ValidStatuteCount().ToString(CultureInfo.InvariantCulture)).Append('.');
            _actsBody.text = acts.ToString();

            var watch = new StringBuilder();
            for (int i = 0; i < s.Zones.Length; i++)
            {
                if (i > 0) watch.Append('\n');
                watch.Append(UiStrings.ZoneName(s.Zones[i].Role)).Append(' ')
                    .Append(s.Zones[i].Indicator.ToString("N0", CultureInfo.InvariantCulture));
            }
            _watchBody.text = watch.ToString();

            int valid = s.ValidStatuteCount();
            string ending = s.RunEnded && s.EndingId.HasValue ? "#" + s.EndingId.Value.ToString(CultureInfo.InvariantCulture) : "Open";
            var market = new StringBuilder();
            market.Append("Turn ").Append(s.Turn.ToString(CultureInfo.InvariantCulture)).Append('/').Append(bal.TurnLimit.ToString(CultureInfo.InvariantCulture))
                .Append(" · valid ").Append(valid.ToString(CultureInfo.InvariantCulture)).Append('/').Append(bal.LawLimit.ToString(CultureInfo.InvariantCulture))
                .Append('\n').Append("Ending: ").Append(ending)
                .Append(" · Loopholes ").Append(s.LoopholeCount.ToString(CultureInfo.InvariantCulture));
            if (report != null && report.MapRates != null && report.MapRates.Length > 0)
                market.Append('\n').Append("Map: ").Append(CompactRates(report.MapRates));
            if (report != null && report.EconomicRates != null && report.EconomicRates.Length > 0)
                market.Append('\n').Append("Econ: ").Append(CompactRates(report.EconomicRates));
            _marketBody.text = market.ToString();

            int high = 0, low = 0;
            for (int i = 1; i < s.Zones.Length; i++)
            {
                if (s.Zones[i].Indicator > s.Zones[high].Indicator) high = i;
                if (s.Zones[i].Indicator < s.Zones[low].Indicator) low = i;
            }
            if (s.Zones.Length > 0)
            {
                _noticeBody.text = "Top: " + UiStrings.ZoneName(s.Zones[high].Role) + " "
                    + s.Zones[high].Indicator.ToString("N0", CultureInfo.InvariantCulture) + " · low: "
                    + UiStrings.ZoneName(s.Zones[low].Role) + " "
                    + s.Zones[low].Indicator.ToString("N0", CultureInfo.InvariantCulture) + ".";
            }
            _aboutBody.text = "Deterministic city record each session.";
        }

        private static string StrictnessWord(int strictness, Balance bal)
        {
            if (strictness > bal.StrictAbove) return "Strict";
            if (strictness < bal.LaxBelow) return "Lenient";
            return "Std";
        }

        private static string CompactRates(int[] rates)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < rates.Length; i++)
            {
                if (i > 0) sb.Append('/');
                sb.Append((rates[i] / 10.0).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture));
            }
            return sb.Append('%').ToString();
        }

        private static string Signed(int v)
        {
            return v.ToString("+0;-0;0", CultureInfo.InvariantCulture);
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

        private static void Free(Component c)
        {
            c.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
        }

        private static string Percent(int rate)
        {
            return (rate / 10.0).ToString("+0.0;\u22120.0;0.0", CultureInfo.InvariantCulture) + "%";
        }
    }
}
