using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using StatuteCity.Bridge;
using StatuteCity.Core;
using StatuteCity.Slm;
using StatuteCity.Testing;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    /// <summary>SLM layer (S3): schema checks, fallback, replay log, and the guarantee that the core is untouched.</summary>
    public class SlmTests
    {
        private sealed class FakeProvider : ISlmProvider
        {
            public Func<SlmRequest, Task<Result<string>>> Handler;
            public int Calls;
            public Task<Result<string>> GenerateAsync(SlmRequest request)
            {
                Calls++;
                return Handler(request);
            }
        }

        private static FakeProvider Fixed(string text)
        {
            return new FakeProvider { Handler = _ => Task.FromResult(Result<string>.Ok(text)) };
        }

        private static SlmService Service(ISlmProvider primary, int timeoutMs = 2000)
        {
            return new SlmService(primary, new TemplateSlmProvider(DefaultEngine()), timeoutMs);
        }

        private static (Engine e, GameState s) PlayedState()
        {
            Engine e = DefaultEngine();
            GameState s = e.Reset(7);
            Submit(e, s, "インフラ予算削減", "[期限:3]イノベーション支援");
            return (e, s);
        }

        // ---- validator ----

        [Theory]
        [InlineData("街は静かに息をしている。", true)]
        [InlineData("  前後の空白は削られる  ", true)]
        [InlineData("", false)]
        [InlineData("   ", false)]
        [InlineData("改行\nを含む", false)]
        [InlineData("<b>タグ</b>", false)]
        public void NarrationSchema(string text, bool ok)
        {
            Assert.Equal(ok, SlmValidator.ValidateNarration(text).IsOk);
        }

        [Fact]
        public void NarrationLengthLimit()
        {
            Assert.True(SlmValidator.ValidateNarration(new string('あ', SlmValidator.MaxNarrationLength)).IsOk);
            Assert.False(SlmValidator.ValidateNarration(new string('あ', SlmValidator.MaxNarrationLength + 1)).IsOk);
            Assert.False(SlmValidator.ValidateNarration(null).IsOk);
        }

        [Theory]
        [InlineData("{\"axis\":4,\"direction\":\"down\"}", true)]
        [InlineData("{\"direction\":\"up\",\"axis\":15}", true)]
        [InlineData("{\"axis\":-1,\"direction\":\"none\"}", true)]
        [InlineData("{\"axis\":16,\"direction\":\"up\"}", false)]
        [InlineData("{\"axis\":-2,\"direction\":\"none\"}", false)]
        [InlineData("{\"axis\":3,\"direction\":\"none\"}", false)]
        [InlineData("{\"axis\":-1,\"direction\":\"up\"}", false)]
        [InlineData("{\"axis\":3,\"direction\":\"sideways\"}", false)]
        [InlineData("{\"axis\":\"3\",\"direction\":\"up\"}", false)]
        [InlineData("{\"axis\":3,\"direction\":\"up\",\"extra\":1}", false)]
        [InlineData("{\"axis\":3}", false)]
        [InlineData("axis 3 up", false)]
        [InlineData("", false)]
        public void HintSchema(string text, bool ok)
        {
            Assert.Equal(ok, SlmValidator.ValidateHint(text).IsOk);
        }

        [Fact]
        public void ValidHintIsKeptInCanonicalForm()
        {
            var r = SlmValidator.Validate(SlmKinds.Interpret, "{ \"direction\": \"up\", \"axis\": 15 }");
            Assert.True(r.IsOk);
            Assert.Equal("{\"axis\":15,\"direction\":\"up\"}", r.Value);
        }

        // ---- template provider (mock and fallback) ----

        [Fact]
        public void TemplateNarrationIsDeterministicAndValid()
        {
            var (e, s) = PlayedState();
            var provider = new TemplateSlmProvider(e);
            var req = SlmPrompts.ForNarration(s, e.Data);
            string a = provider.Generate(req).Value;
            string b = provider.Generate(SlmPrompts.ForNarration(s, e.Data)).Value;
            Assert.Equal(a, b);
            Assert.True(SlmValidator.ValidateNarration(a).IsOk, a);
            Assert.Contains("第2ターン", a);
        }

        [Fact]
        public void TemplateNarrationIsValidForRandomRuns()
        {
            Engine e = DefaultEngine();
            var provider = new TemplateSlmProvider(e);
            for (ulong seed = 1; seed <= 20; seed++)
            {
                GameState s = e.Reset((int)seed);
                foreach (var turn in PropertyTests.RandomRun(seed))
                {
                    if (s.RunEnded) break;
                    Submit(e, s, turn.ToArray());
                    string t = provider.Generate(SlmPrompts.ForNarration(s, e.Data)).Value;
                    Assert.True(SlmValidator.ValidateNarration(t).IsOk, "seed " + seed + ": " + t);
                }
            }
        }

        [Fact]
        public void TemplateInterpretationFollowsTheDictionary()
        {
            var provider = new TemplateSlmProvider(DefaultEngine());
            Assert.Equal("{\"axis\":4,\"direction\":\"down\"}", provider.Generate(SlmPrompts.ForInterpretation("インフラ予算削減")).Value);
            Assert.Equal("{\"axis\":-1,\"direction\":\"none\"}", provider.Generate(SlmPrompts.ForInterpretation("意味のない文章です")).Value);
        }

        [Fact]
        public void NarrationRequestIsASnapshotAndLeavesTheStateAlone()
        {
            var (e, s) = PlayedState();
            string before = StateSerializer.Hash(s);
            SlmRequest req = SlmPrompts.ForNarration(s, e.Data);
            req.State.W[0] = 999;
            req.State.Statutes.Clear();
            Assert.Equal(before, StateSerializer.Hash(s));
            Assert.Equal(req.Key, SlmPrompts.ForNarration(s, e.Data).Key);
        }

        // ---- service: guard, fallback, log ----

        [Fact]
        public async Task GoodAnswerFromThePrimaryIsUsed()
        {
            var (e, s) = PlayedState();
            var r = await Service(Fixed("モデルの描写。")).RunAsync(SlmPrompts.ForNarration(s, e.Data));
            Assert.True(r.IsOk);
            Assert.Equal("モデルの描写。", r.Value.Text);
            Assert.Equal(SlmSources.Primary, r.Value.Source);
            Assert.Null(r.Value.FallbackReason);
        }

        [Fact]
        public async Task FailingPrimaryFallsBack()
        {
            var (e, s) = PlayedState();
            var p = new FakeProvider { Handler = _ => Task.FromResult(Result<string>.Fail("x", "model not loaded")) };
            var r = await Service(p).RunAsync(SlmPrompts.ForNarration(s, e.Data));
            Assert.Equal(SlmSources.Fallback, r.Value.Source);
            Assert.Equal(SlmFallbackReasons.Error, r.Value.FallbackReason);
            Assert.Contains("第2ターン", r.Value.Text);
        }

        [Fact]
        public async Task ThrowingPrimaryFallsBack()
        {
            var (e, s) = PlayedState();
            var p = new FakeProvider { Handler = _ => throw new InvalidOperationException("boom") };
            var r = await Service(p).RunAsync(SlmPrompts.ForNarration(s, e.Data));
            Assert.Equal(SlmFallbackReasons.Error, r.Value.FallbackReason);
        }

        [Fact]
        public async Task SynchronouslyBlockingPrimaryCannotHoldTheCallerPastTheTimeout()
        {
            var (e, s) = PlayedState();
            var p = new FakeProvider { Handler = _ => { System.Threading.Thread.Sleep(1500); return Task.FromResult(Result<string>.Ok("遅い描写")); } };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = await Service(p, 150).RunAsync(SlmPrompts.ForNarration(s, e.Data));
            Assert.True(sw.ElapsedMilliseconds < 1000, "took " + sw.ElapsedMilliseconds + " ms");
            Assert.Equal(SlmFallbackReasons.Timeout, r.Value.FallbackReason);
            Assert.Equal(SlmSources.Fallback, r.Value.Source);
        }

        [Theory]
        [InlineData(SlmKinds.Narrate, "<script>")]
        [InlineData(SlmKinds.Narrate, "")]
        [InlineData(SlmKinds.Interpret, "{\"axis\":99,\"direction\":\"up\"}")]
        [InlineData(SlmKinds.Interpret, "軸4が下がると思います")]
        public async Task OutOfSchemaAnswerFallsBack(string kind, string answer)
        {
            var (e, s) = PlayedState();
            SlmRequest req = kind == SlmKinds.Narrate ? SlmPrompts.ForNarration(s, e.Data) : SlmPrompts.ForInterpretation("インフラ予算削減");
            var r = await Service(Fixed(answer)).RunAsync(req);
            Assert.Equal(SlmFallbackReasons.Invalid, r.Value.FallbackReason);
            Assert.True(SlmValidator.Validate(kind, r.Value.Text).IsOk);
        }

        [Fact]
        public async Task LogRecordsWhatThePlayerSaw()
        {
            var (e, s) = PlayedState();
            var service = Service(Fixed("描写A"));
            await service.RunAsync(SlmPrompts.ForNarration(s, e.Data));
            await service.RunAsync(SlmPrompts.ForInterpretation("インフラ予算削減"));
            var entries = service.Log.Entries();
            Assert.Equal(2, entries.Count);
            Assert.Equal("描写A", entries[0].Text);
            Assert.Equal(SlmKinds.Narrate, entries[0].Kind);
            Assert.Equal(SlmSources.Fallback, entries[1].Source); // "描写A" is not a valid hint
        }

        [Fact]
        public async Task ReplayReproducesTheRecordedAnswersExactly()
        {
            Engine e = DefaultEngine();
            GameState s = e.Reset(3);
            int n = 0;
            var model = new FakeProvider { Handler = r => Task.FromResult(r.Kind == SlmKinds.Narrate ? Result<string>.Ok("描写" + (++n)) : Result<string>.Ok("{\"axis\":0,\"direction\":\"up\"}")) };
            var recording = Service(model);
            var shown = new System.Collections.Generic.List<string>();
            foreach (var turn in PropertyTests.RandomRun(5).Take(4))
            {
                Submit(e, s, turn.ToArray());
                shown.Add((await recording.RunAsync(SlmPrompts.ForNarration(s, e.Data))).Value.Text);
                shown.Add((await recording.RunAsync(SlmPrompts.ForInterpretation(turn[0]))).Value.Text);
            }

            // Round trip through the text form, then replay against a model that would answer differently.
            var loaded = SlmLog.FromLines(recording.Log.ToLines());
            Assert.True(loaded.IsOk);
            var replay = Service(new ReplaySlmProvider(loaded.Value));
            Engine e2 = DefaultEngine();
            GameState s2 = e2.Reset(3);
            var again = new System.Collections.Generic.List<string>();
            foreach (var turn in PropertyTests.RandomRun(5).Take(4))
            {
                Submit(e2, s2, turn.ToArray());
                var a = await replay.RunAsync(SlmPrompts.ForNarration(s2, e2.Data));
                var b = await replay.RunAsync(SlmPrompts.ForInterpretation(turn[0]));
                Assert.Null(a.Value.FallbackReason);
                Assert.Null(b.Value.FallbackReason);
                again.Add(a.Value.Text);
                again.Add(b.Value.Text);
            }
            Assert.Equal(shown, again);
            Assert.Equal(StateSerializer.Hash(s), StateSerializer.Hash(s2));
        }

        [Fact]
        public async Task ReplayOfAnUnrecordedRequestFallsBack()
        {
            var (e, s) = PlayedState();
            var replay = Service(new ReplaySlmProvider(new SlmLog()));
            var r = await replay.RunAsync(SlmPrompts.ForNarration(s, e.Data));
            Assert.Equal(SlmFallbackReasons.Error, r.Value.FallbackReason);
        }

        [Fact]
        public void LogParsingRejectsGarbage()
        {
            Assert.False(SlmLog.FromLines(new[] { "not json" }).IsOk);
            Assert.False(SlmLog.FromLines(new[] { "{\"key\":\"k\"}" }).IsOk);
            Assert.True(SlmLog.FromLines(new string[0]).IsOk);
        }

        [Fact]
        public void CoreAndSlmStayApart()
        {
            // The core must not know about the model layer.
            string proj = File.ReadAllText(Path.Combine(RepoRoot, "src", "StatuteCity.Core", "StatuteCity.Core.csproj"));
            Assert.DoesNotContain("Slm", proj);
            foreach (string f in Directory.GetFiles(Path.Combine(RepoRoot, "src", "StatuteCity.Core"), "*.cs"))
            {
                Assert.DoesNotContain("StatuteCity.Slm", File.ReadAllText(f));
            }
        }

        // ---- bridge endpoints ----

        private sealed class Harness : IDisposable
        {
            public BridgeServer Server;
            public BridgeClient Client;
            private readonly string _dir;

            public Harness(Action<BridgeOptions> configure = null)
            {
                _dir = Path.Combine(Path.GetTempPath(), "sc-slm-test-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(_dir);
                var o = new BridgeOptions { BridgeJsonPath = Path.Combine(_dir, "bridge.json") };
                configure?.Invoke(o);
                Server = new BridgeServer(DefaultEngine(), o);
                Assert.True(Server.Start(new LockDispatcher(), null).IsOk);
                Client = new BridgeClient(Server.Port, Server.Token);
            }

            public void Dispose()
            {
                Client.Dispose();
                Server.Dispose();
                try { Directory.Delete(_dir, true); } catch (Exception) { }
            }
        }

        [Fact]
        public async Task NarrateAnswersAndDoesNotChangeTheState()
        {
            using var h = new Harness();
            await h.Client.Reset(11);
            var law = await h.Client.Law(new[] { "インフラ予算削減", "イノベーション支援" });
            string hash = law.Body.Get("stateHash").StringValue;
            var n = await h.Client.Narrate();
            Assert.True(n.Ok, n.ToString());
            Assert.Contains("第2ターン", n.Body.Get("narration").StringValue);
            Assert.Equal(SlmSources.Primary, n.Body.Get("source").StringValue); // the template is the primary when no model is set
            Assert.Equal(hash, n.Body.Get("stateHash").StringValue);
            Assert.Equal(hash, (await h.Client.State()).Body.Get("stateHash").StringValue);
        }

        [Fact]
        public async Task InterpretReturnsAHintAndValidatesTheBody()
        {
            using var h = new Harness();
            var ok = await h.Client.Interpret("インフラ予算削減");
            Assert.True(ok.Ok, ok.ToString());
            Assert.Equal(4, ok.Body.Get("hint").Get("axis").IntValue);
            Assert.Equal("down", ok.Body.Get("hint").Get("direction").StringValue);

            Assert.Equal(400, (await h.Client.Send(HttpMethod.Post, "/interpret", "{}")).Status);
            Assert.Equal(400, (await h.Client.Send(HttpMethod.Post, "/interpret", "nope")).Status);
            Assert.Equal(400, (await h.Client.Send(HttpMethod.Post, "/interpret", "{\"statute\":5}")).Status);
        }

        [Fact]
        public async Task SlmEndpointsNeedTheTokenAndTheRightMethod()
        {
            using var h = new Harness();
            Assert.Equal(401, (await h.Client.Send(HttpMethod.Post, "/narrate", null, "wrong")).Status);
            Assert.Equal(401, (await h.Client.Send(HttpMethod.Get, "/slmlog", null, "wrong")).Status);
            Assert.Equal(405, (await h.Client.Send(HttpMethod.Get, "/narrate", null)).Status);
            Assert.Equal(405, (await h.Client.Send(HttpMethod.Post, "/slmlog", null)).Status);
        }

        [Fact]
        public async Task SlowModelFallsBackWithinTheTimeoutAndTheBridgeStaysResponsive()
        {
            var slow = new FakeProvider { Handler = async _ => { await Task.Delay(3000); return Result<string>.Ok("遅い"); } };
            using var h = new Harness(o => { o.SlmProvider = slow; o.SlmTimeoutMs = 200; });
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var n = await h.Client.Narrate();
            Assert.True(sw.ElapsedMilliseconds < 2000, "took " + sw.ElapsedMilliseconds + " ms");
            Assert.Equal(SlmSources.Fallback, n.Body.Get("source").StringValue);
            Assert.Equal(SlmFallbackReasons.Timeout, n.Body.Get("fallbackReason").StringValue);
            Assert.True((await h.Client.Health()).Ok);
        }

        [Fact]
        public async Task SlmLogEndpointListsWhatWasShownAndCanBeReplayed()
        {
            using var h = new Harness();
            await h.Client.Law(new[] { "インフラ予算削減" });
            var first = (await h.Client.Narrate()).Body.Get("narration").StringValue;
            await h.Client.Interpret("インフラ予算削減");
            var log = await h.Client.SlmLog();
            Assert.True(log.Ok);
            var lines = log.Body.Get("lines").Items.Select(x => x.StringValue).ToList();
            Assert.Equal(2, lines.Count);
            var parsed = SlmLog.FromLines(lines);
            Assert.True(parsed.IsOk);
            Assert.Equal(first, parsed.Value.Entries()[0].Text);
        }

        [Fact]
        public async Task BatchSixStayGreenWithTheSlmLayerSwitchedOn()
        {
            using var h = new Harness();
            var files = Directory.GetFiles(Path.Combine(RepoRoot, "tests", "batch"), "*.json").OrderBy(f => f, StringComparer.Ordinal);
            foreach (string f in files)
            {
                var sc = Scenario.Parse(File.ReadAllText(f));
                Assert.True(sc.IsOk);
                var plain = await BatchRunner.RunScenario(h.Client, Path.GetFileName(f), sc.Value, "A", false);
                var withSlm = await BatchRunner.RunScenario(h.Client, Path.GetFileName(f), sc.Value, "A", true);
                Assert.True(plain.Ok, string.Join("; ", plain.Errors));
                Assert.True(withSlm.Ok, Path.GetFileName(f) + ": " + string.Join("; ", withSlm.Errors));
                Assert.Equal(plain.StateHash, withSlm.StateHash);
            }
        }
    }
}
