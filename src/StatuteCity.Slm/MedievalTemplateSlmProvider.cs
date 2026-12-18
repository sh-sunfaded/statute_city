using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using StatuteCity.Core;

namespace StatuteCity.Slm
{
    /// <summary>
    /// Deterministic medieval fallback. It never requires a legacy Engine/GameState: narration uses only the allowlisted
    /// public StateJson and interpretation maps a statute through the medieval keyword dictionary.
    /// </summary>
    public sealed class MedievalTemplateSlmProvider : ISlmProvider
    {
        private readonly MedievalCoreData _data;

        public MedievalTemplateSlmProvider(MedievalCoreData data)
        {
            _data = data;
        }

        public Task<Result<string>> GenerateAsync(SlmRequest request)
        {
            return Task.FromResult(Generate(request));
        }

        public Result<string> Generate(SlmRequest request)
        {
            if (request == null) return Result<string>.Fail(ErrorCodes.InvalidInput, "request is null");
            if (!request.IsMedieval || !string.Equals(request.RulesetId, MedievalConstants.RulesetId, System.StringComparison.Ordinal))
                return Result<string>.Fail(ErrorCodes.InvalidInput, "medieval template needs the medieval ruleset request");
            if (string.Equals(request.Kind, SlmKinds.Narrate, System.StringComparison.Ordinal))
            {
                if (string.IsNullOrEmpty(request.StateJson)) return Result<string>.Fail(ErrorCodes.InvalidInput, "medieval narration needs public stateJson");
                return Narrate(request);
            }
            if (string.Equals(request.Kind, SlmKinds.Interpret, System.StringComparison.Ordinal))
            {
                if (request.StatuteText == null) return Result<string>.Fail(ErrorCodes.InvalidInput, "interpretation needs the statute text");
                if (_data == null) return Result<string>.Fail(ErrorCodes.InvalidData, "medieval core data is null");
                var parsed = MedievalStatuteParser.ParseStatute(request.StatuteText, 1, 1, _data);
                if (!parsed.IsOk) return Result<string>.Fail(parsed.Error);
                Statute s = parsed.Value;
                var hint = s.Axis == MedievalConstants.NoAxis || s.Delta == 0
                    ? new InterpretationHint { Axis = -1, Direction = "none" }
                    : new InterpretationHint { Axis = s.Axis, Direction = s.Delta > 0 ? "up" : "down" };
                return Result<string>.Ok(SlmValidator.ToText(hint));
            }
            return Result<string>.Fail(ErrorCodes.InvalidInput, "unknown request kind " + request.Kind);
        }

        private Result<string> Narrate(SlmRequest request)
        {
            var p = JsonParser.Parse(request.StateJson);
            if (!p.IsOk) return Result<string>.Fail(ErrorCodes.InvalidData, "public stateJson is invalid");
            JsonValue o = p.Value;
            int turn = IntOf(o.Get("turn"));
            int buildingCount = CountOf(o.Get("buildings"));
            int districtCount = CountOf(o.Get("districts"));
            int repairCount = CountOf(o.Get("repairs"));
            int fire = 0, flood = 0;
            JsonValue disasters = o.Get("disasters");
            if (disasters != null && disasters.Kind == JsonKind.Array)
            {
                foreach (JsonValue d in disasters.Items)
                {
                    JsonValue k = d.Get("kind");
                    if (k != null && k.Kind == JsonKind.String && k.StringValue == "fire") fire++;
                    else if (k != null && k.Kind == JsonKind.String && k.StringValue == "flood") flood++;
                }
            }
            var sb = new StringBuilder();
            sb.Append("第").Append(turn.ToString(CultureInfo.InvariantCulture)).Append("ターン。");
            sb.Append("地区").Append(districtCount.ToString(CultureInfo.InvariantCulture))
                .Append("、建物").Append(buildingCount.ToString(CultureInfo.InvariantCulture)).Append("棟。");
            sb.Append("確定した火災").Append(fire.ToString(CultureInfo.InvariantCulture))
                .Append("件、洪水").Append(flood.ToString(CultureInfo.InvariantCulture))
                .Append("件、修繕").Append(repairCount.ToString(CultureInfo.InvariantCulture)).Append("件。");
            JsonValue ended = o.Get("runEnded");
            JsonValue ending = o.Get("endingId");
            if (ended != null && ended.Kind == JsonKind.Bool && ended.BoolValue && ending != null && ending.Kind == JsonKind.Integer)
            {
                sb.Append("結末は「").Append(EndingName((int)ending.IntValue)).Append("」。");
            }
            else
            {
                sb.Append("法と暮らしの記録は続いている。");
            }
            return Result<string>.Ok(sb.ToString());
        }

        private string EndingName(int id)
        {
            if (_data != null && _data.Endings != null)
            {
                foreach (var r in _data.Endings.References) if (r.Id == id) return r.Name;
                foreach (var h in _data.Endings.Hidden) if (h.Id == id) return h.Name;
            }
            return "不明";
        }

        private static int IntOf(JsonValue v)
        {
            return v != null && v.Kind == JsonKind.Integer ? (int)v.IntValue : 0;
        }

        private static int CountOf(JsonValue v)
        {
            return v != null && v.Kind == JsonKind.Array ? v.Items.Count : 0;
        }
    }
}
