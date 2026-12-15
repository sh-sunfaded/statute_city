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

        public static SlmRequest ForNarration(GameState state, CoreData data)
        {
            GameState snap = state.Clone();
            var sb = new StringBuilder();
            sb.Append("次の都市の様子を、一文か二文で描写してください。\n");
            sb.Append("ターン:").Append(Num(snap.Turn)).Append('\n');
            foreach (ZoneState z in snap.Zones) sb.Append(ZoneName(z.Role)).Append(':').Append(Num(z.Indicator)).Append('\n');
            foreach (int a in LeadingAxes(snap, 3)) sb.Append(AxisName(a)).Append(':').Append(Num(snap.W[a])).Append('\n');
            sb.Append("抜け穴:").Append(Num(snap.LoopholeCount)).Append('\n');
            if (snap.RunEnded && snap.EndingId.HasValue) sb.Append("結末:").Append(EndingName(data, snap.EndingId.Value)).Append('\n');
            return new SlmRequest { Kind = SlmKinds.Narrate, Prompt = sb.ToString(), State = snap };
        }

        public static SlmRequest ForInterpretation(string statuteText)
        {
            var sb = new StringBuilder();
            sb.Append("次の条文が動かす軸の番号(0〜15)と向き(up/down/none)を、JSONで答えてください。\n");
            sb.Append("条文:").Append(statuteText).Append('\n');
            return new SlmRequest { Kind = SlmKinds.Interpret, Prompt = sb.ToString(), StatuteText = statuteText };
        }

        internal static string Num(long v)
        {
            return v.ToString(CultureInfo.InvariantCulture);
        }
    }
}
