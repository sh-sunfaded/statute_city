using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using StatuteCity.Core;
using StatuteCity.Slm;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    /// <summary>W2 spec 2: the Gemini provider, prompt templates, response checks and the fallback tree. No test calls the network.</summary>
    public class GeminiSlmTests
    {
        private const string Key = "AIzaSy-TEST-KEY-0123456789";

        private sealed class FakeTransport : IHttpTransport
        {
            public readonly Queue<HttpReply> Replies = new Queue<HttpReply>();
            public readonly List<string> Urls = new List<string>();
            public readonly List<string> Keys = new List<string>();
            public readonly List<string> Bodies = new List<string>();
            public readonly List<int> Timeouts = new List<int>();
            public int Calls { get { return Urls.Count; } }

            public Task<HttpReply> PostJsonAsync(string url, string apiKey, string jsonBody, int timeoutMs)
            {
                Urls.Add(url);
                Keys.Add(apiKey);
                Bodies.Add(jsonBody);
                Timeouts.Add(timeoutMs);
                return Task.FromResult(Replies.Count > 0 ? Replies.Dequeue() : HttpReply.NoAnswer());
            }
        }

        private static HttpReply Ok(string text)
        {
            string quoted = JsonSerializer.Serialize(text);
            return new HttpReply { Status = 200, Body = "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":" + quoted + "}],\"role\":\"model\"},\"finishReason\":\"STOP\",\"avgLogprobs\":-0.23}],\"usageMetadata\":{\"totalTokenCount\":42}}" };
        }

        private static HttpReply Status(int code)
        {
            return new HttpReply { Status = code, Body = "{\"error\":{\"code\":" + code + ",\"message\":\"x\"}}" };
        }

        private static SlmPromptTemplates Templates()
        {
            return SlmPrompts.Templates;
        }

        private static GeminiSlmProvider Provider(FakeTransport t, List<int> waits = null, int budgetMs = 6000)
        {
            return new GeminiSlmProvider(Key, t, Templates(), budgetMs, ms => { if (waits != null) waits.Add(ms); return Task.CompletedTask; });
        }

        private static SlmService Service(ISlmProvider primary)
        {
            return new SlmService(primary, new TemplateSlmProvider(DefaultEngine()), 3000);
        }

        private static SlmRequest NarrateRequest()
        {
            Engine e = DefaultEngine();
            GameState s = e.Reset(7);
            Submit(e, s, "インフラ予算削減", "[期限:3]イノベーション支援");
            return SlmPrompts.ForNarration(s, e.Data);
        }

        // ---- templates ----

        [Fact]
        public void EmbeddedTemplatesMatchTheSpec()
        {
            SlmPromptTemplates t = Templates();
            Assert.Equal("gemini-3.5-flash-lite", t.Model);
            Assert.Equal("https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent", t.Url);
            Assert.Equal(6000, t.RequestTimeoutMs);
            Assert.Equal(new[] { 2000, 4000 }, t.BackoffMs);
            Assert.Equal(700, t.TemperatureMilli);
            Assert.Equal(900, t.TopPMilli);
            Assert.Equal(256, t.MaxOutputTokens);
            Assert.StartsWith("あなたは都市シミュレーションゲームの官僚です。", t.System);
        }

        [Fact]
        public void BrokenTemplateFileIsRejected()
        {
            Assert.False(SlmPromptTemplates.FromJson("{}").IsOk);
            Assert.False(SlmPromptTemplates.FromJson("not json").IsOk);
        }

        [Fact]
        public void NarrationPromptFillsEveryPlaceholder()
        {
            SlmRequest r = NarrateRequest();
            Assert.Contains("【現在のターン】2/20", r.Prompt);
            Assert.Contains("A(工業)指標:", r.Prompt);
            Assert.Contains("【投入された条文】インフラ予算削減／[期限:3]イノベーション支援", r.Prompt);
            Assert.DoesNotContain("{turn}", r.Prompt);
            Assert.DoesNotContain("{indA}", r.Prompt);
            Assert.DoesNotContain("{top3}", r.Prompt);
            Assert.DoesNotContain("{lawText}", r.Prompt);
            Assert.Equal(Templates().System, r.SystemPrompt);
        }

        [Fact]
        public void PromptIsAPureFunctionOfTheState()
        {
            Assert.Equal(NarrateRequest().Key, NarrateRequest().Key);
        }

        [Fact]
        public void BracesInAStatuteAreNotReadAsPlaceholders()
        {
            SlmRequest r = SlmPrompts.ForInterpretation("{turn}{indA}を禁止する");
            Assert.Contains("【条文】{turn}{indA}を禁止する", r.Prompt);
        }

        [Fact]
        public void InterpretationPromptListsTheAxesAndTheSchema()
        {
            SlmRequest r = SlmPrompts.ForInterpretation("増税する");
            Assert.Contains("0:財政", r.Prompt);
            Assert.Contains("15:科学技術", r.Prompt);
            Assert.Contains("{\"axis\":N,\"direction\":\"up|down|none\"}", r.Prompt);
        }

        // ---- request ----

        [Fact]
        public async Task RequestMatchesTheApiContract()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Ok("街は静かだ。"));
            var r = await Provider(t).GenerateAsync(NarrateRequest());
            Assert.True(r.IsOk, r.ToString());
            Assert.Equal("街は静かだ。", r.Value);
            Assert.Equal(Templates().Url, t.Urls[0]);
            Assert.Equal(Key, t.Keys[0]);
            Assert.Equal(6000, t.Timeouts[0]);
            using (JsonDocument d = JsonDocument.Parse(t.Bodies[0]))
            {
                JsonElement root = d.RootElement;
                JsonElement c = root.GetProperty("contents")[0];
                Assert.Equal("user", c.GetProperty("role").GetString());
                Assert.Contains("【タスク】描写", c.GetProperty("parts")[0].GetProperty("text").GetString());
                Assert.Equal(Templates().System, root.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString());
                JsonElement g = root.GetProperty("generationConfig");
                Assert.Equal(0.7, g.GetProperty("temperature").GetDouble(), 6);
                Assert.Equal(256, g.GetProperty("maxOutputTokens").GetInt32());
                Assert.Equal(0.9, g.GetProperty("topP").GetDouble(), 6);
            }
        }

        [Fact]
        public async Task TheKeyIsSentOnlyInTheHeaderValueNotInUrlOrBody()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Ok("街は静かだ。"));
            await Provider(t).GenerateAsync(NarrateRequest());
            Assert.DoesNotContain(Key, t.Urls[0]);
            Assert.DoesNotContain(Key, t.Bodies[0]);
        }

        // ---- 200 answers ----

        [Fact]
        public void TextIsTakenFromTheFirstPartOfTheFirstCandidate()
        {
            var r = GeminiSlmProvider.ExtractText("{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"一\"},{\"text\":\"二\"}]}},{\"content\":{\"parts\":[{\"text\":\"三\"}]}}]}");
            Assert.True(r.IsOk);
            Assert.Equal("一", r.Value);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("[]")]
        [InlineData("{}")]
        [InlineData("{\"candidates\":[]}")]
        [InlineData("{\"candidates\":[{\"finishReason\":\"SAFETY\"}]}")]
        [InlineData("{\"candidates\":[{\"content\":{\"parts\":[]}}]}")]
        [InlineData("{\"candidates\":[{\"content\":{\"parts\":[{\"inlineData\":{}}]}}]}")]
        [InlineData("{\"candidates\":[{\"content\":{\"parts\":[{\"text\":5}]}}]}")]
        public void AnswerWithoutTextFails(string body)
        {
            Assert.False(GeminiSlmProvider.ExtractText(body).IsOk);
        }

        [Fact]
        public void EscapesAndSurrogatePairsInTheAnswerSurvive()
        {
            var r = GeminiSlmProvider.ExtractText("{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"a\\n\\u3042\\ud83d\\ude00\\\"\"}]}}]}");
            Assert.True(r.IsOk);
            Assert.Equal("a\nあ😀\"", r.Value);
        }

        [Fact]
        public async Task SafetyBlockedAnswerFallsBackToTheTemplate()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(new HttpReply { Status = 200, Body = "{\"candidates\":[{\"finishReason\":\"SAFETY\"}]}" });
            var o = (await Service(Provider(t)).RunAsync(NarrateRequest())).Value;
            Assert.Equal(SlmSources.Fallback, o.Source);
            Assert.Equal(SlmFallbackReasons.Error, o.FallbackReason);
            Assert.Contains("第2ターン", o.Text);
        }

        // ---- HTTP errors and 429 backoff ----

        [Fact]
        public async Task A429IsRetriedAfterTwoSeconds()
        {
            var t = new FakeTransport();
            var waits = new List<int>();
            t.Replies.Enqueue(Status(429));
            t.Replies.Enqueue(Ok("街は静かだ。"));
            var r = await Provider(t, waits).GenerateAsync(NarrateRequest());
            Assert.True(r.IsOk);
            Assert.Equal(2, t.Calls);
            Assert.Equal(new[] { 2000 }, waits);
        }

        [Fact]
        public async Task TwoRetriesWaitTwoThenFourSeconds()
        {
            var t = new FakeTransport();
            var waits = new List<int>();
            t.Replies.Enqueue(Status(429));
            t.Replies.Enqueue(Status(429));
            t.Replies.Enqueue(Ok("街は静かだ。"));
            var r = await Provider(t, waits, budgetMs: 60000).GenerateAsync(NarrateRequest());
            Assert.True(r.IsOk);
            Assert.Equal(3, t.Calls);
            Assert.Equal(new[] { 2000, 4000 }, waits);
        }

        [Fact]
        public async Task ThreeRateLimitedAnswersGiveUpAfterTwoRetries()
        {
            var t = new FakeTransport();
            for (int i = 0; i < 5; i++) t.Replies.Enqueue(Status(429));
            var waits = new List<int>();
            var r = await Provider(t, waits, budgetMs: 60000).GenerateAsync(NarrateRequest());
            Assert.False(r.IsOk);
            Assert.Equal(3, t.Calls);
            Assert.Equal(2, waits.Count);
        }

        [Fact]
        public async Task RetryingStopsWhenTheNextWaitWouldPassTheBudget()
        {
            var t = new FakeTransport();
            for (int i = 0; i < 5; i++) t.Replies.Enqueue(Status(429));
            var waits = new List<int>();
            var r = await Provider(t, waits, budgetMs: 3000).GenerateAsync(NarrateRequest());
            Assert.False(r.IsOk);
            Assert.Equal(new[] { 2000 }, waits);   // the 2 s wait fits in 3 s, the 4 s wait does not
            Assert.Equal(2, t.Calls);
        }

        [Theory]
        [InlineData(400)]
        [InlineData(401)]
        [InlineData(403)]
        [InlineData(404)]
        [InlineData(500)]
        [InlineData(503)]
        public async Task OtherHttpErrorsFailAtOnceWithoutRetry(int code)
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Status(code));
            var waits = new List<int>();
            var r = await Provider(t, waits).GenerateAsync(NarrateRequest());
            Assert.False(r.IsOk);
            Assert.Equal(1, t.Calls);
            Assert.Empty(waits);
        }

        [Fact]
        public async Task OfflineFailsAtOnce()
        {
            var t = new FakeTransport();
            var r = await Provider(t).GenerateAsync(NarrateRequest());
            Assert.False(r.IsOk);
            Assert.Equal(1, t.Calls);
        }

        [Fact]
        public async Task ATransportThatThrowsDoesNotEscape()
        {
            var p = new GeminiSlmProvider(Key, new ThrowingTransport(), Templates());
            var r = await p.GenerateAsync(NarrateRequest());
            Assert.False(r.IsOk);
            Assert.DoesNotContain(Key, r.Error.Message);
        }

        private sealed class ThrowingTransport : IHttpTransport
        {
            public Task<HttpReply> PostJsonAsync(string url, string apiKey, string jsonBody, int timeoutMs)
            {
                throw new InvalidOperationException("boom " + apiKey);
            }
        }

        [Fact]
        public async Task WithoutAKeyNothingIsSent()
        {
            var t = new FakeTransport();
            var p = new GeminiSlmProvider("  ", t, Templates());
            Assert.False(GeminiSlmProvider.HasKey("  "));
            Assert.False(GeminiSlmProvider.HasKey(null));
            Assert.True(GeminiSlmProvider.HasKey(Key));
            Assert.False((await p.GenerateAsync(NarrateRequest())).IsOk);
            Assert.Equal(0, t.Calls);
        }

        // ---- validation through the service (spec 2.4) ----

        [Fact]
        public async Task GoodNarrationIsUsedAndLoggedAsPrimary()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Ok("工業地区は沈み、商業地区が息を吹き返した。"));
            var svc = Service(Provider(t));
            var o = (await svc.RunAsync(NarrateRequest())).Value;
            Assert.Equal(SlmSources.Primary, o.Source);
            Assert.Equal("工業地区は沈み、商業地区が息を吹き返した。", o.Text);
            Assert.Equal(1, svc.Log.Entries().Count);
        }

        [Fact]
        public async Task NarrationCountsCodePointsNotUtf16Units()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Ok(string.Concat(Enumerable.Repeat("😀", 200))));   // 200 characters, 400 UTF-16 units
            var o = (await Service(Provider(t)).RunAsync(NarrateRequest())).Value;
            Assert.Equal(SlmSources.Primary, o.Source);
        }

        [Fact]
        public async Task NarrationOf201CharactersFallsBack()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Ok(new string('あ', 201)));
            var o = (await Service(Provider(t)).RunAsync(NarrateRequest())).Value;
            Assert.Equal(SlmSources.Fallback, o.Source);
            Assert.Equal(SlmFallbackReasons.Invalid, o.FallbackReason);
        }

        [Theory]
        [InlineData("a<b")]
        [InlineData("a>b")]
        [InlineData("a\u0001b")]
        [InlineData("a\u007fb")]
        [InlineData("a\u0085b")]
        [InlineData("a\u009fb")]
        public async Task ForbiddenCharactersFallBack(string text)
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Ok(text));
            var o = (await Service(Provider(t)).RunAsync(NarrateRequest())).Value;
            Assert.Equal(SlmSources.Fallback, o.Source);
            Assert.Equal(SlmFallbackReasons.Invalid, o.FallbackReason);
        }

        [Fact]
        public async Task NarrationIsNotNormalized()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Ok("ＡＢＣ　ｱｲｳ"));   // full-width letters and half-width kana stay as they are
            var o = (await Service(Provider(t)).RunAsync(NarrateRequest())).Value;
            Assert.Equal("ＡＢＣ　ｱｲｳ", o.Text);
        }

        [Fact]
        public async Task ValidHintIsKept()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Ok("{\"axis\":0,\"direction\":\"up\"}"));
            var o = (await Service(Provider(t)).RunAsync(SlmPrompts.ForInterpretation("増税する"))).Value;
            Assert.Equal(SlmSources.Primary, o.Source);
            Assert.Equal("{\"axis\":0,\"direction\":\"up\"}", o.Text);
        }

        [Fact]
        public async Task HintWithAnExtraKeyIsAccepted()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Ok("{\"axis\":5,\"direction\":\"down\",\"reason\":\"x\"}"));
            var o = (await Service(Provider(t)).RunAsync(SlmPrompts.ForInterpretation("警察を減らす"))).Value;
            Assert.Equal(SlmSources.Primary, o.Source);
            Assert.Equal("{\"axis\":5,\"direction\":\"down\"}", o.Text);
        }

        [Theory]
        [InlineData("{\"axis\":99,\"direction\":\"up\"}")]
        [InlineData("{\"axis\":-2,\"direction\":\"down\"}")]
        [InlineData("{\"axis\":3,\"direction\":\"sideways\"}")]
        [InlineData("{\"axis\":3}")]
        [InlineData("{\"direction\":\"up\"}")]
        [InlineData("{\"axis\":-1,\"direction\":\"up\"}")]
        [InlineData("{\"axis\":3.5,\"direction\":\"up\"}")]
        [InlineData("[0,\"up\"]")]
        [InlineData("財政が上がります")]
        [InlineData("```json\n{\"axis\":0,\"direction\":\"up\"}\n```")]
        public async Task BadHintBecomesTheNeutralHint(string text)
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Ok(text));
            var o = (await Service(Provider(t)).RunAsync(SlmPrompts.ForInterpretation("増税する"))).Value;
            Assert.Equal("{\"axis\":-1,\"direction\":\"none\"}", o.Text);
            Assert.Equal(SlmSources.Fallback, o.Source);
            Assert.Equal(SlmFallbackReasons.Invalid, o.FallbackReason);
        }

        [Fact]
        public async Task HintFallsBackToTheTemplateWhenTheServiceFailsOutright()
        {
            var t = new FakeTransport();   // offline
            var o = (await Service(Provider(t)).RunAsync(SlmPrompts.ForInterpretation("増税する"))).Value;
            Assert.Equal(SlmSources.Fallback, o.Source);
            Assert.Equal(SlmFallbackReasons.Error, o.FallbackReason);
            Assert.Equal("{\"axis\":0,\"direction\":\"up\"}", o.Text);   // the keyword dictionary's answer
        }

        // ---- timeout, key secrecy, replay, determinism ----

        [Fact]
        public async Task ASlowModelIsCutOffAtTheServiceTimeout()
        {
            var svc = new SlmService(new SlowProvider(), new TemplateSlmProvider(DefaultEngine()), 200);
            var o = (await svc.RunAsync(NarrateRequest())).Value;
            Assert.Equal(SlmFallbackReasons.Timeout, o.FallbackReason);
        }

        private sealed class SlowProvider : ISlmProvider
        {
            public async Task<Result<string>> GenerateAsync(SlmRequest request)
            {
                await Task.Delay(5000);
                return Result<string>.Ok("遅い");
            }
        }

        [Fact]
        public async Task TheKeyNeverReachesTheOutcomeOrTheLog()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Status(500));
            t.Replies.Enqueue(Ok("街は静かだ。"));
            var svc = Service(Provider(t));
            var a = (await svc.RunAsync(NarrateRequest())).Value;
            var b = (await svc.RunAsync(SlmPrompts.ForInterpretation("増税する"))).Value;
            string all = string.Join("\n", svc.Log.ToLines()) + a.Text + b.Text + a.Key + b.Key + a.FallbackReason + b.FallbackReason;
            Assert.DoesNotContain(Key, all);
            Assert.DoesNotContain("AIza", all);
        }

        [Fact]
        public async Task ModelAnswersReplayWithoutTheModel()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Ok("工業地区は沈んだ。"));
            var svc = Service(Provider(t));
            var first = (await svc.RunAsync(NarrateRequest())).Value;

            var replay = new SlmService(new ReplaySlmProvider(svc.Log), new TemplateSlmProvider(DefaultEngine()), 3000);
            var again = (await replay.RunAsync(NarrateRequest())).Value;
            Assert.Equal(first.Text, again.Text);
            Assert.Equal(SlmSources.Primary, again.Source);
            Assert.Equal(1, t.Calls);
        }

        [Fact]
        public async Task TheModelDoesNotChangeGameState()
        {
            Engine e = DefaultEngine();
            GameState s = e.Reset(7);
            Submit(e, s, "増税する");
            string before = StateSerializer.Hash(s);
            var t = new FakeTransport();
            t.Replies.Enqueue(Ok("街は静かだ。"));
            t.Replies.Enqueue(Ok("{\"axis\":0,\"direction\":\"down\"}"));
            var svc = Service(Provider(t));
            await svc.RunAsync(SlmPrompts.ForNarration(s, e.Data));
            await svc.RunAsync(SlmPrompts.ForInterpretation("増税する"));
            Assert.Equal(before, StateSerializer.Hash(s));
        }

        // ---- runtime key changes and the outcome event (settings screen, toast) ----

        [Fact]
        public async Task WithoutAKeyTheTemplateAnswersAsPrimaryAndTheModelIsNotCalled()
        {
            var t = new FakeTransport();
            string key = "";
            var svc = Service(new SwitchableGeminiProvider(() => key, t, Templates(), new TemplateSlmProvider(DefaultEngine())));
            var o = (await svc.RunAsync(NarrateRequest())).Value;
            Assert.Equal(SlmSources.Primary, o.Source);
            Assert.Null(o.FallbackReason);
            Assert.Contains("第2ターン", o.Text);
            Assert.Equal(0, t.Calls);
        }

        [Fact]
        public async Task ASavedKeyIsUsedFromTheNextRequestAndAClearedKeyStopsIt()
        {
            var t = new FakeTransport();
            string key = "";
            var p = new SwitchableGeminiProvider(() => key, t, Templates(), new TemplateSlmProvider(DefaultEngine()));
            var svc = Service(p);
            Assert.False(p.HasKey);

            key = "  " + Key + "  ";
            Assert.True(p.HasKey);
            t.Replies.Enqueue(Ok("モデルの描写。"));
            var withKey = (await svc.RunAsync(NarrateRequest())).Value;
            Assert.Equal("モデルの描写。", withKey.Text);
            Assert.Equal(1, t.Calls);
            Assert.Equal(Key, t.Keys[0]);   // surrounding spaces are trimmed

            key = null;
            var cleared = (await svc.RunAsync(SlmPrompts.ForInterpretation("増税する"))).Value;
            Assert.Equal(SlmSources.Primary, cleared.Source);
            Assert.Equal(1, t.Calls);
        }

        [Fact]
        public async Task AKeySourceThatThrowsMeansNoKey()
        {
            var t = new FakeTransport();
            var p = new SwitchableGeminiProvider(() => throw new InvalidOperationException("x"), t, Templates(), new TemplateSlmProvider(DefaultEngine()));
            var o = (await Service(p).RunAsync(NarrateRequest())).Value;
            Assert.Equal(SlmSources.Primary, o.Source);
            Assert.Equal(0, t.Calls);
        }

        [Fact]
        public async Task EveryAnswerRaisesTheOutcomeEventWithItsSource()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Ok("モデルの描写。"));
            t.Replies.Enqueue(Status(500));
            var seen = new List<SlmOutcome>();
            var svc = Service(Provider(t));
            svc.OutcomeProduced += o => { lock (seen) seen.Add(o); };
            await svc.RunAsync(NarrateRequest());
            await svc.RunAsync(NarrateRequest());
            Assert.Equal(2, seen.Count);
            Assert.Equal(SlmSources.Primary, seen[0].Source);
            Assert.Equal(SlmSources.Fallback, seen[1].Source);
            Assert.Equal(SlmFallbackReasons.Error, seen[1].FallbackReason);
        }

        [Fact]
        public async Task AThrowingEventHandlerDoesNotBreakTheService()
        {
            var svc = Service(new TemplateSlmProvider(DefaultEngine()));
            svc.OutcomeProduced += o => throw new InvalidOperationException("ui bug");
            var r = await svc.RunAsync(NarrateRequest());
            Assert.True(r.IsOk);
            Assert.Equal(1, svc.Log.Entries().Count);
        }

        // ---- developer diagnostics ----

        [Fact]
        public async Task OutcomeDetailShowsFinishReasonAndTokenCountsButNeverTheKey()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(new HttpReply { Status = 200, Body = "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"街は静かだ。\"}]},\"finishReason\":\"STOP\"}],\"usageMetadata\":{\"promptTokenCount\":140,\"candidatesTokenCount\":9,\"thoughtsTokenCount\":30}}" });
            var o = (await Service(Provider(t)).RunAsync(NarrateRequest())).Value;
            Assert.Contains("http 200", o.Detail);
            Assert.Contains("finish=STOP", o.Detail);
            Assert.Contains("out=9", o.Detail);
            Assert.Contains("thoughts=30", o.Detail);
            Assert.DoesNotContain(Key, o.Detail);
        }

        [Fact]
        public async Task OutcomeDetailTellsWhyTheFallbackWasUsed()
        {
            var t = new FakeTransport();
            t.Replies.Enqueue(Status(403));
            var o = (await Service(Provider(t)).RunAsync(NarrateRequest())).Value;
            Assert.Equal(SlmSources.Fallback, o.Source);
            Assert.Contains("HTTP 403", o.Detail);

            var t2 = new FakeTransport();
            t2.Replies.Enqueue(Ok(new string('あ', 201)));
            var o2 = (await Service(Provider(t2)).RunAsync(NarrateRequest())).Value;
            Assert.Contains("longer than 200", o2.Detail);

            var slow = new SlmService(new SlowProvider(), new TemplateSlmProvider(DefaultEngine()), 200);
            var o3 = (await slow.RunAsync(NarrateRequest())).Value;
            Assert.Contains("no answer within 200 ms", o3.Detail);
        }
    }
}
