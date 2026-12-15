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
    }
}
