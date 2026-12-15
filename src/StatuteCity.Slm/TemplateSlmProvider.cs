using System.Text;
using System.Threading.Tasks;
using StatuteCity.Core;

namespace StatuteCity.Slm
{
    /// <summary>
    /// Deterministic stand-in for the model: it answers from templates and the keyword dictionary, instantly and without
    /// randomness. It is the mock used until an on-device model is plugged in and the guaranteed fallback when the
    /// model is slow, fails or answers outside the schema.
    /// </summary>
    public sealed class TemplateSlmProvider : ISlmProvider
    {
        private readonly Engine _engine;

        public TemplateSlmProvider(Engine engine)
        {
            _engine = engine;
        }

        public Task<Result<string>> GenerateAsync(SlmRequest request)
        {
            return Task.FromResult(Generate(request));
        }

        public Result<string> Generate(SlmRequest request)
        {
            if (request == null) return Result<string>.Fail(ErrorCodes.InvalidInput, "request is null");
            if (string.Equals(request.Kind, SlmKinds.Narrate, System.StringComparison.Ordinal))
            {
                if (request.State == null) return Result<string>.Fail(ErrorCodes.InvalidInput, "narration needs a state snapshot");
                return Result<string>.Ok(Narrate(request.State));
            }
            if (string.Equals(request.Kind, SlmKinds.Interpret, System.StringComparison.Ordinal))
            {
                if (request.StatuteText == null) return Result<string>.Fail(ErrorCodes.InvalidInput, "interpretation needs the statute text");
                return Interpret(request.StatuteText);
            }
            return Result<string>.Fail(ErrorCodes.InvalidInput, "unknown request kind " + request.Kind);
        }

        private string Narrate(GameState s)
        {
            var sb = new StringBuilder();
            sb.Append("第").Append(SlmPrompts.Num(s.Turn)).Append("ターン。");
            for (int i = 0; i < s.Zones.Length; i++)
            {
                if (i > 0) sb.Append("、");
                sb.Append(SlmPrompts.ZoneName(s.Zones[i].Role)).Append("地区は").Append(SlmPrompts.Num(s.Zones[i].Indicator));
            }
            sb.Append("。");
            var lead = SlmPrompts.LeadingAxes(s, 2);
            if (lead.Count == 0)
            {
                sb.Append("法はまだ都市を動かしていない。");
            }
            else
            {
                foreach (int a in lead)
                {
                    int w = s.W[a];
                    sb.Append(SlmPrompts.AxisName(a)).Append("は").Append(System.Math.Abs(w) >= 500 ? "大きく" : "わずかに").Append(w > 0 ? "上向き" : "下向き").Append("。");
                }
            }
            if (s.LoopholeCount > 0) sb.Append("抜け穴が").Append(SlmPrompts.Num(s.LoopholeCount)).Append("回開いた。");
            if (s.RunEnded && s.EndingId.HasValue) sb.Append("結末は「").Append(SlmPrompts.EndingName(_engine.Data, s.EndingId.Value)).Append("」。");
            return sb.ToString();
        }

        private Result<string> Interpret(string text)
        {
            var st = _engine.ParseStatute(text, 1, 1);
            if (!st.IsOk) return Result<string>.Fail(st.Error);
            Statute s = st.Value;
            var hint = s.Axis == Constants.NoAxis || s.Delta == 0
                ? new InterpretationHint { Axis = -1, Direction = "none" }
                : new InterpretationHint { Axis = s.Axis, Direction = s.Delta > 0 ? "up" : "down" };
            return Result<string>.Ok(SlmValidator.ToText(hint));
        }
    }
}
