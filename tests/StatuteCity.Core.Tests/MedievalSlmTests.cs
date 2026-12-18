using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using StatuteCity.Bridge;
using StatuteCity.Core;
using StatuteCity.Slm;
using StatuteCity.Testing;
using Xunit;

namespace StatuteCity.Core.Tests
{
    public class MedievalSlmTests
    {
        private static MedievalCoreData Data()
        {
            var r = MedievalCoreData.LoadEmbedded();
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        [Fact]
        public void LegacySlmRequest_KeyAndFields_AreUnchanged()
        {
            var req = new SlmRequest { Kind = SlmKinds.Narrate, Prompt = "prompt" };
            Assert.Equal(StateSerializer.Sha256Hex("narrate\nprompt"), req.Key);
            Assert.Null(req.RulesetId);
            Assert.False(req.IsMedieval);
            var t = SlmPrompts.ForInterpretation("警察");
            Assert.Equal(StateSerializer.Sha256Hex("interpret\n" + t.Prompt), t.Key);
        }

        [Fact]
        public void NarrationPrompt_ContainsOnlyConfirmedPublicFacts()
        {
            var data = Data();
            var engine = new MedievalEngine(data);
            var st = engine.Reset(4242).Value;
            st.Treasury = 987654321;
            st.Seed = 1357911;
            st.W[0] = 777;
            st.Statutes.Add(new Statute
            {
                Id = "s1-1", RawText = "井戸掘削を進める", IsValid = true, CreatedTurn = 1,
                ExpiresTurn = int.MaxValue, Axis = 6, Delta = 240, Keyword = "INTERNAL_KEYWORD_SECRET",
                Hierarchy = 1, Ambiguity = 0, Nudge = NudgeKinds.None,
            });
            var b = st.Buildings[0];
            b.Condition = 641;
            b.InspectedTurn = 0;
            st.Disasters.Add(new MedievalDisasterRecord
            {
                Turn = 1, Kind = "fire", DistrictId = b.DistrictId, ParcelId = b.ParcelId,
                BuildingId = b.Id, Risk = 997, Roll = 983, Damage = 100, Destroyed = false,
            });
            st.Causality.Add(new MedievalCausalRecord { Turn = 1, Kind = "test", Cause = "SECRET_CAUSE_X", Outcome = "x" });
            var req = MedievalSlmPrompts.ForNarration(st);
            Assert.True(req.IsMedieval);
            Assert.Equal(MedievalConstants.RulesetId, req.RulesetId);
            Assert.Equal(MedievalConstants.StateVersion, req.StateVersion);
            Assert.Equal(st.Turn, req.Turn);
            Assert.Equal(MedievalStateSerializer.Hash(st), req.StateHash);
            Assert.Null(req.State);
            string all = req.Prompt + "\n" + req.SystemPrompt + "\n" + req.StateJson;
            Assert.DoesNotContain("987654321", all);
            Assert.DoesNotContain("1357911", all);
            Assert.DoesNotContain("INTERNAL_KEYWORD_SECRET", all);
            Assert.DoesNotContain("SECRET_CAUSE_X", all);
            Assert.DoesNotContain("\"condition\"", all);
            Assert.DoesNotContain("\"risk\"", all);
            Assert.DoesNotContain("\"roll\"", all);
            Assert.DoesNotContain("\"treasury\"", all);
            Assert.DoesNotContain("\"seed\"", all);
            Assert.DoesNotContain("\"w\"", all);
            var pub = JsonParser.Parse(req.StateJson).Value;
            foreach (JsonValue statute in pub.Get("statutes").Items)
            {
                Assert.Null(statute.Get("axis"));
                Assert.Null(statute.Get("delta"));
                Assert.Null(statute.Get("keyword"));
            }
            Assert.True(pub.Get("buildings").Items[0].Get("observedCondition").Kind == JsonKind.Null);
            // Confirmed public facts remain present.
            Assert.Contains("建物数=", req.Prompt);
            Assert.Contains("確定災害: 火災1件", req.Prompt);
        }

        [Fact]
        public async Task TemplateFallback_DoesNotRequireLegacyGameState()
        {
            var data = Data();
            var engine = new MedievalEngine(data);
            var st = engine.Reset(7).Value;
            var req = MedievalSlmPrompts.ForNarration(st);
            Assert.Null(req.State);
            var provider = new MedievalTemplateSlmProvider(data);
            var r = await provider.GenerateAsync(req);
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            Assert.True(SlmValidator.ValidateNarration(r.Value).IsOk);
            Assert.True(r.Value.Length <= 200);

            var ir = await provider.GenerateAsync(MedievalSlmPrompts.ForInterpretation("井戸掘削を進める", st));
            Assert.True(ir.IsOk);
            var hint = SlmValidator.ValidateHint(ir.Value);
            Assert.True(hint.IsOk);
            Assert.Equal(6, hint.Value.Axis);
            Assert.Equal("up", hint.Value.Direction);
        }

        [Fact]
        public async Task SlmCall_DoesNotChangeStateHash()
        {
            var data = Data();
            var options = new BridgeOptions();
            using var server = new MedievalBridgeServer(data, options);
            var started = server.Start(new LockDispatcher(), null);
            Assert.True(started.IsOk);
            using var client = new BridgeClient(server.Port, server.Token);
            var reset = await client.Reset(11);
            Assert.True(reset.Ok);
            string before = reset.Body.Get("stateHash").StringValue;
            var n = await client.Narrate();
            Assert.True(n.Ok, n.ToString());
            Assert.Equal(before, n.Body.Get("stateHash").StringValue);
            var i = await client.Interpret("井戸掘削を進める");
            Assert.True(i.Ok, i.ToString());
            var st = await client.State();
            Assert.Equal(before, st.Body.Get("stateHash").StringValue);
        }

        [Fact]
        public async Task Interpretation_IsAdvisoryOnly()
        {
            var data = Data();
            using var server = new MedievalBridgeServer(data, new BridgeOptions());
            Assert.True(server.Start(new LockDispatcher(), null).IsOk);
            using var client = new BridgeClient(server.Port, server.Token);
            var reset = await client.Reset(19);
            string before = reset.Body.Get("stateHash").StringValue;
            var i = await client.Interpret("石畳舗装を広げる");
            Assert.True(i.Ok, i.ToString());
            var hint = i.Body.Get("hint");
            Assert.Equal(4, hint.Get("axis").IntValue);
            Assert.Equal("up", hint.Get("direction").StringValue);
            Assert.Equal(before, (await client.State()).Body.Get("stateHash").StringValue);
            Assert.Equal(before, reset.Body.Get("stateHash").StringValue);
        }
    }
    public class MedievalSlmProviderProofTests
    {
        private sealed class CountingProvider : StatuteCity.Slm.ISlmProvider
        {
            public int Calls;
            public SlmRequest LastRequest;
            public bool Fail;
            public string Kind;

