using StatuteCity.Core;

namespace StatuteCity.Slm
{
    /// <summary>
    /// Output checks. Anything outside the schema is rejected so that the caller falls back; nothing the model says
    /// is ever applied to game state directly.
    /// </summary>
    public static class SlmValidator
    {
        public const int MaxNarrationLength = 200;

        /// <summary>Narration: 1..200 chars after trimming, no control characters, no markup characters.</summary>
        public static Result<string> ValidateNarration(string text)
        {
            if (text == null) return Result<string>.Fail(ErrorCodes.InvalidInput, "narration is null");
            string t = text.Trim();
            if (t.Length == 0) return Result<string>.Fail(ErrorCodes.InvalidInput, "narration is empty");
            if (t.Length > MaxNarrationLength) return Result<string>.Fail(ErrorCodes.InvalidInput, "narration is longer than " + MaxNarrationLength + " chars");
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if (c < 0x20 || c == 0x7f || c == '<' || c == '>') return Result<string>.Fail(ErrorCodes.InvalidInput, "narration contains a control or markup character");
            }
            return Result<string>.Ok(t);
        }

        /// <summary>
        /// Interpretation hint: exactly {"axis":N,"direction":"up|down|none"} with N in -1..15, and axis -1 if and only
        /// if direction is "none". Returns the hint; use ToText for the canonical form.
        /// </summary>
        public static Result<InterpretationHint> ValidateHint(string text)
        {
            if (text == null) return Result<InterpretationHint>.Fail(ErrorCodes.InvalidInput, "hint is null");
            var p = JsonParser.Parse(text);
            if (!p.IsOk) return Result<InterpretationHint>.Fail(ErrorCodes.InvalidInput, "hint is not valid JSON");
            JsonValue o = p.Value;
            if (o.Kind != JsonKind.Object || o.Members.Count != 2) return Result<InterpretationHint>.Fail(ErrorCodes.InvalidInput, "hint must have exactly axis and direction");
            JsonValue axis = o.Get("axis");
            JsonValue dir = o.Get("direction");
            if (axis == null || axis.Kind != JsonKind.Integer || dir == null || dir.Kind != JsonKind.String)
            {
                return Result<InterpretationHint>.Fail(ErrorCodes.InvalidInput, "hint fields have the wrong types");
            }
            if (axis.IntValue < -1 || axis.IntValue >= Constants.AxisCount) return Result<InterpretationHint>.Fail(ErrorCodes.InvalidInput, "hint axis is out of range");
            string d = dir.StringValue;
            bool known = string.Equals(d, "up", System.StringComparison.Ordinal) || string.Equals(d, "down", System.StringComparison.Ordinal) || string.Equals(d, "none", System.StringComparison.Ordinal);
            if (!known) return Result<InterpretationHint>.Fail(ErrorCodes.InvalidInput, "hint direction is not up, down or none");
            if ((axis.IntValue == -1) != string.Equals(d, "none", System.StringComparison.Ordinal)) return Result<InterpretationHint>.Fail(ErrorCodes.InvalidInput, "hint axis and direction disagree");
            return Result<InterpretationHint>.Ok(new InterpretationHint { Axis = (int)axis.IntValue, Direction = d });
        }

        public static string ToText(InterpretationHint h)
        {
            return CanonicalJson.Write(new JsonObjectBuilder().Add("axis", h.Axis).Add("direction", h.Direction).Build());
        }

        /// <summary>Validates by kind and returns the text to keep (trimmed narration, canonical hint JSON).</summary>
        public static Result<string> Validate(string kind, string text)
        {
            if (string.Equals(kind, SlmKinds.Narrate, System.StringComparison.Ordinal)) return ValidateNarration(text);
            if (string.Equals(kind, SlmKinds.Interpret, System.StringComparison.Ordinal))
            {
                var h = ValidateHint(text);
                return h.IsOk ? Result<string>.Ok(ToText(h.Value)) : Result<string>.Fail(h.Error);
            }
            return Result<string>.Fail(ErrorCodes.InvalidInput, "unknown request kind " + kind);
        }
    }
}
