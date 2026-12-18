using System;
using System.Collections.Generic;
using StatuteCity.Core;

namespace StatuteCity.Testing
{
    /// <summary>
    /// Compares a canonical state (as returned by /state or StateSerializer.ToJsonValue) with a scenario's "expect" block.
    /// Shared by the in-process tests (S1) and the bridge batch check (S2) so both judge the same way.
    /// </summary>
    public static class ScenarioChecker
    {
        public static List<string> Check(JsonValue expect, JsonValue state)
        {
            var errors = new List<string>();
            if (expect == null || expect.Kind != JsonKind.Object)
            {
                errors.Add("scenario has no expect block");
                return errors;
            }
            if (state == null || state.Kind != JsonKind.Object)
            {
                errors.Add("no state");
                return errors;
            }
            bool medieval = state.Get("rulesetId") != null;
            foreach (var m in expect.Members)
            {
                switch (m.Key)
                {
                    case "turn":
                    case "runEnded":
                    case "endingId":
                    case "loopholeCount":
                    case "w":
                        Compare(errors, m.Key, m.Value, state.Get(m.Key));
                        break;
                    case "validCount":
                        Compare(errors, m.Key, m.Value, JsonValue.Int(ValidCount(state)));
                        break;
                    case "indicators":
                    case "strictness":
                        Compare(errors, m.Key, m.Value, ZoneField(state, m.Key == "indicators" ? "indicator" : "strictness"));
                        break;
                    case "stateHash":
                        if (medieval) continue; // raw-state hash is checked by BatchRunner against the bridge's stateHash
                        Compare(errors, m.Key, m.Value, JsonValue.Str(Hash(state)));
                        break;
                    case "rulesetId":
                    case "stateVersion":
                        Compare(errors, m.Key, m.Value, state.Get(m.Key));
                        break;
                    case "buildingCount":
                        Compare(errors, m.Key, m.Value, JsonValue.Int(ArrayCount(state.Get("buildings"))));
                        break;
                    case "districtCount":
                        Compare(errors, m.Key, m.Value, JsonValue.Int(ArrayCount(state.Get("districts"))));
                        break;
                    case "statutes":
                        CheckStatutes(errors, m.Value, state.Get("statutes"));
                        break;
                    default:
                        errors.Add("unknown expect field '" + m.Key + "'");
                        break;
                }
            }
            return errors;
        }

        private static int ArrayCount(JsonValue v)
        {
            return v != null && v.Kind == JsonKind.Array ? v.Items.Count : 0;
        }

        /// <summary>The given field of every zone, as an array in zone order.</summary>
        private static JsonValue ZoneField(JsonValue state, string field)
        {
            var items = new List<JsonValue>();
            JsonValue zones = state.Get("zones");
            if (zones != null && zones.Kind == JsonKind.Array)
            {
                foreach (var z in zones.Items) items.Add(z.Get(field) ?? JsonValue.Int(0));
            }
            return JsonValue.Arr(items);
        }

        public static string Hash(JsonValue state)
        {
            return StateSerializer.Sha256Hex(CanonicalJson.Write(state));
        }

        public static int ValidCount(JsonValue state)
        {
            int n = 0;
            JsonValue list = state.Get("statutes");
            if (list == null || list.Kind != JsonKind.Array) return 0;
            foreach (var s in list.Items)
            {
                JsonValue v = s.Get("isValid");
                if (v != null && v.Kind == JsonKind.Bool && v.BoolValue) n++;
            }
            return n;
        }

        private static void CheckStatutes(List<string> errors, JsonValue expected, JsonValue actualList)
        {
            if (actualList == null || actualList.Kind != JsonKind.Array)
            {
                errors.Add("state has no statutes array");
                return;
            }
            foreach (var m in expected.Members)
            {
                JsonValue found = null;
                foreach (var s in actualList.Items)
                {
                    JsonValue id = s.Get("id");
                    if (id != null && string.Equals(id.StringValue, m.Key, StringComparison.Ordinal)) found = s;
                }
                if (found == null)
                {
                    errors.Add("statute " + m.Key + " not found");
                    continue;
                }
                foreach (var f in m.Value.Members) Compare(errors, m.Key + "." + f.Key, f.Value, found.Get(f.Key));
            }
        }

        private static void Compare(List<string> errors, string what, JsonValue expected, JsonValue actual)
        {
            string e = CanonicalJson.Write(expected);
            string a = actual == null ? "(missing)" : CanonicalJson.Write(actual);
            if (!string.Equals(e, a, StringComparison.Ordinal)) errors.Add(what + ": expected " + e + ", got " + a);
        }
    }
}
