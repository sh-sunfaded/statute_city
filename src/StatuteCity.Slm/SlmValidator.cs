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
            if (CodePointCount(t) > MaxNarrationLength) return Result<string>.Fail(ErrorCodes.InvalidInput, "narration is longer than " + MaxNarrationLength + " characters");
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                // C0 controls, DEL and C1 controls, plus the two markup characters. No normalization: the text is for display.
                if (c < 0x20 || (c >= 0x7f && c <= 0x9f) || c == '<' || c == '>') return Result<string>.Fail(ErrorCodes.InvalidInput, "narration contains a control or markup character");
            }
            return Result<string>.Ok(t);
        }

        /// <summary>Number of Unicode code points: a surrogate pair counts as one character (W2 spec 2.4).</summary>
        public static int CodePointCount(string s)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) i++;
                n++;
            }
            return n;
        }

        /// <summary>The hint that means "this statute moves nothing".</summary>
        public static InterpretationHint NeutralHint()
        {
            return new InterpretationHint { Axis = -1, Direction = "none" };
        }

        /// <summary>
        /// Interpretation hint: a JSON object whose axis is an integer in -1..15 and whose direction is "up", "down" or "none",
        /// with axis -1 if and only if direction is "none". Further keys are tolerated and dropped (W2 spec 2.4).
        /// Returns the hint; use ToText for the canonical form.
        /// </summary>
        public static Result<InterpretationHint> ValidateHint(string text)
        {
            if (text == null) return Result<InterpretationHint>.Fail(ErrorCodes.InvalidInput, "hint is null");
            var p = JsonParser.Parse(text);
            if (!p.IsOk) return Result<InterpretationHint>.Fail(ErrorCodes.InvalidInput, "hint is not valid JSON");
            JsonValue o = p.Value;
            if (o.Kind != JsonKind.Object) return Result<InterpretationHint>.Fail(ErrorCodes.InvalidInput, "hint must be a JSON object");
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
