using System;
using System.IO;
using System.Text;
using StatuteCity.Core;
using Xunit;

namespace StatuteCity.Core.Tests
{
    public class MedievalStateSerializerTests
    {
        public const string GoldenHash = "e97e18d0ac23dd47bbda93b5ba7f220371a7549111743a08da2929b86bfefb6f";

        private static string Fixture(string name)
        {
            return File.ReadAllText(Path.Combine(TestSupport.RepoRoot, "tests", "StatuteCity.Core.Tests", "Fixtures", name), new UTF8Encoding(false));
        }

        private static MedievalCoreData LoadData()
        {
            var r = MedievalCoreData.FromJson(Fixture("medieval-balance.json"), Fixture("medieval-districts.json"));
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        internal static MedievalState InitialState()
        {
            var r = MedievalCityGenerator.Generate(LoadData(), 4242);
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        private static string GoldenPath()
        {
            return Path.Combine(TestSupport.RepoRoot, "tests", "StatuteCity.Core.Tests", "Golden", "medieval-city-seed4242.json");
        }

        [Fact]
        public void CanonicalJson_HasStableFieldOrder()
        {
            MedievalState s = InitialState();
            string json = MedievalStateSerializer.ToCanonicalJson(s);
            string golden = File.ReadAllText(GoldenPath(), new UTF8Encoding(false)).Trim();
            Assert.Equal(golden, json);
            // Top-level keys are in ordinal order (the canonical writer sorts them).
            string[] keys = { "\"buildings\"", "\"causality\"", "\"disasters\"", "\"districts\"", "\"endingId\"", "\"loopholeCount\"", "\"network\"", "\"parcels\"", "\"repairs\"", "\"roads\"", "\"rulesetId\"", "\"runEnded\"", "\"seed\"", "\"stateVersion\"", "\"statutes\"", "\"treasury\"", "\"turn\"", "\"w\"", "\"waterNodes\"" };
            int last = -1;
            for (int i = 0; i < keys.Length; i++)
            {
                int pos = json.IndexOf(keys[i], StringComparison.Ordinal);
                Assert.True(pos > last, keys[i] + " is not in the expected field order");
                last = pos;
            }
            Assert.Contains("\"rulesetId\":\"medieval-city-v1\"", json, StringComparison.Ordinal);
            Assert.Contains("\"stateVersion\":2", json, StringComparison.Ordinal);
            Assert.Equal(GoldenHash, MedievalStateSerializer.Hash(s));
        }

        [Fact]
        public void RoundTrip_PreservesHash()
        {
            MedievalState s = InitialState();
            string json = MedievalStateSerializer.ToCanonicalJson(s);
            string hash = MedievalStateSerializer.Hash(s);
            var restored = MedievalStateSerializer.FromJson(json);
            Assert.True(restored.IsOk, restored.IsOk ? "" : restored.Error.ToString());
            Assert.Equal(json, MedievalStateSerializer.ToCanonicalJson(restored.Value));
            Assert.Equal(hash, MedievalStateSerializer.Hash(restored.Value));
            Assert.Equal(s.Buildings.Count, restored.Value.Buildings.Count);
            Assert.Equal(s.Parcels.Count, restored.Value.Parcels.Count);
            Assert.Equal(MedievalConstants.RulesetId, restored.Value.RulesetId);
            Assert.Equal(MedievalConstants.StateVersion, restored.Value.StateVersion);
        }

        [Fact]
        public void Restore_RejectsWrongRulesetOrVersion()
        {
            MedievalState s = InitialState();
            string json = MedievalStateSerializer.ToCanonicalJson(s);
            string wrongRuleset = json.Replace("\"rulesetId\":\"medieval-city-v1\"", "\"rulesetId\":\"legacy-city-v1\"");
            Assert.NotEqual(json, wrongRuleset);
            var r1 = MedievalStateSerializer.FromJson(wrongRuleset);
            Assert.False(r1.IsOk);
            Assert.Contains("ruleset", r1.Error.Message, StringComparison.OrdinalIgnoreCase);

            string wrongVersion = json.Replace("\"stateVersion\":2", "\"stateVersion\":3");
            Assert.NotEqual(json, wrongVersion);
            var r2 = MedievalStateSerializer.FromJson(wrongVersion);
            Assert.False(r2.IsOk);
            Assert.Contains("stateVersion", r2.Error.Message, StringComparison.OrdinalIgnoreCase);

            // A legacy GameState JSON has neither field and must not be silently converted.
            var legacy = StateSerializer.ToCanonicalJson(TestSupport.DefaultEngine().Reset(1));
            var r3 = MedievalStateSerializer.FromJson(legacy);
            Assert.False(r3.IsOk);
        }

        [Fact]
        public void LegacyHash_RemainsUnchanged()
        {
            Engine engine = TestSupport.DefaultEngine();
            GameState s = engine.Reset(42);
            TestSupport.Submit(engine, s, "公共交通を整備する", "子育て支援を拡充する");
            TestSupport.Submit(engine, s, "鉄道を延伸する");
            TestSupport.Submit(engine, s, "大学に研究開発予算をつける", "減税しない");
            Assert.Equal("4b81fdab7b77a2488aad876bf62886204001b3191d5383f57d53051f88a8b4f2", StateSerializer.Hash(s));
            string json = StateSerializer.ToCanonicalJson(s);
            var restored = StateSerializer.FromJson(json);
            Assert.True(restored.IsOk);
            Assert.Equal(StateSerializer.Hash(s), StateSerializer.Hash(restored.Value));
        }
    }
}
