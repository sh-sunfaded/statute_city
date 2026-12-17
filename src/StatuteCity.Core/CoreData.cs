using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace StatuteCity.Core
{
    public sealed class ZoneConfig
    {
        public int ZoneId;
        public string Role;
        public int Axis;            // axis whose signed weight drives the map distortion of this zone
        public long BaseIndicator;
        public long Jitter;         // initial indicator = base + uniform[-jitter, +jitter] from the seeded PRNG
    }

    /// <summary>Tunable values (balance.json). All fixed-point integers.</summary>
    public sealed class Balance
    {
        public int EndThreshold;
        public int TurnLimit;
        public int LawLimit;
        public int LawRearm;
        public int MapCoefficient;
        public int EventCoefficient;
        public int RuleCoefficient;         // rule distortion (W2 spec 3.1)
        public int EconomicCoefficient;     // economic distortion (W2 spec 3.2)
        public int StrictnessInitial;       // interpretation strictness indicator at reset
        public int StrictnessMax;
        public int StrictAbove;             // strictness above this reads as "strict"
        public int LaxBelow;                // strictness below this reads as "lax"
        public int FiscalAxis;              // axis whose weight scales the economic distortion
        public int FiscalHigh;              // fiscal weight at or above which the effect is multiplied by FiscalHighMul
        public int FiscalLow;               // fiscal weight at or below which the effect is multiplied by FiscalLowMul
        public int FiscalHighMul;           // per SCALE
        public int FiscalLowMul;            // per SCALE
        // W2 meta attributes (spec 4). Multipliers are per SCALE.
        public int NudgeDeltaMul;           // delta multiplier of a nudge statute (0.8)
        public int NudgeCostMul;            // compliance cost multiplier of a nudge statute (0.5)
        public int ComplianceCost;          // fixed compliance cost per valid statute (rate, 50 = 5%)
        public int ComplianceSmallIndicator;// zones with a smaller indicator pay SmallMul times the cost
        public int ComplianceSmallMul;      // 2.0
        public int CaptureThreshold;        // valid statutes on one axis that fix the axis
        public int CaptureRelease;          // fewer valid statutes than this release a fixed axis
        public int CaptureDeltaMul;         // delta multiplier on a fixed axis (1.5)
        public int CaptureDecay;            // decay factor on a fixed axis (1080); the normal one is Constants.Gamma
        public int OmnibusTurn;             // the codification event is judged once, when this turn is processed
        public int OmnibusMinValid;         // valid statutes needed for it to fire
        public int OmnibusCostMul;          // compliance cost multiplier afterwards (0.7)
        public int OmnibusAxisShift;        // weight change of the hidden-cover-risk axis (-100)
        public int[] OmnibusAxes;           // regulatory axes the risk may hit
        public int ZoneRateLimit;       // X: per-application change-rate cap (1000 = 100%)
        public int EventExcessUnit;     // weight-equivalent added per excess statute in the event distortion
        public ZoneConfig[] Zones;
    }

    public sealed class KeywordEntry
    {
        public string Keyword;      // NFKC-normalized at load time
        public int Axis;
        public int Delta;
        public int Priority;
    }

    public sealed class EndingReference
    {
        public int Id;
        public string Name;
        public int[] Point;         // length 16, fixed-point
    }

    public sealed class EndingCondition
    {
        public string Metric;       // see EndingMetrics
        public int Axis;            // only for metric "w"
        public string Op;           // ">=" or "<="
        public long Value;
    }

    public sealed class HiddenEnding
    {
        public int Id;
        public string Name;
        public EndingCondition[] All;   // AND of all conditions
    }

    public static class EndingMetrics
    {
        public const string W = "w";
        public const string LoopholeCount = "loopholeCount";
        public const string ValidCount = "validCount";
        public const string StatuteCount = "statuteCount";
        public const string PreemptedCount = "preemptedCount";
        public const string ExpiredCount = "expiredCount";
        public const string MaxAmbiguity = "maxAmbiguity";
        public const string MaxAbsW = "maxAbsW";
        public const string AvgValidAmbiguity = "avgValidAmbiguity";
        public const string Turn = "turn";

        internal static bool IsKnown(string m)
        {
            return string.Equals(m, W, StringComparison.Ordinal)
                || string.Equals(m, LoopholeCount, StringComparison.Ordinal)
                || string.Equals(m, ValidCount, StringComparison.Ordinal)
                || string.Equals(m, StatuteCount, StringComparison.Ordinal)
                || string.Equals(m, PreemptedCount, StringComparison.Ordinal)
                || string.Equals(m, ExpiredCount, StringComparison.Ordinal)
                || string.Equals(m, MaxAmbiguity, StringComparison.Ordinal)
                || string.Equals(m, MaxAbsW, StringComparison.Ordinal)
                || string.Equals(m, AvgValidAmbiguity, StringComparison.Ordinal)
                || string.Equals(m, Turn, StringComparison.Ordinal);
        }
    }

    public sealed class EndingTable
    {
        public EndingReference[] References;   // sorted by Id
        public HiddenEnding[] Hidden;           // sorted by Id
    }

    /// <summary>All data the engine needs. Immutable after loading.</summary>
    public sealed class CoreData
    {
        public Balance Balance;
        public KeywordEntry[] Keywords;         // sorted by Keyword (ordinal)
        public EndingTable Endings;

        public const string BalanceResource = "StatuteCity.Data.balance.json";
        public const string KeywordsResource = "StatuteCity.Data.keywords.json";
        public const string EndingsResource = "StatuteCity.Data.endings.json";

        /// <summary>Loads the data files embedded into the assembly at build time.</summary>
        public static Result<CoreData> LoadEmbedded()
        {
            var b = ReadResource(BalanceResource);
            if (!b.IsOk) return Result<CoreData>.Fail(b.Error);
            var k = ReadResource(KeywordsResource);
            if (!k.IsOk) return Result<CoreData>.Fail(k.Error);
            var e = ReadResource(EndingsResource);
            if (!e.IsOk) return Result<CoreData>.Fail(e.Error);
            return FromJson(b.Value, k.Value, e.Value);
        }

        public static Result<string> ReadResource(string name)
        {
            try
            {
                Assembly asm = typeof(CoreData).Assembly;
                using (Stream s = asm.GetManifestResourceStream(name))
                {
                    if (s == null) return Result<string>.Fail(ErrorCodes.InvalidData, "missing embedded resource " + name);
                    using (var r = new StreamReader(s, new UTF8Encoding(false), true))
                    {
                        return Result<string>.Ok(r.ReadToEnd());
                    }
                }
            }
            catch (Exception ex)
            {
                return Result<string>.Fail(ErrorCodes.Internal, "failed to read resource " + name + ": " + ex.Message);
            }
        }

        public static Result<CoreData> FromJson(string balanceJson, string keywordsJson, string endingsJson)
        {
            var b = ParseBalance(balanceJson);
            if (!b.IsOk) return Result<CoreData>.Fail(b.Error);
            var k = ParseKeywords(keywordsJson);
            if (!k.IsOk) return Result<CoreData>.Fail(k.Error);
            var e = ParseEndings(endingsJson, b.Value);
            if (!e.IsOk) return Result<CoreData>.Fail(e.Error);
            return Result<CoreData>.Ok(new CoreData { Balance = b.Value, Keywords = k.Value, Endings = e.Value });
        }

        // ---- balance.json ----

        public static Result<Balance> ParseBalance(string json)
        {
            var p = JsonParser.Parse(json);
            if (!p.IsOk) return Result<Balance>.Fail(ErrorCodes.InvalidData, "balance.json: " + p.Error.Message);
            JsonValue root = p.Value;
            var r = new Reader("balance.json");
            var bal = new Balance
            {
                EndThreshold = r.Int(root, "endThreshold", 1, Constants.WeightMax),
                TurnLimit = r.Int(root, "turnLimit", 1, 10000),
                LawLimit = r.Int(root, "lawLimit", 0, 100000),
                LawRearm = r.Int(root, "lawRearm", 1, 100000),
                ZoneRateLimit = r.Int(root, "zoneRateLimit", 0, Constants.Scale),
                EventExcessUnit = r.Int(root, "eventExcessUnit", 0, Constants.WeightMax),
            };
            JsonValue dist = r.Obj(root, "distortion");
            if (dist != null)
            {
                bal.MapCoefficient = r.Int(dist, "map", 0, 100000);
                bal.EventCoefficient = r.Int(dist, "event", 0, 100000);
                bal.RuleCoefficient = r.Int(dist, "rule", 0, 100000);
                bal.EconomicCoefficient = r.Int(dist, "economic", 0, 100000);
            }
            JsonValue rs = r.Obj(root, "ruleStrictness");
            if (rs != null)
            {
                bal.StrictnessInitial = r.Int(rs, "initial", 0, 100000);
                bal.StrictnessMax = r.Int(rs, "max", 1, 100000);
                bal.StrictAbove = r.Int(rs, "strictAbove", 0, 100000);
                bal.LaxBelow = r.Int(rs, "laxBelow", 0, 100000);
                if (r.Error == null && (bal.StrictnessInitial > bal.StrictnessMax || bal.LaxBelow > bal.StrictAbove || bal.StrictAbove > bal.StrictnessMax))
                {
                    r.Fail("ruleStrictness must satisfy initial <= max, laxBelow <= strictAbove <= max");
                }
            }
            JsonValue meta = r.Obj(root, "meta");
            if (meta != null)
            {
                bal.NudgeDeltaMul = r.Int(meta, "nudgeDeltaMul", 0, 100000);
                bal.NudgeCostMul = r.Int(meta, "nudgeCostMul", 0, 100000);
                bal.ComplianceCost = r.Int(meta, "complianceCost", 0, 100000);
                bal.ComplianceSmallIndicator = r.Int(meta, "complianceSmallIndicator", 0, 1000000000);
                bal.ComplianceSmallMul = r.Int(meta, "complianceSmallMul", 0, 100000);
                bal.CaptureThreshold = r.Int(meta, "captureThreshold", 1, 100000);
                bal.CaptureRelease = r.Int(meta, "captureRelease", 0, 100000);
                bal.CaptureDeltaMul = r.Int(meta, "captureDeltaMul", 0, 100000);
                bal.CaptureDecay = r.Int(meta, "captureDecay", 0, 100000);
                bal.OmnibusTurn = r.Int(meta, "omnibusTurn", 1, 10000);
                bal.OmnibusMinValid = r.Int(meta, "omnibusMinValid", 0, 100000);
                bal.OmnibusCostMul = r.Int(meta, "omnibusCostMul", 0, 100000);
                bal.OmnibusAxisShift = r.Int(meta, "omnibusAxisShift", 0, Constants.WeightMax);
                JsonValue axes = r.Arr(meta, "omnibusAxes");
                if (axes != null)
                {
                    if (axes.Items.Count == 0) r.Fail("meta.omnibusAxes must not be empty");
                    bal.OmnibusAxes = new int[axes.Items.Count];
                    for (int i = 0; i < axes.Items.Count; i++)
                    {
                        JsonValue v = axes.Items[i];
                        if (v.Kind != JsonKind.Integer || v.IntValue < 0 || v.IntValue >= Constants.AxisCount) r.Fail("meta.omnibusAxes has an invalid axis");
                        else bal.OmnibusAxes[i] = (int)v.IntValue;
                    }
                }
                if (r.Error == null && bal.CaptureRelease > bal.CaptureThreshold) r.Fail("meta.captureRelease must not exceed captureThreshold");
            }
            JsonValue eco = r.Obj(root, "economic");
            if (eco != null)
            {
                bal.FiscalAxis = r.Int(eco, "fiscalAxis", 0, Constants.AxisCount - 1);
                bal.FiscalHigh = r.Int(eco, "fiscalHigh", Constants.WeightMin, Constants.WeightMax);
                bal.FiscalLow = r.Int(eco, "fiscalLow", Constants.WeightMin, Constants.WeightMax);
                bal.FiscalHighMul = r.Int(eco, "fiscalHighMul", 0, 100000);
                bal.FiscalLowMul = r.Int(eco, "fiscalLowMul", 0, 100000);
            }
            JsonValue zones = r.Arr(root, "zones");
            if (zones != null)
            {
                if (zones.Items.Count != Constants.ZoneCount) r.Fail("zones must have exactly " + Constants.ZoneCount + " entries");
                bal.Zones = new ZoneConfig[zones.Items.Count];
                for (int i = 0; i < zones.Items.Count; i++)
                {
                    JsonValue z = zones.Items[i];
                    bal.Zones[i] = new ZoneConfig
                    {
                        ZoneId = r.Int(z, "zoneId", 0, Constants.ZoneCount - 1),
                        Role = r.Str(z, "role"),
                        Axis = r.Int(z, "axis", 0, Constants.AxisCount - 1),
                        BaseIndicator = r.Long(z, "indicator", 0, 1000000000L),
                        Jitter = r.Long(z, "jitter", 0, 1000000L),
                    };
                    if (bal.Zones[i].ZoneId != i) r.Fail("zones must be ordered by zoneId starting at 0");
                }
            }
            if (r.Error != null) return Result<Balance>.Fail(ErrorCodes.InvalidData, r.Error);
            return Result<Balance>.Ok(bal);
        }

        // ---- keywords.json ----

        public static Result<KeywordEntry[]> ParseKeywords(string json)
        {
            var p = JsonParser.Parse(json);
            if (!p.IsOk) return Result<KeywordEntry[]>.Fail(ErrorCodes.InvalidData, "keywords.json: " + p.Error.Message);
            var r = new Reader("keywords.json");
            JsonValue arr = r.Arr(p.Value, "keywords");
            if (r.Error != null) return Result<KeywordEntry[]>.Fail(ErrorCodes.InvalidData, r.Error);
            var list = new List<KeywordEntry>(arr.Items.Count);
            for (int i = 0; i < arr.Items.Count; i++)
            {
                JsonValue o = arr.Items[i];
                string kw = r.Str(o, "keyword");
                int axis = r.Int(o, "axis", 0, Constants.AxisCount - 1);
                int delta = r.Int(o, "delta", -1000000, 1000000);
                int prio = r.Int(o, "priority", -1000000, 1000000);
                if (r.Error != null) return Result<KeywordEntry[]>.Fail(ErrorCodes.InvalidData, r.Error);
                var n = TextNormalizer.Nfkc(kw);
                if (!n.IsOk) return Result<KeywordEntry[]>.Fail(n.Error);
                if (n.Value.Length == 0) return Result<KeywordEntry[]>.Fail(ErrorCodes.InvalidData, "keywords.json: empty keyword at index " + i);
                list.Add(new KeywordEntry { Keyword = n.Value, Axis = axis, Delta = delta, Priority = prio });
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Keyword, b.Keyword));
            for (int i = 1; i < list.Count; i++)
            {
                if (string.Equals(list[i - 1].Keyword, list[i].Keyword, StringComparison.Ordinal))
                {
                    return Result<KeywordEntry[]>.Fail(ErrorCodes.InvalidData, "keywords.json: duplicate keyword '" + list[i].Keyword + "' (after NFKC)");
                }
            }
            return Result<KeywordEntry[]>.Ok(list.ToArray());
        }

        // ---- endings.json ----

        public static Result<EndingTable> ParseEndings(string json, Balance balance)
        {
            var p = JsonParser.Parse(json);
            if (!p.IsOk) return Result<EndingTable>.Fail(ErrorCodes.InvalidData, "endings.json: " + p.Error.Message);
            var r = new Reader("endings.json");
            JsonValue refs = r.Arr(p.Value, "references");
            JsonValue hidden = r.Arr(p.Value, "hidden");
            if (r.Error != null) return Result<EndingTable>.Fail(ErrorCodes.InvalidData, r.Error);
            if (refs.Items.Count == 0) return Result<EndingTable>.Fail(ErrorCodes.InvalidData, "endings.json: at least one reference point is required");

            var ids = new List<int>();
            var refList = new List<EndingReference>();
            for (int i = 0; i < refs.Items.Count; i++)
            {
                JsonValue o = refs.Items[i];
                var e = new EndingReference { Id = r.Int(o, "id", 0, int.MaxValue), Name = r.Str(o, "name") };
                JsonValue pt = r.Arr(o, "point");
                if (r.Error != null) return Result<EndingTable>.Fail(ErrorCodes.InvalidData, r.Error);
                if (pt.Items.Count != Constants.AxisCount) return Result<EndingTable>.Fail(ErrorCodes.InvalidData, "endings.json: point of id " + e.Id + " must have 16 values");
                e.Point = new int[Constants.AxisCount];
                for (int a = 0; a < Constants.AxisCount; a++)
                {
                    JsonValue v = pt.Items[a];
                    if (v.Kind != JsonKind.Integer || v.IntValue < Constants.WeightMin || v.IntValue > Constants.WeightMax)
                    {
                        return Result<EndingTable>.Fail(ErrorCodes.InvalidData, "endings.json: point of id " + e.Id + " has an out-of-range value");
                    }
                    e.Point[a] = (int)v.IntValue;
                }
                ids.Add(e.Id);
                refList.Add(e);
            }

            var hidList = new List<HiddenEnding>();
            for (int i = 0; i < hidden.Items.Count; i++)
            {
                JsonValue o = hidden.Items[i];
                var h = new HiddenEnding { Id = r.Int(o, "id", 0, int.MaxValue), Name = r.Str(o, "name") };
                JsonValue all = r.Arr(o, "all");
                if (r.Error != null) return Result<EndingTable>.Fail(ErrorCodes.InvalidData, r.Error);
                if (all.Items.Count == 0) return Result<EndingTable>.Fail(ErrorCodes.InvalidData, "endings.json: hidden ending " + h.Id + " has no conditions");
                h.All = new EndingCondition[all.Items.Count];
                for (int c = 0; c < all.Items.Count; c++)
                {
                    JsonValue co = all.Items[c];
                    var cond = new EndingCondition
                    {
                        Metric = r.Str(co, "metric"),
                        Op = r.Str(co, "op"),
                        Value = r.Long(co, "value", long.MinValue + 1, long.MaxValue),
                        Axis = -1,
                    };
                    if (r.Error != null) return Result<EndingTable>.Fail(ErrorCodes.InvalidData, r.Error);
                    if (!EndingMetrics.IsKnown(cond.Metric)) return Result<EndingTable>.Fail(ErrorCodes.InvalidData, "endings.json: unknown metric '" + cond.Metric + "'");
                    if (!string.Equals(cond.Op, ">=", StringComparison.Ordinal) && !string.Equals(cond.Op, "<=", StringComparison.Ordinal))
                    {
                        return Result<EndingTable>.Fail(ErrorCodes.InvalidData, "endings.json: op must be '>=' or '<='");
                    }
                    if (string.Equals(cond.Metric, EndingMetrics.W, StringComparison.Ordinal))
                    {
                        cond.Axis = r.Int(co, "axis", 0, Constants.AxisCount - 1);
                        if (r.Error != null) return Result<EndingTable>.Fail(ErrorCodes.InvalidData, r.Error);
                        // Spec 9 / duet L2: AND thresholds on weights must stay below the end threshold, or they are unreachable.
                        long absValue = cond.Value < 0 ? -cond.Value : cond.Value;
                        if (absValue >= balance.EndThreshold)
                        {
                            return Result<EndingTable>.Fail(ErrorCodes.InvalidData, "endings.json: hidden ending " + h.Id + " has a weight threshold >= endThreshold");
                        }
                    }
                    h.All[c] = cond;
                }
                ids.Add(h.Id);
                hidList.Add(h);
            }

            ids.Sort();
            for (int i = 1; i < ids.Count; i++)
            {
                if (ids[i - 1] == ids[i]) return Result<EndingTable>.Fail(ErrorCodes.InvalidData, "endings.json: duplicate id " + ids[i]);
            }
            refList.Sort((a, b) => a.Id.CompareTo(b.Id));
            hidList.Sort((a, b) => a.Id.CompareTo(b.Id));
            return Result<EndingTable>.Ok(new EndingTable { References = refList.ToArray(), Hidden = hidList.ToArray() });
        }

        /// <summary>Field reader that records the first error instead of throwing.</summary>
        private sealed class Reader
        {
            private readonly string _file;
            public string Error;

            public Reader(string file)
            {
                _file = file;
            }

            public void Fail(string message)
            {
                if (Error == null) Error = _file + ": " + message;
            }

            public long Long(JsonValue obj, string key, long min, long max)
            {
                if (Error != null) return 0;
                JsonValue v = obj == null ? null : obj.Get(key);
                if (v == null || v.Kind != JsonKind.Integer)
                {
                    Fail("missing or non-integer field '" + key + "'");
                    return 0;
                }
                if (v.IntValue < min || v.IntValue > max)
                {
                    Fail("field '" + key + "' out of range");
                    return 0;
                }
                return v.IntValue;
            }

            public int Int(JsonValue obj, string key, int min, int max)
            {
                return (int)Long(obj, key, min, max);
            }

            public string Str(JsonValue obj, string key)
            {
                if (Error != null) return null;
                JsonValue v = obj == null ? null : obj.Get(key);
                if (v == null || v.Kind != JsonKind.String)
                {
                    Fail("missing or non-string field '" + key + "'");
                    return null;
                }
                return v.StringValue;
            }

            public JsonValue Arr(JsonValue obj, string key)
            {
                if (Error != null) return null;
                JsonValue v = obj == null ? null : obj.Get(key);
                if (v == null || v.Kind != JsonKind.Array)
                {
                    Fail("missing or non-array field '" + key + "'");
                    return null;
                }
                return v;
            }

            public JsonValue Obj(JsonValue obj, string key)
            {
                if (Error != null) return null;
                JsonValue v = obj == null ? null : obj.Get(key);
                if (v == null || v.Kind != JsonKind.Object)
                {
                    Fail("missing or non-object field '" + key + "'");
                    return null;
                }
                return v;
            }
        }
    }
}
