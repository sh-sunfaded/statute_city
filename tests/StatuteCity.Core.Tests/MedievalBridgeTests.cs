using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using StatuteCity.Bridge;
using StatuteCity.Core;
using StatuteCity.Testing;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    public class MedievalBridgeTests
    {
        private sealed class Harness : IDisposable
        {
            public MedievalBridgeServer Server;
            public BridgeClient Client;
            public string Dir;

            public Harness(Action<BridgeOptions> configure = null)
            {
                Dir = Path.Combine(Path.GetTempPath(), "sc-medieval-bridge-test-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Dir);
                var o = new BridgeOptions { BridgeJsonPath = Path.Combine(Dir, "bridge.json"), ScreenshotDirectory = Path.Combine(Dir, "shots") };
                configure?.Invoke(o);
                var data = MedievalCoreData.LoadEmbedded().Value;
                Server = new MedievalBridgeServer(data, o);
                var r = Server.Start(new LockDispatcher(), null);
                Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
                Client = new BridgeClient(Server.Port, Server.Token);
            }

            public void Dispose()
            {
                Client.Dispose();
                Server.Dispose();
                try { Directory.Delete(Dir, true); } catch (Exception) { }
            }
        }

        [Fact]
        public async Task MedievalBridge_ResetLawStateAndRestoreWork()
        {
            using var h = new Harness();
            var reset = await h.Client.Reset(42);
            Assert.True(reset.Ok, reset.ToString());
            Assert.Equal("medieval-city-v1", reset.Body.Get("rulesetId").StringValue);
            Assert.Equal(2, reset.Body.Get("stateVersion").IntValue);
            Assert.Equal(1, reset.Body.Get("state").Get("turn").IntValue);
            string initialHash = reset.Body.Get("stateHash").StringValue;

            var law = await h.Client.Law(new[] { "井戸掘削を進める", "市日開催を広げる" });
            Assert.True(law.Ok, law.ToString());
            Assert.Equal(1, law.Body.Get("report").Get("turn").IntValue);
            var state = await h.Client.State();
            Assert.True(state.Ok);
            Assert.Equal(2, state.Body.Get("validCount").IntValue);
            Assert.Equal(law.Body.Get("stateHash").StringValue, state.Body.Get("stateHash").StringValue);
            string afterLawHash = state.Body.Get("stateHash").StringValue;
            string fullJson = MedievalStateSerializer.ToCanonicalJson(h.Server.Session.State);

            var reset2 = await h.Client.Reset(42);
            Assert.Equal(initialHash, reset2.Body.Get("stateHash").StringValue);
            var restore = await h.Client.Restore(MedievalConstants.RulesetId, MedievalConstants.StateVersion, fullJson);
            Assert.True(restore.Ok, restore.ToString());
            Assert.Equal(afterLawHash, restore.Body.Get("stateHash").StringValue);
            Assert.Equal(2, (await h.Client.State()).Body.Get("state").Get("statutes").Items.Count);
        }

        [Fact]
        public async Task StateResponse_IncludesRulesetAndVersion()
        {
            using var h = new Harness();
            var st = await h.Client.State();
            Assert.True(st.Ok);
            Assert.Equal(MedievalConstants.RulesetId, st.Body.Get("state").Get("rulesetId").StringValue);
            Assert.Equal(MedievalConstants.StateVersion, st.Body.Get("state").Get("stateVersion").IntValue);
            Assert.Equal(MedievalConstants.RulesetId, st.Body.Get("rulesetId").StringValue);
            Assert.Equal(MedievalConstants.StateVersion, st.Body.Get("stateVersion").IntValue);
            var health = await h.Client.Health();
            Assert.Equal(MedievalConstants.RulesetId, health.Body.Get("rulesetId").StringValue);
            Assert.Equal(MedievalConstants.StateVersion, health.Body.Get("stateVersion").IntValue);
            Assert.Null(health.Body.Get("seed"));
        }

        [Fact]
        public async Task MismatchedRestore_IsRejected()
        {
            using var h = new Harness();
            var reset = await h.Client.Reset(5);
            var law = await h.Client.Law(new[] { "井戸掘削を進める" });
            Assert.True(law.Ok);
            string before = (await h.Client.State()).Body.Get("stateHash").StringValue;
            string fullJson = MedievalStateSerializer.ToCanonicalJson(h.Server.Session.State);
            var wrongRuleset = await h.Client.Restore("legacy-3zone-v1", MedievalConstants.StateVersion, fullJson);
            Assert.Equal(400, wrongRuleset.Status);
            Assert.Equal("ruleset_mismatch", wrongRuleset.ErrorCode);
            var wrongVersion = await h.Client.Restore(MedievalConstants.RulesetId, 1, fullJson);
            Assert.Equal(400, wrongVersion.Status);
            Assert.Equal("state_version_mismatch", wrongVersion.ErrorCode);
            var missing = await h.Client.Send(System.Net.Http.HttpMethod.Post, "/restore", "{}");
            Assert.Equal(400, missing.Status);
            Assert.Equal("ruleset_required", missing.ErrorCode);
            var bogus = await h.Client.Restore(MedievalConstants.RulesetId, MedievalConstants.StateVersion, "{\"rulesetId\":\"medieval-city-v1\",\"stateVersion\":2}");
            Assert.Equal(400, bogus.Status);
            Assert.Equal("restore_invalid", bogus.ErrorCode);
            Assert.Equal(before, (await h.Client.State()).Body.Get("stateHash").StringValue);
        }

        [Fact]
        public async Task Restore_HugeStateVersionOutsideIntRange_IsRejectedWithoutMutation()
        {
            using var h = new Harness();
            var reset = await h.Client.Reset(5);
            Assert.True(reset.Ok);
            string before = (await h.Client.State()).Body.Get("stateHash").StringValue;
            string stateField = MedievalStateSerializer.ToCanonicalJson(h.Server.Session.State);
            // Use the exact object form of the current valid state so only the outer version guard can reject it.
            string raw = "{\"rulesetId\":\"medieval-city-v1\",\"stateVersion\":4294967298,\"state\":" + stateField + "}";
            var r = await h.Client.Send(System.Net.Http.HttpMethod.Post, "/restore", raw);
            Assert.Equal(400, r.Status);
            Assert.Equal("state_version_mismatch", r.ErrorCode);
            Assert.Equal(before, (await h.Client.State()).Body.Get("stateHash").StringValue);
        }

        [Fact]
        public async Task StateAndLogs_ExcludeHiddenInternalValues()
        {
            using var h = new Harness();
            var reset = await h.Client.Reset(23);
            Assert.True(reset.Ok);
            var state = h.Server.Session.State;
            state.Treasury = 987654321;
            state.Seed = 1357911;
            state.W[0] = 777;
            state.Statutes.Add(new Statute
            {
                Id = "s1-1", RawText = "井戸掘削を進める", IsValid = true, CreatedTurn = 1,
                ExpiresTurn = int.MaxValue, Axis = 6, Delta = 240, Keyword = "INTERNAL_KEYWORD_SECRET",
                Hierarchy = 1, Ambiguity = 0, Nudge = NudgeKinds.None,
            });
            state.Buildings[0].Condition = 641;
            state.Buildings[0].InspectedTurn = 0;
            state.Disasters.Add(new MedievalDisasterRecord
            {
                Turn = 1, Kind = "fire", DistrictId = state.Buildings[0].DistrictId,
                ParcelId = state.Buildings[0].ParcelId, BuildingId = state.Buildings[0].Id,
                Risk = 997, Roll = 983, Damage = 100, Destroyed = false,
            });
            state.Causality.Add(new MedievalCausalRecord { Turn = 1, Kind = "test", Cause = "SECRET_CAUSE_X", Outcome = "x" });
            string fullDir = Path.Combine(h.Dir, "saves");
            Directory.CreateDirectory(fullDir);
            File.WriteAllText(Path.Combine(fullDir, "m.json"), MedievalStateSerializer.ToCanonicalJson(state), new UTF8Encoding(false));
            var restore = await h.Client.Restore(MedievalConstants.RulesetId, MedievalConstants.StateVersion, MedievalStateSerializer.ToCanonicalJson(state));
            Assert.True(restore.Ok, restore.ToString());
            var st = await h.Client.State();
            Assert.True(st.Ok);
            string all = st.Raw + "\n" + restore.Raw + "\n" + (await h.Client.Health()).Raw + "\n" + (await h.Client.Narrate()).Raw + "\n" + (await h.Client.Log(1000)).Raw;
            Assert.DoesNotContain("987654321", all);
            Assert.DoesNotContain("1357911", all);
            Assert.DoesNotContain("INTERNAL_KEYWORD_SECRET", all);
            Assert.DoesNotContain("SECRET_CAUSE_X", all);
            Assert.DoesNotContain("\"risk\"", all);
            Assert.DoesNotContain("\"roll\"", all);
            Assert.DoesNotContain("\"seed\"", all);
            Assert.DoesNotContain("\"treasury\"", all);
            Assert.DoesNotContain("\"condition\"", all);
            Assert.Null(st.Body.Get("state").Get("w"));
            Assert.Null(st.Body.Get("state").Get("treasury"));
            Assert.Null(st.Body.Get("state").Get("seed"));
            Assert.True(st.Body.Get("state").Get("buildings").Items[0].Get("observedCondition").Kind == JsonKind.Null);
        }

        [Fact]
        public async Task LegacyRestore_UsesExplicitLegacySelectorAndRejectsMedieval()
        {
            string dir = Path.Combine(Path.GetTempPath(), "sc-legacy-restore-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                using var server = new BridgeServer(DefaultEngine(), new BridgeOptions { BridgeJsonPath = Path.Combine(dir, "b.json"), ScreenshotDirectory = Path.Combine(dir, "shots") });
                Assert.True(server.Start(new LockDispatcher(), null).IsOk);
                using var client = new BridgeClient(server.Port, server.Token);
                var r = await client.Law(new[] { "警察" });
                Assert.True(r.Ok);
                string full = StateSerializer.ToCanonicalJson(server.Session.State);
                var bad = await client.Restore(MedievalConstants.RulesetId, MedievalConstants.StateVersion, full);
                Assert.Equal(400, bad.Status);
                Assert.Equal("ruleset_mismatch", bad.ErrorCode);
                var reset = await client.Reset(9);
                var ok = await client.Restore(MedievalPublicState.LegacyRulesetId, MedievalPublicState.LegacyStateVersion, full);
                Assert.True(ok.Ok, ok.ToString());
                Assert.Equal(r.Body.Get("stateHash").StringValue, ok.Body.Get("stateHash").StringValue);
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }

        [Fact]
        public async Task DefaultHost_RemainsLegacy()
        {
            string host = Path.Combine(AppContext.BaseDirectory, "StatuteCity.BridgeHost.dll");
            string dir = Path.Combine(Path.GetTempPath(), "sc-host-default-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var p = await BridgeProcess.Launch(new[] { "dotnet", host, "--bridge-json", "{bridgeJson}" }, Path.Combine(dir, "bridge.json"), TimeSpan.FromSeconds(30));
                Assert.True(p.IsOk, p.IsOk ? "" : p.Error.Message);
                using (p.Value)
                {
                    var h = await p.Value.Client.Health();
                    Assert.True(h.Ok);
                    Assert.Null(h.Body.Get("rulesetId"));
                    var s = await p.Value.Client.Reset(42);
                    Assert.True(s.Ok);
                    Assert.NotNull(s.Body.Get("state").Get("zones"));
                    Assert.Null(s.Body.Get("state").Get("rulesetId"));
                }
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }

        [Fact]
        public async Task MedievalHost_RequiresExplicitMatchingSelection()
        {
            string host = Path.Combine(AppContext.BaseDirectory, "StatuteCity.BridgeHost.dll");
            string dir = Path.Combine(Path.GetTempPath(), "sc-host-medieval-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var bad = await BridgeProcess.Launch(new[] { "dotnet", host, "--bridge-json", "{bridgeJson}", "--ruleset", "medieval-city-v1" }, Path.Combine(dir, "bad.json"), TimeSpan.FromSeconds(10));
                Assert.False(bad.IsOk);
                var p = await BridgeProcess.Launch(new[] { "dotnet", host, "--bridge-json", "{bridgeJson}", "--ruleset", "medieval-city-v1", "--state-version", "2" }, Path.Combine(dir, "good.json"), TimeSpan.FromSeconds(30));
                Assert.True(p.IsOk, p.IsOk ? "" : p.Error.Message);
                using (p.Value)
                {
                    var h = await p.Value.Client.Health();
                    Assert.True(h.Ok);
                    Assert.Equal("medieval-city-v1", h.Body.Get("rulesetId").StringValue);
                    Assert.Equal(2, h.Body.Get("stateVersion").IntValue);
                }
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }
    }
}
