using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using StatuteCity.Bridge;
using StatuteCity.Core;
using StatuteCity.Testing;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    /// <summary>Inspection bridge (S2) tested in-process over real loopback HTTP.</summary>
    public class BridgeTests
    {
        private sealed class Harness : IDisposable
        {
            public BridgeServer Server;
            public BridgeClient Client;
            public string Dir;

            public Harness(IBridgeDispatcher dispatcher = null, IScreenshotProvider shots = null, Action<BridgeOptions> configure = null)
            {
                Dir = Path.Combine(Path.GetTempPath(), "sc-bridge-test-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Dir);
                var o = new BridgeOptions { BridgeJsonPath = Path.Combine(Dir, "bridge.json"), ScreenshotDirectory = Path.Combine(Dir, "shots") };
                configure?.Invoke(o);
                Server = new BridgeServer(DefaultEngine(), o);
                var r = Server.Start(dispatcher ?? new LockDispatcher(), shots);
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

        private sealed class FakeShots : IScreenshotProvider
        {
            public ScreenshotResult Result;
            public Task<ScreenshotResult> CaptureAsync(string path)
            {
                if (Result != null) return Task.FromResult(Result);
                File.WriteAllBytes(path, new byte[] { 0x89, 0x50, 0x4E, 0x47 });
                return Task.FromResult(new ScreenshotResult { Ok = true, Path = path, Width = 640, Height = 360, Bytes = 4 });
            }
        }

        private sealed class StuckDispatcher : IBridgeDispatcher
        {
            public Task<T> Invoke<T>(Func<T> work) { return new TaskCompletionSource<T>().Task; }
        }

        [Fact]
        public async Task BridgeJsonIsWrittenAndRemoved()
        {
            string path;
            using (var h = new Harness())
            {
                path = Path.Combine(h.Dir, "bridge.json");
                var c = BridgeClient.FromBridgeJson(path);
                Assert.True(c.IsOk);
                Assert.Equal(h.Server.Port, c.Value.Port);
                Assert.Equal(h.Server.Token, c.Value.Token);
                Assert.Equal(64, h.Server.Token.Length);
                Assert.True((await c.Value.Health()).Ok);
                c.Value.Dispose();
                h.Server.Stop();
                Assert.False(File.Exists(path));
            }
        }

        [Theory]
        [InlineData(null)]
        [InlineData("wrong")]
        public async Task EveryEndpointRequiresTheToken(string token)
        {
            using var h = new Harness();
            foreach (var (m, p) in new[] { (HttpMethod.Get, "/health"), (HttpMethod.Get, "/state"), (HttpMethod.Post, "/law"), (HttpMethod.Post, "/reset?seed=1"), (HttpMethod.Post, "/screenshot"), (HttpMethod.Get, "/log"), (HttpMethod.Get, "/nope") })
            {
                BridgeResponse r;
                if (token == null)
                {
                    using var raw = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:" + h.Server.Port) };
                    var resp = await raw.SendAsync(new HttpRequestMessage(m, p));
                    r = new BridgeResponse { Status = (int)resp.StatusCode };
                    Assert.Contains("Bearer", resp.Headers.WwwAuthenticate.ToString());
                }
                else
                {
                    r = await h.Client.Send(m, p, null, token);
                }
                Assert.Equal(401, r.Status);
            }
        }

        [Fact]
        public async Task HealthReportsReady()
        {
            using var h = new Harness(configure: o => o.InitialSeed = 77);
            var r = await h.Client.Health();
            Assert.Equal(200, r.Status);
            Assert.Equal("ready", r.Body.Get("status").StringValue);
            Assert.Equal(77, r.Body.Get("seed").IntValue);
            Assert.Equal(1, r.Body.Get("turn").IntValue);
            Assert.False(r.Body.Get("screenshot").BoolValue);
        }

        [Fact]
        public async Task ResetLawStateFlow()
        {
            using var h = new Harness();
            var reset = await h.Client.Reset(42);
            Assert.True(reset.Ok);
            Assert.Equal(42, reset.Body.Get("state").Get("seed").IntValue);

            var law = await h.Client.Law(new[] { "公共交通を整備する", "子育て支援を拡充する" });
            Assert.True(law.Ok, law.ToString());
            var rep = law.Body.Get("report");
            Assert.Equal(1, rep.Get("turn").IntValue);
            Assert.Equal(2, rep.Get("rules").Items.Count);
            Assert.Equal(250, rep.Get("deltaAxis").Items[4].IntValue);

            var st = await h.Client.State();
            Assert.True(st.Ok);
            Assert.Equal(law.Body.Get("stateHash").StringValue, st.Body.Get("stateHash").StringValue);
            Assert.Equal(ScenarioChecker.Hash(st.Body.Get("state")), st.Body.Get("stateHash").StringValue);
            Assert.Equal(2, st.Body.Get("validCount").IntValue);
            Assert.Equal(1, st.Body.Get("lastReport").Get("turn").IntValue);

            // Same as running the core directly.
            var e = DefaultEngine();
            var s = e.Reset(42);
            Submit(e, s, "公共交通を整備する", "子育て支援を拡充する");
            Assert.Equal(StateSerializer.Hash(s), st.Body.Get("stateHash").StringValue);

            await h.Client.Reset(42);
            Assert.Equal(JsonKind.Null, (await h.Client.State()).Body.Get("lastReport").Kind);
        }

        [Theory]
        [InlineData(null, "query parameter seed")]
        [InlineData("abc", "32-bit")]
        [InlineData("99999999999", "32-bit")]
        public async Task ResetRejectsBadSeed(string seed, string message)
        {
            using var h = new Harness();
            var r = await h.Client.Send(HttpMethod.Post, seed == null ? "/reset" : "/reset?seed=" + seed, null);
            Assert.Equal(400, r.Status);
            Assert.Equal(ErrorCodes.InvalidInput, r.ErrorCode);
            Assert.Contains(message, r.Raw);
        }

        [Fact]
        public async Task ResetAcceptsNegativeSeed()
        {
            using var h = new Harness();
            Assert.True((await h.Client.Reset(-5)).Ok);
            Assert.Equal(-5, (await h.Client.State()).Body.Get("state").Get("seed").IntValue);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("{}")]
        [InlineData("{\"statutes\":[]}")]
        [InlineData("{\"statutes\":[1]}")]
        [InlineData("{\"statutes\":[\"   \"]}")]
        [InlineData("{\"statutes\":\"警察\"}")]
        public async Task LawRejectsBadInputWith400AndKeepsState(string body)
        {
            using var h = new Harness();
            string before = (await h.Client.State()).Body.Get("stateHash").StringValue;
            var r = await h.Client.Send(HttpMethod.Post, "/law", body);
            Assert.Equal(400, r.Status);
            Assert.Equal(ErrorCodes.InvalidInput, r.ErrorCode);
            Assert.False(r.Body.Get("ok").BoolValue);
            Assert.Equal(before, (await h.Client.State()).Body.Get("stateHash").StringValue);
        }

        [Fact]
        public async Task LawLimitsSizes()
        {
            using var h = new Harness(configure: o => { o.MaxStatutesPerTurn = 3; o.MaxStatuteLength = 10; });
            Assert.Equal(400, (await h.Client.Law(new[] { "a", "b", "c", "d" })).Status);
            Assert.Equal(400, (await h.Client.Law(new[] { new string('あ', 11) })).Status);
            Assert.True((await h.Client.Law(new[] { "a", "b", "c" })).Ok);
        }

        [Fact]
        public async Task LawAfterRunEndIs400RunEnded()
        {
            using var h = new Harness();
            for (int i = 0; i < 4; i++) Assert.True((await h.Client.Law(new[] { "監視カメラを設置する" })).Ok); // 250, 475, 677, 859
            var st = await h.Client.State();
            Assert.True(st.Body.Get("state").Get("runEnded").BoolValue);
            var r = await h.Client.Law(new[] { "警察" });
            Assert.Equal(400, r.Status);
            Assert.Equal(ErrorCodes.RunEnded, r.ErrorCode);
        }

        [Fact]
        public async Task WrongMethodIs405AndUnknownPathIs404()
        {
            using var h = new Harness();
            var r = await h.Client.Send(HttpMethod.Get, "/law", null);
            Assert.Equal(405, r.Status);
            Assert.Equal(405, (await h.Client.Send(HttpMethod.Get, "/reset?seed=1", null)).Status);
            Assert.Equal(405, (await h.Client.Send(HttpMethod.Post, "/state", "{}")).Status);
            Assert.Equal(404, (await h.Client.Send(HttpMethod.Get, "/health/", null)).Status);
        }

        [Fact]
        public async Task ScreenshotIs503WithoutProvider()
        {
            using var h = new Harness();
            var r = await h.Client.Screenshot();
            Assert.Equal(503, r.Status);
            Assert.Equal(ScreenshotResult.Unavailable, r.ErrorCode);
        }

        [Fact]
        public async Task ScreenshotUsesProvider()
        {
            var shots = new FakeShots();
            using var h = new Harness(shots: shots);
            var r = await h.Client.Screenshot();
            Assert.True(r.Ok, r.ToString());
            string path = r.Body.Get("path").StringValue;
            Assert.True(File.Exists(path));
            Assert.EndsWith("shot-0001.png", path, StringComparison.Ordinal);
            Assert.Equal(640, r.Body.Get("width").IntValue);

            shots.Result = ScreenshotResult.Fail(ScreenshotResult.Unavailable, "no graphics device");
            Assert.Equal(503, (await h.Client.Screenshot()).Status);
            shots.Result = ScreenshotResult.Fail("capture_failed", "boom");
            Assert.Equal(500, (await h.Client.Screenshot()).Status);
        }

        [Fact]
        public async Task LogReturnsTail()
        {
            using var h = new Harness();
            await h.Client.Reset(3);
            await h.Client.Law(new[] { "警察" });
            var r = await h.Client.Log(2);
            Assert.True(r.Ok);
            var lines = r.Body.Get("lines").Items.Select(x => x.StringValue).ToArray();
            Assert.Equal(2, lines.Length);
            Assert.Contains("law: turn 1", lines[0]);
            Assert.Contains("POST /law 200", lines[1]);
            Assert.DoesNotContain(h.Server.Token, (await h.Client.Log(1000)).Raw);
            Assert.Equal(400, (await h.Client.Send(HttpMethod.Get, "/log?tail=0", null)).Status);
            Assert.Equal(400, (await h.Client.Send(HttpMethod.Get, "/log?tail=x", null)).Status);
        }

        [Fact]
        public async Task StuckGameThreadGives503()
        {
            using var h = new Harness(new StuckDispatcher(), configure: o => o.DispatchTimeoutMs = 200);
            var r = await h.Client.Health();
            Assert.Equal(503, r.Status);
            Assert.Equal("game_thread_timeout", r.ErrorCode);
        }

        [Fact]
        public async Task ConcurrentLawsAreSerialized()
        {
            using var h = new Harness();
            var tasks = Enumerable.Range(0, 12).Select(i => h.Client.Law(new[] { Filler(i) })).ToArray();
            BridgeResponse[] results;
            try { results = await Task.WhenAll(tasks); }
            catch (Exception ex) { throw new Exception(string.Join("\n", h.Server.Log.Tail(60)), ex); }
            Assert.All(results, r => Assert.True(r.Ok));
            var turns = results.Select(r => (int)r.Body.Get("report").Get("turn").IntValue).OrderBy(x => x).ToArray();
            Assert.Equal(Enumerable.Range(1, 12).ToArray(), turns);
            var st = (await h.Client.State()).Body.Get("state");
            Assert.Equal(13, st.Get("turn").IntValue);
            Assert.Equal(12, st.Get("statutes").Items.Count);
        }

        [Fact]
        public async Task IdleConnectionsDoNotBlockOtherRequests()
        {
            using var h = new Harness(configure: o => o.ReadTimeoutMs = 1500);
            // Many clients that connect and never send must not hold up real requests.
            var idle = Enumerable.Range(0, 64).Select(_ => new TcpClient("127.0.0.1", h.Server.Port)).ToList();
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => h.Client.Health()));
                Assert.All(results, r => Assert.True(r.Ok));
                Assert.True(sw.ElapsedMilliseconds < 1000, "requests waited " + sw.ElapsedMilliseconds + " ms");

                // The idle connections are closed by the server after the read timeout.
                var s = idle[0].GetStream();
                s.ReadTimeout = 5000;
                Assert.Equal(0, s.Read(new byte[1], 0, 1));
            }
            finally
            {
                foreach (var c in idle) c.Dispose();
            }
        }

        [Fact]
        public async Task OversizedBodyIs413()
        {
            using var h = new Harness(configure: o => o.MaxBodyBytes = 100);
            var r = await h.Client.Law(new[] { new string('a', 200) });
            Assert.Equal(413, r.Status);
        }

        [Fact]
        public void MalformedAndChunkedRequestsAre400()
        {
            using var h = new Harness();
            Assert.StartsWith("HTTP/1.1 400", RawRequest(h.Server.Port, "garbage\r\n\r\n"));
            Assert.StartsWith("HTTP/1.1 400", RawRequest(h.Server.Port,
                "POST /law HTTP/1.1\r\nHost: x\r\nAuthorization: Bearer " + h.Server.Token + "\r\nTransfer-Encoding: chunked\r\n\r\n0\r\n\r\n"));
            Assert.StartsWith("HTTP/1.1 400", RawRequest(h.Server.Port,
                "GET /log?tail=%zz HTTP/1.1\r\nAuthorization: Bearer " + h.Server.Token + "\r\n\r\n"));
        }

        [Fact]
        public void ExpectContinueIsHonoured()
        {
            using var h = new Harness();
            string body = "{\"statutes\":[\"警察\"]}";
            int len = Encoding.UTF8.GetByteCount(body);
            string resp = RawRequest(h.Server.Port,
                "POST /law HTTP/1.1\r\nHost: x\r\nauthorization: bearer " + h.Server.Token + "\r\nContent-Length: " + len + "\r\nExpect: 100-continue\r\n\r\n" + body);
            Assert.StartsWith("HTTP/1.1 100 Continue\r\n\r\nHTTP/1.1 200", resp);
        }

        private static string RawRequest(int port, string request)
        {
            using var c = new TcpClient("127.0.0.1", port);
            var s = c.GetStream();
            byte[] b = Encoding.UTF8.GetBytes(request);
            s.Write(b, 0, b.Length);
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return Encoding.UTF8.GetString(ms.ToArray());
        }

        [Fact]
        public void SecondServerOnSamePortFails()
        {
            using var h = new Harness();
            using var other = new BridgeServer(DefaultEngine(), new BridgeOptions { Port = h.Server.Port });
            var r = other.Start(new LockDispatcher(), null);
            Assert.False(r.IsOk);
        }

        [Fact]
        public async Task Restore_HugeLegacyStateVersionOutsideIntRange_IsRejectedWithoutMutation()
        {
            using var h = new Harness();
            var r0 = await h.Client.Law(new[] { "警察" });
            Assert.True(r0.Ok, r0.ToString());
            string before = (await h.Client.State()).Body.Get("stateHash").StringValue;
            string stateField = StateSerializer.ToCanonicalJson(h.Server.Session.State);
            string raw = "{\"rulesetId\":\"legacy-3zone-v1\",\"stateVersion\":4294967297,\"state\":" + stateField + "}";
            var r = await h.Client.Send(HttpMethod.Post, "/restore", raw);
            Assert.Equal(400, r.Status);
            Assert.Equal("state_version_mismatch", r.ErrorCode);
            Assert.Equal(before, (await h.Client.State()).Body.Get("stateHash").StringValue);
        }

        [Fact]
        public void BridgeSourcesHaveNoUnityDependency()
        {
            foreach (string f in Directory.GetFiles(Path.Combine(RepoRoot, "src", "StatuteCity.Bridge"), "*.cs"))
            {
                Assert.DoesNotContain("UnityEngine", File.ReadAllText(f), StringComparison.Ordinal);
            }
            string proj = File.ReadAllText(Path.Combine(RepoRoot, "src", "StatuteCity.Bridge", "StatuteCity.Bridge.csproj"));
            Assert.Contains("<TargetFramework>netstandard2.1</TargetFramework>", proj, StringComparison.Ordinal);
            Assert.Contains("<LangVersion>9</LangVersion>", proj, StringComparison.Ordinal);
        }
    }

    /// <summary>The S2 DoD path: all six batch scenarios through the bridge, scenario 6 in two separate host processes.</summary>
    public class BridgeBatchTests
    {
        [Fact]
        public async Task AllBatchScenariosAreGreenThroughTheBridge()
        {
            string host = Path.Combine(AppContext.BaseDirectory, "StatuteCity.BridgeHost.dll");
            Assert.True(File.Exists(host));
            var o = new BatchOptions
            {
                ScenarioDirectory = Path.Combine(RepoRoot, "tests", "batch"),
                Launch = new System.Collections.Generic.List<string> { "dotnet", host, "--bridge-json", "{bridgeJson}" },
                WorkDirectory = Path.Combine(Path.GetTempPath(), "sc-batch-" + Guid.NewGuid().ToString("N")),
                StartupTimeout = TimeSpan.FromSeconds(60),
            };
            BatchReport report = await BatchRunner.Run(o);
            Assert.True(report.Ok, report.Summary());
            Assert.Equal(9, report.Scenarios.Count); // 8 in process A + scenario 6 again in process B
            Assert.Equal(2, report.Scenarios.Count(s => s.File == "06-reproducible.json"));
            Assert.Equal("unavailable", report.ScreenshotStatus); // headless host has no graphics device
        }

        [Fact]
        public async Task RequireScreenshotFailsOnHeadlessHost()
        {
            string host = Path.Combine(AppContext.BaseDirectory, "StatuteCity.BridgeHost.dll");
            var o = new BatchOptions
            {
                ScenarioDirectory = Path.Combine(RepoRoot, "tests", "batch"),
                Launch = new System.Collections.Generic.List<string> { "dotnet", host, "--bridge-json", "{bridgeJson}" },
                WorkDirectory = Path.Combine(Path.GetTempPath(), "sc-batch-" + Guid.NewGuid().ToString("N")),
                RequireScreenshot = true,
            };
            BatchReport report = await BatchRunner.Run(o);
            Assert.False(report.Ok);
            Assert.True(report.Scenarios.All(s => s.Ok));
        }

        private sealed class TamperingProxy : IDisposable
        {
            private readonly BridgeServer _real;
            private readonly MiniHttpServer _fake;
            private readonly BridgeClient _client;
            private readonly bool _tamperFirstLaw;
            private readonly bool _dropFirstLawHash;
            private int _lawCount;

            public TamperingProxy(string bridgeJsonPath, bool tamperFirstLaw, bool dropFirstLawHash = false)
            {
                _tamperFirstLaw = tamperFirstLaw;
                _dropFirstLawHash = dropFirstLawHash;
                _real = new BridgeServer(DefaultEngine(), new BridgeOptions());
                var started = _real.Start(new LockDispatcher(), null);
                Assert.True(started.IsOk, started.IsOk ? "" : started.Error.ToString());
                _client = new BridgeClient(_real.Port, _real.Token);
                var options = new BridgeOptions { Token = "proxy-token" };
                _fake = new MiniHttpServer(options, new BridgeLog(100), Handle);
                string err = _fake.Start(0);
                Assert.Null(err);
                Assert.Null(BridgeFile.Write(bridgeJsonPath, _fake.Port, options.Token));
            }

            private async Task<HttpResponseData> Handle(HttpRequestData req)
            {
                string path = req.Path;
                if (req.Query.Count > 0)
                {
                    var parts = new System.Collections.Generic.List<string>();
                    foreach (var kv in req.Query) parts.Add(kv.Key + "=" + kv.Value);
                    path += "?" + string.Join("&", parts);
                }
                string body = req.Body == null || req.Body.Length == 0 ? null : new UTF8Encoding(false).GetString(req.Body);
                HttpMethod method = string.Equals(req.Method, "POST", StringComparison.Ordinal) ? HttpMethod.Post : HttpMethod.Get;
                BridgeResponse resp = await _client.Send(method, path, body).ConfigureAwait(false);
                string raw = resp.Raw ?? "";
                if ((_tamperFirstLaw || _dropFirstLawHash) && string.Equals(req.Path, "/law", StringComparison.Ordinal) && _lawCount++ == 0)
                {
                    const string key = "\"stateHash\":\"";
                    int p = raw.IndexOf(key, StringComparison.Ordinal);
                    if (p >= 0)
                    {
                        int start = p + key.Length;
                        if (_dropFirstLawHash)
                        {
                            int valueEnd = raw.IndexOf('"', start);
                            int comma = p > 0 && raw[p - 1] == ',' ? p - 1 : p;
                            if (valueEnd > start)
                            {
                                int end = valueEnd + 1;
                                if (raw[p - 1] == ',') raw = raw.Substring(0, comma) + raw.Substring(end);
                                else raw = raw.Substring(0, comma) + raw.Substring(end);
                            }
                        }
                        else if (start + 64 <= raw.Length)
                        {
                            raw = raw.Substring(0, start) + new string('0', 64) + raw.Substring(start + 64);
                        }
                    }
                }
                return new HttpResponseData { Status = resp.Status, Body = new UTF8Encoding(false).GetBytes(raw) };
            }

            public void Dispose()
            {
                _client.Dispose();
                _fake.Dispose();
                _real.Dispose();
            }
        }

        [Fact]
        public async Task SeparateProcessComparison_DetectsIntermediateTurnHashMismatch()
        {
            string dir = Path.Combine(Path.GetTempPath(), "sc-t5-mid-" + Guid.NewGuid().ToString("N"));
            string scenDir = Path.Combine(dir, "scenarios");
            Directory.CreateDirectory(scenDir);
            try
            {
                File.Copy(Path.Combine(TestSupport.RepoRoot, "tests", "batch", "06-reproducible.json"), Path.Combine(scenDir, "06-reproducible.json"));
                string bridgeJson = Path.Combine(dir, "proxy.json");
                using var proxy = new TamperingProxy(bridgeJson, true);
                string host = Path.Combine(AppContext.BaseDirectory, "StatuteCity.BridgeHost.dll");
                var o = new BatchOptions
                {
                    ScenarioDirectory = scenDir,
                    AttachBridgeJson = bridgeJson,
                    Launch = new System.Collections.Generic.List<string> { "dotnet", host, "--bridge-json", "{bridgeJson}" },
                    WorkDirectory = dir,
                    TakeScreenshot = false,
                    StartupTimeout = TimeSpan.FromSeconds(30),
                };
                BatchReport report = await BatchRunner.Run(o);
                var allErrors = report.Scenarios.SelectMany(x => x.Errors).ToList();
                Assert.Contains(allErrors, e => e.Contains("turn 1") && e.Contains("stateHash"));
                Assert.False(report.Ok);
                var a = report.Scenarios.First(x => x.Process == "A");
                var b = report.Scenarios.First(x => x.Process == "B");
                Assert.Equal(a.StateHash, b.StateHash); // only the intermediate /law response was tampered
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }

        [Fact]
        public async Task BatchRunner_RejectsMissingTurnHash()
        {
            string dir = Path.Combine(Path.GetTempPath(), "sc-t5-missing-" + Guid.NewGuid().ToString("N"));
            string scenDir = Path.Combine(dir, "scenarios");
            Directory.CreateDirectory(scenDir);
            try
            {
                File.Copy(Path.Combine(TestSupport.RepoRoot, "tests", "batch", "01-normal.json"), Path.Combine(scenDir, "01-normal.json"));
                string bridgeJson = Path.Combine(dir, "proxy.json");
                using var proxy = new TamperingProxy(bridgeJson, false, true);
                var o = new BatchOptions
                {
                    ScenarioDirectory = scenDir,
                    AttachBridgeJson = bridgeJson,
                    WorkDirectory = dir,
                    TakeScreenshot = false,
                };
                BatchReport report = await BatchRunner.Run(o);
                Assert.False(report.Ok);
                var errors = report.Scenarios.SelectMany(x => x.Errors).ToList();
                Assert.Contains(errors, e => e.Contains("turn 1") && e.Contains("stateHash"));
                Assert.Equal(3, report.Scenarios[0].StateHashes.Count);
                Assert.Equal("", report.Scenarios[0].StateHashes[0]);
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }

        [Fact]
        public void BatchRunner_RejectsDifferentTurnHashCounts()
        {
            var m = typeof(BatchRunner).GetMethod("CompareStateHashSets", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(m);
            var a = new ScenarioOutcome { Process = "A", StateHashes = new System.Collections.Generic.List<string> { "a" } };
            var b = new ScenarioOutcome { Process = "B", StateHashes = new System.Collections.Generic.List<string> { "a", "b" } };
            m.Invoke(null, new object[] { a, b });
            Assert.Contains(b.Errors, e => e.Contains("count differs"));
        }

        [Fact]
        public async Task BatchReport_ContainsEveryTurnStateHash()
        {
            string dir = Path.Combine(Path.GetTempPath(), "sc-t5-list-" + Guid.NewGuid().ToString("N"));
            string scenDir = Path.Combine(dir, "scenarios");
            Directory.CreateDirectory(scenDir);
            try
            {
                File.Copy(Path.Combine(TestSupport.RepoRoot, "tests", "batch", "01-normal.json"), Path.Combine(scenDir, "01-normal.json"));
                string bridgeJson = Path.Combine(dir, "proxy.json");
                using var proxy = new TamperingProxy(bridgeJson, false);
                var o = new BatchOptions
                {
                    ScenarioDirectory = scenDir,
                    AttachBridgeJson = bridgeJson,
                    WorkDirectory = dir,
                    TakeScreenshot = false,
                };
                BatchReport report = await BatchRunner.Run(o);
                Assert.True(report.Ok, report.Summary());
                JsonValue json = report.ToJson();
                JsonValue first = json.Get("scenarios").Items[0];
                Assert.Equal("normal", first.Get("name").StringValue);
                JsonValue hashes = first.Get("stateHashes");
                Assert.NotNull(hashes);
                Assert.Equal(JsonKind.Array, hashes.Kind);
                Assert.Equal(3, hashes.Items.Count);
                foreach (JsonValue h in hashes.Items)
                {
                    Assert.Equal(JsonKind.String, h.Kind);
                    Assert.Equal(64, h.StringValue.Length);
                }
                Assert.Equal(first.Get("stateHash").StringValue, hashes.Items[2].StringValue);
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }

        [Fact]
        public async Task BrokenExpectationIsReported()
        {
            string dir = Path.Combine(Path.GetTempPath(), "sc-batch-bad-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "x.json"), "{\"name\":\"x\",\"seed\":1,\"turns\":[[\"警察\"]],\"expect\":{\"turn\":5,\"stateHash\":\"00\"}}");
            string host = Path.Combine(AppContext.BaseDirectory, "StatuteCity.BridgeHost.dll");
            var o = new BatchOptions
            {
                ScenarioDirectory = dir,
                Launch = new System.Collections.Generic.List<string> { "dotnet", host, "--bridge-json", "{bridgeJson}" },
                WorkDirectory = dir,
                TakeScreenshot = false,
            };
            BatchReport report = await BatchRunner.Run(o);
            Assert.False(report.Ok);
            Assert.Equal(2, report.Scenarios[0].Errors.Count);
        }
    }
}
