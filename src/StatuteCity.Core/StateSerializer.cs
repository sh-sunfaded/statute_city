using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace StatuteCity.Core
{
    /// <summary>
    /// Canonical JSON snapshot of GameState (spec 10, 11) and its SHA-256 state hash.
    /// string.GetHashCode is never used.
    /// </summary>
    public static class StateSerializer
    {
        public static JsonValue ToJsonValue(GameState s)
        {
            var w = new List<JsonValue>(s.W.Length);
            for (int i = 0; i < s.W.Length; i++) w.Add(JsonValue.Int(s.W[i]));

            var statutes = new List<JsonValue>(s.Statutes.Count);
            for (int i = 0; i < s.Statutes.Count; i++)
            {
                Statute t = s.Statutes[i];
                statutes.Add(new JsonObjectBuilder()
                    .Add("id", t.Id)
                    .Add("rawText", t.RawText)
                    .AddNullable("sunsetTurns", t.SunsetTurns)
                    .Add("hierarchy", t.Hierarchy)
                    .Add("ambiguity", t.Ambiguity)
                    .Add("nudge", t.Nudge)
                    .Add("isValid", t.IsValid)
                    .Add("createdTurn", t.CreatedTurn)
                    .Add("expiresTurn", t.ExpiresTurn)
                    .Add("axis", t.Axis)
                    .Add("delta", t.Delta)
                    .Add("keyword", t.Keyword)
                    .Add("invalidReason", t.InvalidReason)
                    .Add("invalidatedTurn", t.InvalidatedTurn)
                    .Build());
            }

            var zones = new List<JsonValue>(s.Zones.Length);
            for (int i = 0; i < s.Zones.Length; i++)
            {
                ZoneState z = s.Zones[i];
                zones.Add(new JsonObjectBuilder()
                    .Add("zoneId", z.ZoneId)
                    .Add("role", z.Role)
                    .Add("indicator", z.Indicator)
                    .Add("strictness", z.Strictness)
                    .Build());
            }

            var captured = new List<JsonValue>(s.Captured.Length);
            for (int i = 0; i < s.Captured.Length; i++) captured.Add(JsonValue.Bool(s.Captured[i]));

            return new JsonObjectBuilder()
                .Add("seed", s.Seed)
                .Add("turn", s.Turn)
                .Add("w", JsonValue.Arr(w))
                .Add("statutes", JsonValue.Arr(statutes))
                .Add("zones", JsonValue.Arr(zones))
                .Add("runEnded", s.RunEnded)
                .AddNullable("endingId", s.EndingId)
                .Add("loopholeCount", s.LoopholeCount)
                .Add("captured", JsonValue.Arr(captured))
                .Add("omnibusFired", s.OmnibusFired)
                .Build();
        }

        public static string ToCanonicalJson(GameState s)
        {
            return CanonicalJson.Write(ToJsonValue(s));
        }

        /// <summary>SHA-256 of the UTF-8 canonical JSON, lowercase hex.</summary>
        public static string Hash(GameState s)
        {
            return Sha256Hex(ToCanonicalJson(s));
        }

        public static string Sha256Hex(string text)
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);
            using (var sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(bytes);
                var sb = new StringBuilder(h.Length * 2);
                const string hex = "0123456789abcdef";
                for (int i = 0; i < h.Length; i++)
                {
                    sb.Append(hex[h[i] >> 4]);
                    sb.Append(hex[h[i] & 15]);
                }
                return sb.ToString();
            }
        }

        /// <summary>Restores a state from its canonical JSON (or any JSON with the same fields).</summary>
        public static Result<GameState> FromJson(string json)
        {
            var p = JsonParser.Parse(json);
            if (!p.IsOk) return Result<GameState>.Fail(p.Error);
            JsonValue o = p.Value;
            if (o.Kind != JsonKind.Object) return Result<GameState>.Fail(ErrorCodes.InvalidData, "state must be an object");
            var r = new FieldReader();
            var st = new GameState
            {
                Seed = (int)r.Long(o, "seed", int.MinValue, int.MaxValue),
                Turn = (int)r.Long(o, "turn", 0, int.MaxValue),
                RunEnded = r.Bool(o, "runEnded"),
                EndingId = r.NullableInt(o, "endingId"),
                LoopholeCount = (int)r.Long(o, "loopholeCount", 0, int.MaxValue),
                OmnibusFired = r.Bool(o, "omnibusFired"),
            };
            JsonValue captured = r.Array(o, "captured");
            st.Captured = new bool[Constants.AxisCount];
            if (captured != null)
            {
                if (captured.Items.Count != Constants.AxisCount) r.Fail("captured must have 16 values");
                for (int i = 0; i < captured.Items.Count && i < Constants.AxisCount; i++)
                {
                    JsonValue v = captured.Items[i];
                    if (v.Kind != JsonKind.Bool) r.Fail("captured value is not a boolean");
                    else st.Captured[i] = v.BoolValue;
                }
            }
            JsonValue w = r.Array(o, "w");
            if (w != null)
            {
                if (w.Items.Count != Constants.AxisCount) r.Fail("w must have 16 values");
                st.W = new int[Constants.AxisCount];
                for (int i = 0; i < w.Items.Count && i < Constants.AxisCount; i++)
                {
                    JsonValue v = w.Items[i];
                    if (v.Kind != JsonKind.Integer || v.IntValue < Constants.WeightMin || v.IntValue > Constants.WeightMax) r.Fail("w value out of range");
                    else st.W[i] = (int)v.IntValue;
                }
            }
            JsonValue statutes = r.Array(o, "statutes");
            st.Statutes = new List<Statute>();
            if (statutes != null)
            {
                for (int i = 0; i < statutes.Items.Count; i++)
                {
                    JsonValue t = statutes.Items[i];
                    st.Statutes.Add(new Statute
                    {
                        Id = r.Str(t, "id"),
                        RawText = r.Str(t, "rawText"),
                        SunsetTurns = r.NullableInt(t, "sunsetTurns"),
                        Hierarchy = (int)r.Long(t, "hierarchy", Constants.HierarchyMin, Constants.HierarchyMax),
                        Ambiguity = (int)r.Long(t, "ambiguity", Constants.AmbiguityMin, Constants.AmbiguityMax),
                        Nudge = (int)r.Long(t, "nudge", NudgeKinds.None, NudgeKinds.NudgePlusExplanation),
                        IsValid = r.Bool(t, "isValid"),
                        CreatedTurn = (int)r.Long(t, "createdTurn", 0, int.MaxValue),
                        ExpiresTurn = (int)r.Long(t, "expiresTurn", 0, int.MaxValue),
                        Axis = (int)r.Long(t, "axis", Constants.NoAxis, Constants.AxisCount - 1),
                        Delta = (int)r.Long(t, "delta", int.MinValue, int.MaxValue),
                        Keyword = r.NullableStr(t, "keyword"),
                        InvalidReason = (int)r.Long(t, "invalidReason", InvalidReasons.None, InvalidReasons.Preempted),
                        InvalidatedTurn = (int)r.Long(t, "invalidatedTurn", 0, int.MaxValue),
                    });
                }
            }
            JsonValue zones = r.Array(o, "zones");
            if (zones != null)
            {
                if (zones.Items.Count != Constants.ZoneCount) r.Fail("zones must have 3 entries");
                st.Zones = new ZoneState[zones.Items.Count];
                for (int i = 0; i < zones.Items.Count; i++)
                {
                    JsonValue z = zones.Items[i];
                    st.Zones[i] = new ZoneState
                    {
                        ZoneId = (int)r.Long(z, "zoneId", 0, Constants.ZoneCount - 1),
                        Role = r.Str(z, "role"),
                        Indicator = r.Long(z, "indicator", 0, long.MaxValue),
                        Strictness = (int)r.Long(z, "strictness", 0, int.MaxValue),
                    };
                }
            }
            if (r.Error != null) return Result<GameState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
            if (st.RunEnded && !st.EndingId.HasValue) return Result<GameState>.Fail(ErrorCodes.InvalidData, "state: runEnded without endingId");
            return Result<GameState>.Ok(st);
        }

        private sealed class FieldReader
        {
            public string Error;

            public void Fail(string m)
            {
                if (Error == null) Error = m;
            }

            private JsonValue Field(JsonValue o, string key)
            {
                JsonValue v = o == null ? null : o.Get(key);
                if (v == null) Fail("missing field '" + key + "'");
                return v;
            }

            public long Long(JsonValue o, string key, long min, long max)
            {
                JsonValue v = Field(o, key);
                if (v == null) return 0;
                if (v.Kind != JsonKind.Integer || v.IntValue < min || v.IntValue > max)
                {
                    Fail("field '" + key + "' is not an integer in range");
                    return 0;
                }
                return v.IntValue;
            }

            public int? NullableInt(JsonValue o, string key)
            {
                JsonValue v = Field(o, key);
                if (v == null || v.Kind == JsonKind.Null) return null;
                if (v.Kind != JsonKind.Integer || v.IntValue < int.MinValue || v.IntValue > int.MaxValue)
                {
                    Fail("field '" + key + "' is not an integer");
                    return null;
                }
                return (int)v.IntValue;
            }

            public bool Bool(JsonValue o, string key)
            {
                JsonValue v = Field(o, key);
                if (v == null) return false;
                if (v.Kind != JsonKind.Bool)
                {
                    Fail("field '" + key + "' is not a boolean");
                    return false;
                }
                return v.BoolValue;
            }

            public string Str(JsonValue o, string key)
            {
                JsonValue v = Field(o, key);
                if (v == null) return null;
                if (v.Kind != JsonKind.String)
                {
                    Fail("field '" + key + "' is not a string");
                    return null;
                }
                return v.StringValue;
            }

            public string NullableStr(JsonValue o, string key)
            {
                JsonValue v = Field(o, key);
                if (v == null || v.Kind == JsonKind.Null) return null;
                if (v.Kind != JsonKind.String)
                {
                    Fail("field '" + key + "' is not a string");
                    return null;
                }
                return v.StringValue;
            }

            public JsonValue Array(JsonValue o, string key)
            {
                JsonValue v = Field(o, key);
                if (v == null) return null;
                if (v.Kind != JsonKind.Array)
                {
                    Fail("field '" + key + "' is not an array");
                    return null;
                }
                return v;
            }
        }
    }
}
