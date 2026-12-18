using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using StatuteCity.Core;
using StatuteCity.Testing;
using Xunit;

namespace StatuteCity.Core.Tests
{
    public class MedievalBatchScenarioTests
    {
        private static string Dir()
        {
            return Path.Combine(TestSupport.RepoRoot, "tests", "batch", "medieval");
        }

        private static IEnumerable<string> Files()
        {
            return Directory.GetFiles(Dir(), "*.json").OrderBy(f => f, StringComparer.Ordinal);
        }

        private static Scenario Load(string path)
        {
            var sc = Scenario.Parse(File.ReadAllText(path, new UTF8Encoding(false)));
            Assert.True(sc.IsOk, sc.IsOk ? "" : sc.Error.ToString());
            return sc.Value;
        }

        [Fact]
        public void MedievalScenarios_ReportMatchingRuleset()
        {
            var data = MedievalCoreData.LoadEmbedded().Value;
            var engine = new MedievalEngine(data);
            int count = 0;
            foreach (string file in Files())
            {
                Scenario sc = Load(file);
                Assert.True(sc.IsMedieval);
                Assert.Equal(MedievalConstants.RulesetId, sc.RulesetId);
                Assert.Equal(MedievalConstants.StateVersion, sc.StateVersion);
                var run = sc.Run(engine);
                Assert.True(run.IsOk, run.IsOk ? "" : run.Error.ToString());
                MedievalState st = run.Value;
                Assert.Equal(MedievalConstants.RulesetId, st.RulesetId);
                Assert.Equal(MedievalConstants.StateVersion, st.StateVersion);
                JsonValue pub = MedievalPublicState.ToJsonValue(st);
                Assert.Equal(MedievalConstants.RulesetId, pub.Get("rulesetId").StringValue);
                Assert.Equal(MedievalConstants.StateVersion, pub.Get("stateVersion").IntValue);
                string expected = sc.Expect.Get("stateHash").StringValue;
                Assert.Equal(expected, MedievalStateSerializer.Hash(st));
                var errors = ScenarioChecker.Check(sc.Expect, pub);
                Assert.True(errors.Count == 0, file + ": " + string.Join("; ", errors));
                count++;
            }
            Assert.Equal(8, count);
        }

        [Fact]
        public async System.Threading.Tasks.Task SeparateProcesses_ProduceSameStateHash()
        {
            string host = Path.Combine(AppContext.BaseDirectory, "StatuteCity.BridgeHost.dll");
            Assert.True(File.Exists(host));
            var o = new BatchOptions
            {
                ScenarioDirectory = Dir(),
                Launch = new List<string> { "dotnet", host, "--bridge-json", "{bridgeJson}" },
                WorkDirectory = Path.Combine(Path.GetTempPath(), "sc-medieval-batch-" + Guid.NewGuid().ToString("N")),
                StartupTimeout = TimeSpan.FromSeconds(60),
                TakeScreenshot = false,
                WithSlm = true,
            };
            BatchReport report = await BatchRunner.Run(o);
            Assert.True(report.Ok, report.Summary());
            Assert.Equal(16, report.Scenarios.Count);
            foreach (var group in report.Scenarios.GroupBy(s => s.File))
            {
                var list = group.ToList();
                Assert.Equal(2, list.Count);
                Assert.Equal(list[0].StateHash, list[1].StateHash);
                Assert.False(string.IsNullOrEmpty(list[0].StateHash));
                Assert.Equal(20, list[0].StateHashes.Count);
                Assert.Equal(list[0].StateHashes.Count, list[1].StateHashes.Count);
                for (int i = 0; i < list[0].StateHashes.Count; i++)
                    Assert.Equal(list[0].StateHashes[i], list[1].StateHashes[i]);
            }
        }

        [Fact]
        public void LegacyScenario_DefaultsRemainUnchanged()
        {
            string file = Path.Combine(TestSupport.RepoRoot, "tests", "batch", "01-normal.json");
            Scenario sc = Load(file);
            Assert.False(sc.IsMedieval);
            Assert.Null(sc.RulesetId);
            Assert.Equal("4b81fdab7b77a2488aad876bf62886204001b3191d5383f57d53051f88a8b4f2", sc.Expect.Get("stateHash").StringValue);
            var run = sc.Run(TestSupport.DefaultEngine());
            Assert.True(run.IsOk);
            Assert.Equal("4b81fdab7b77a2488aad876bf62886204001b3191d5383f57d53051f88a8b4f2", StateSerializer.Hash(run.Value));
        }

        [Fact]
        public void ScenarioParse_RejectsMismatchedOrUnknownRuleset()
        {
            string baseJson = "{\"name\":\"x\",\"seed\":1,\"turns\":[[\"a\"]]";
            var missingVersion = Scenario.Parse(baseJson + ",\"rulesetId\":\"medieval-city-v1\",\"expect\":{}}");
            Assert.False(missingVersion.IsOk);
            var unknown = Scenario.Parse(baseJson + ",\"rulesetId\":\"other\",\"stateVersion\":2,\"expect\":{}}");
            Assert.False(unknown.IsOk);
            var badVersion = Scenario.Parse(baseJson + ",\"rulesetId\":\"medieval-city-v1\",\"stateVersion\":1,\"expect\":{}}");
            Assert.False(badVersion.IsOk);
            var onlyVersion = Scenario.Parse(baseJson + ",\"stateVersion\":2,\"expect\":{}}");
            Assert.False(onlyVersion.IsOk);
            var ok = Scenario.Parse(baseJson + ",\"rulesetId\":\"medieval-city-v1\",\"stateVersion\":2,\"expect\":{}}");
            Assert.True(ok.IsOk, ok.IsOk ? "" : ok.Error.ToString());
        }
    }
}
