using System.Collections.Generic;
using System.Globalization;
using System.Text;
using StatuteCity.Core;

namespace StatuteCity.Slm
{
    /// <summary>Axis and zone names (design v0.6 3) and the pure functions that turn game context into prompts.</summary>
    public static class SlmPrompts
    {
        private static readonly string[] AxisNames =
        {
            "財政", "金融", "土地利用/都市計画", "建築/防災", "交通/インフラ", "治安", "福祉/教育/医療", "環境/公害",
            "人口/住宅", "商業/産業", "文化/観光", "外交/通商", "雇用/労働", "社会保障", "エネルギー/資源", "科学技術/研究開発",
        };

        public static string AxisName(int axis)
        {
            return axis >= 0 && axis < AxisNames.Length ? AxisNames[axis] : "なし";
        }

        public static string ZoneName(string role)
        {
            switch (role)
            {
                case "industrial": return "工業";
                case "commercial": return "商業";
                case "residential": return "住宅";
                default: return role;
            }
        }

        /// <summary>Axes with a non-zero weight, strongest first (ties: lower axis number first).</summary>
        public static List<int> LeadingAxes(GameState s, int max)
        {
            var axes = new List<int>();
            for (int a = 0; a < s.W.Length; a++) if (s.W[a] != 0) axes.Add(a);
            axes.Sort((x, y) =>
            {
                int c = System.Math.Abs(s.W[y]).CompareTo(System.Math.Abs(s.W[x]));
                return c != 0 ? c : x.CompareTo(y);
            });
            if (axes.Count > max) axes.RemoveRange(max, axes.Count - max);
            return axes;
        }

        public static string EndingName(CoreData data, int id)
        {
            foreach (EndingReference r in data.Endings.References) if (r.Id == id) return r.Name;
            foreach (HiddenEnding h in data.Endings.Hidden) if (h.Id == id) return h.Name;
            return "不明";
        }

        private static SlmPromptTemplates _default;

        /// <summary>The embedded templates (data/slm-prompts.json), loaded once.</summary>
        public static SlmPromptTemplates Templates
        {
            get
            {
                SlmPromptTemplates t = _default;
                if (t == null)
                {
                    var r = SlmPromptTemplates.LoadEmbedded();
                    if (!r.IsOk) throw new System.InvalidOperationException(r.Error.ToString());
                    t = _default = r.Value;
                }
                return t;
            }
        }

        public const int MaxLawTextLength = 400;

        public static SlmRequest ForNarration(GameState state, CoreData data)
        {
            return ForNarration(state, data, Templates);
        }

        /// <summary>
        /// Narration prompt (W2 spec 2.3). The statutes shown are those enacted in the latest turn that has any.
        /// The law text is substituted last, so braces inside a statute are never read as placeholders.
        /// </summary>
        public static SlmRequest ForNarration(GameState state, CoreData data, SlmPromptTemplates templates)
        {
            GameState snap = state.Clone();
            var top = new StringBuilder();
            foreach (int a in LeadingAxes(snap, 3))
            {
                if (top.Length > 0) top.Append(", ");
                top.Append(AxisName(a)).Append(':').Append(Num(snap.W[a]));
            }
            if (top.Length == 0) top.Append("なし");

            int latest = 0;
            foreach (Statute st in snap.Statutes) if (st.CreatedTurn > latest) latest = st.CreatedTurn;
            var law = new StringBuilder();
            foreach (Statute st in snap.Statutes)
            {
                if (st.CreatedTurn != latest) continue;
                if (law.Length > 0) law.Append("／");
                law.Append(st.RawText);
            }
            string lawText = law.Length == 0 ? "なし" : Clip(law.ToString(), MaxLawTextLength);

            string prompt = templates.Narrate
                .Replace("{turn}", Num(snap.Turn))
                .Replace("{indA}", Num(ZoneIndicator(snap, "industrial")))
                .Replace("{indB}", Num(ZoneIndicator(snap, "commercial")))
                .Replace("{indC}", Num(ZoneIndicator(snap, "residential")))
                .Replace("{top3}", top.ToString())
                .Replace("{lawText}", lawText);
            return new SlmRequest { Kind = SlmKinds.Narrate, Prompt = prompt, SystemPrompt = templates.System, State = snap };
        }

        public static SlmRequest ForInterpretation(string statuteText)
        {
            return ForInterpretation(statuteText, Templates);
        }

        public static SlmRequest ForInterpretation(string statuteText, SlmPromptTemplates templates)
        {
            string prompt = templates.Interpret.Replace("{lawText}", Clip(statuteText ?? "", MaxLawTextLength));
            return new SlmRequest { Kind = SlmKinds.Interpret, Prompt = prompt, SystemPrompt = templates.System, StatuteText = statuteText };
        }

        private static long ZoneIndicator(GameState s, string role)
        {
            foreach (ZoneState z in s.Zones) if (string.Equals(z.Role, role, System.StringComparison.Ordinal)) return z.Indicator;
            return 0;
        }

        /// <summary>At most `max` UTF-16 units, never cutting a surrogate pair in half.</summary>
        private static string Clip(string s, int max)
        {
            if (s.Length <= max) return s;
            int n = max;
            if (char.IsHighSurrogate(s[n - 1])) n--;
            return s.Substring(0, n);
        }

        internal static string Num(long v)
        {
            return v.ToString(CultureInfo.InvariantCulture);
        }
    }
}
