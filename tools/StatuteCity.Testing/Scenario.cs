using System;
using System.Collections.Generic;
using StatuteCity.Core;

namespace StatuteCity.Testing
{
    /// <summary>A batch scenario (tests/batch/*.json): seed, turns of statutes and expected values.</summary>
    public sealed class Scenario
    {
        public string Name;
        public int Seed;
        public List<List<string>> Turns = new List<List<string>>();
        public JsonValue Expect;
        public bool SeparateProcess;
        /// <summary>Optional explicit ruleset id. Absent keeps the legacy 3-zone default.</summary>
        public string RulesetId;
        /// <summary>State version paired with RulesetId (2 for medieval-city-v1).</summary>
        public int StateVersion;

        public bool IsMedieval
        {
            get { return !string.IsNullOrEmpty(RulesetId); }
        }

        public static Result<Scenario> Parse(string json)
        {
            var p = JsonParser.Parse(json);
            if (!p.IsOk) return Result<Scenario>.Fail(p.Error);
            JsonValue o = p.Value;
            var sc = new Scenario();
            JsonValue name = o.Get("name");
            JsonValue seed = o.Get("seed");
            JsonValue turns = o.Get("turns");
            if (name == null || name.Kind != JsonKind.String) return Result<Scenario>.Fail(ErrorCodes.InvalidData, "scenario: name");
            if (seed == null || seed.Kind != JsonKind.Integer) return Result<Scenario>.Fail(ErrorCodes.InvalidData, "scenario: seed");
            if (turns == null || turns.Kind != JsonKind.Array) return Result<Scenario>.Fail(ErrorCodes.InvalidData, "scenario: turns");
            sc.Name = name.StringValue;
            sc.Seed = (int)seed.IntValue;
            foreach (JsonValue t in turns.Items)
            {
                if (t.Kind != JsonKind.Array) return Result<Scenario>.Fail(ErrorCodes.InvalidData, "scenario: each turn must be an array");
                var list = new List<string>();
                foreach (JsonValue s in t.Items)
                {
                    if (s.Kind != JsonKind.String) return Result<Scenario>.Fail(ErrorCodes.InvalidData, "scenario: statutes must be strings");
                    list.Add(s.StringValue);
                }
                sc.Turns.Add(list);
            }
            JsonValue rid = o.Get("rulesetId");
            JsonValue version = o.Get("stateVersion");
            if (rid == null)
            {
                if (version != null) return Result<Scenario>.Fail(ErrorCodes.InvalidData, "scenario: stateVersion requires rulesetId");
            }
            else
            {
                if (rid.Kind != JsonKind.String || rid.StringValue.Length == 0) return Result<Scenario>.Fail(ErrorCodes.InvalidData, "scenario: rulesetId must be a non-empty string");
                if (version == null || version.Kind != JsonKind.Integer) return Result<Scenario>.Fail(ErrorCodes.InvalidData, "scenario: stateVersion is required with rulesetId");
                if (!string.Equals(rid.StringValue, MedievalConstants.RulesetId, StringComparison.Ordinal))
                    return Result<Scenario>.Fail(ErrorCodes.InvalidData, "scenario: unsupported rulesetId '" + rid.StringValue + "'");
                if (version.IntValue != MedievalConstants.StateVersion)
                    return Result<Scenario>.Fail(ErrorCodes.InvalidData, "scenario: stateVersion must be " + MedievalConstants.StateVersion + " for " + MedievalConstants.RulesetId);
                sc.RulesetId = rid.StringValue;
                sc.StateVersion = (int)version.IntValue;
            }
            sc.Expect = o.Get("expect");
            JsonValue sep = o.Get("separateProcess");
            sc.SeparateProcess = sep != null && sep.Kind == JsonKind.Bool && sep.BoolValue;
            return Result<Scenario>.Ok(sc);
        }

        /// <summary>Runs all turns from /reset. Stops with a failure on the first rejected turn.</summary>
        public Result<GameState> Run(Engine engine)
        {
            GameState st = engine.Reset(Seed);
            for (int i = 0; i < Turns.Count; i++)
            {
                var r = engine.SubmitTurn(st, Turns[i]);
                if (!r.IsOk) return Result<GameState>.Fail(r.Error.Code, "turn " + (i + 1) + ": " + r.Error.Message);
            }
            return Result<GameState>.Ok(st);
        }

        /// <summary>Runs all turns for a medieval scenario in-process. Never converts to the legacy state type.</summary>
        public Result<MedievalState> Run(MedievalEngine engine)
        {
            if (!IsMedieval) return Result<MedievalState>.Fail(ErrorCodes.InvalidInput, "legacy scenario cannot run on the medieval engine");
            var reset = engine.Reset(Seed);
            if (!reset.IsOk) return Result<MedievalState>.Fail(reset.Error.Code, reset.Error.Message);
            MedievalState st = reset.Value;
            for (int i = 0; i < Turns.Count; i++)
            {
                var r = engine.SubmitTurn(st, Turns[i]);
                if (!r.IsOk) return Result<MedievalState>.Fail(r.Error.Code, "turn " + (i + 1) + ": " + r.Error.Message);
            }
            return Result<MedievalState>.Ok(st);
        }
    }
}