            public Task<Result<string>> GenerateAsync(SlmRequest request)
            {
                Calls++;
                LastRequest = request;
                Kind = request.Kind;
                if (Fail) return Task.FromResult(Result<string>.Fail(ErrorCodes.Internal, "forced provider failure"));
                if (string.Equals(request.Kind, SlmKinds.Narrate, StringComparison.Ordinal))
                    return Task.FromResult(Result<string>.Ok("主モデルが確定事実から記録した叙述。"));
                if (string.Equals(request.Kind, SlmKinds.Interpret, StringComparison.Ordinal))
                    return Task.FromResult(Result<string>.Ok("{\"axis\":6,\"direction\":\"up\"}"));
                return Task.FromResult(Result<string>.Fail(ErrorCodes.InvalidInput, "unknown kind"));
            }
        }

        private static MedievalCoreData Data()
        {
            var r = MedievalCoreData.LoadEmbedded();
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        [Fact]
        public async Task PrimaryProvider_IsUsedAndStateRemainsUnchanged()
        {
            var data = Data();
            var primary = new CountingProvider();
            var options = new BridgeOptions { SlmProvider = primary, SlmTimeoutMs = 2000 };
            using var server = new MedievalBridgeServer(data, options);
            Assert.True(server.Start(new LockDispatcher(), null).IsOk);
            using var client = new BridgeClient(server.Port, server.Token);
            Assert.True((await client.Reset(31)).Ok);
            string before = (await client.State()).Body.Get("stateHash").StringValue;

            var n = await client.Narrate();
            Assert.True(n.Ok, n.ToString());
            Assert.Equal("primary", n.Body.Get("source").StringValue);
            Assert.Equal("主モデルが確定事実から記録した叙述。", n.Body.Get("narration").StringValue);
            Assert.Equal("narrate", primary.Kind);
            Assert.Equal(1, primary.Calls);
            Assert.Equal(before, n.Body.Get("stateHash").StringValue);
            Assert.Equal(before, (await client.State()).Body.Get("stateHash").StringValue);

            var i = await client.Interpret("井戸掘削を進める");
            Assert.True(i.Ok, i.ToString());
            Assert.Equal("primary", i.Body.Get("source").StringValue);
            Assert.Equal(6, i.Body.Get("hint").Get("axis").IntValue);
            Assert.Equal("up", i.Body.Get("hint").Get("direction").StringValue);
            Assert.Equal("interpret", primary.Kind);
            Assert.Equal(2, primary.Calls);
            Assert.Equal(before, (await client.State()).Body.Get("stateHash").StringValue);
        }

        [Fact]
        public async Task FailingPrimary_FallsBackToMedievalTemplateAndStateRemainsUnchanged()
        {
            var data = Data();
            var primary = new CountingProvider { Fail = true };
            var options = new BridgeOptions { SlmProvider = primary, SlmTimeoutMs = 2000 };
            using var server = new MedievalBridgeServer(data, options);
            Assert.True(server.Start(new LockDispatcher(), null).IsOk);
            using var client = new BridgeClient(server.Port, server.Token);
            var reset = await client.Reset(31);
            Assert.True(reset.Ok);
            string before = (await client.State()).Body.Get("stateHash").StringValue;

            var template = new MedievalTemplateSlmProvider(data);
            var expectedRequest = MedievalSlmPrompts.ForNarration(server.Session.State);
            var expected = await template.GenerateAsync(expectedRequest);
            Assert.True(expected.IsOk, expected.IsOk ? "" : expected.Error.ToString());

            var n = await client.Narrate();
            Assert.True(n.Ok, n.ToString());
            Assert.Equal("fallback", n.Body.Get("source").StringValue);
            Assert.Equal("error", n.Body.Get("fallbackReason").StringValue);
            Assert.Equal(expected.Value, n.Body.Get("narration").StringValue);
            Assert.Equal(1, primary.Calls);
            Assert.Equal("narrate", primary.Kind);
            Assert.Equal(before, (await client.State()).Body.Get("stateHash").StringValue);

            var i = await client.Interpret("井戸掘削を進める");
            Assert.True(i.Ok, i.ToString());
            Assert.Equal("fallback", i.Body.Get("source").StringValue);
            Assert.Equal("error", i.Body.Get("fallbackReason").StringValue);
            Assert.Equal(6, i.Body.Get("hint").Get("axis").IntValue);
            Assert.Equal("up", i.Body.Get("hint").Get("direction").StringValue);
            Assert.Equal(2, primary.Calls);
            Assert.Equal("interpret", primary.Kind);
            Assert.Equal(before, (await client.State()).Body.Get("stateHash").StringValue);
        }
    }

}
