using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using StatuteCity.Core;
using StatuteCity.Slm;

namespace StatuteCity.Bridge
{
    /// <summary>
    /// Endpoints of the inspection bridge (design v0.6 6):
    ///   GET  /health                 liveness (also proves the game thread is responsive)
    ///   GET  /state                  canonical state + state hash + last interpretation result
    ///   POST /law                    {"statutes":["...", ...]} = one turn
    ///   POST /reset?seed=N           new run
    ///   POST /screenshot             PNG capture (503 when no graphics device)
    ///   GET  /log?tail=N             last N log lines
    ///   POST /narrate                SLM description of the current state (never changes the state)
    ///   POST /interpret              {"statute":"..."} SLM interpretation hint (advisory, never applied)
    ///   GET  /slmlog                 answers shown so far, one JSON object per line (replay log)
    /// Every endpoint needs "Authorization: Bearer &lt;token&gt;". Errors are {"ok":false,"error":{"code","message"}}.
    /// Status codes: 200, 400 (bad input), 401 (auth), 404, 405, 413, 500 (bug), 503 (not ready / no graphics).
    /// </summary>
    public sealed class BridgeRouter
    {
        private readonly BridgeSession _session;
        private readonly IBridgeDispatcher _dispatcher;
        private readonly IScreenshotProvider _screenshots;
        private readonly BridgeOptions _options;
        private readonly BridgeLog _log;
        private readonly string _token;
        private readonly SlmService _slm;
        private int _shotSeq;

        public BridgeRouter(BridgeSession session, IBridgeDispatcher dispatcher, IScreenshotProvider screenshots, BridgeOptions options, BridgeLog log, string token, SlmService slm)
        {
            _slm = slm;
            _session = session;
            _dispatcher = dispatcher;
            _screenshots = screenshots;
            _options = options;
            _log = log;
            _token = token;
        }

        public async Task<HttpResponseData> Handle(HttpRequestData req)
        {
            var sw = Stopwatch.StartNew();
            HttpResponseData resp;
            try
            {
                resp = await Route(req).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                resp = Error(500, ErrorCodes.Internal, ex.GetType().Name + ": " + ex.Message);
            }
            _log.Write(req.Method + " " + req.Path + " " + resp.Status + " " + sw.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + "ms");
            return resp;
        }

        private Task<HttpResponseData> Route(HttpRequestData req)
        {
            if (!Authorized(req))
            {
                var r = Error(401, "unauthorized", "missing or invalid bearer token");
                r.ExtraHeaders.Add(new KeyValuePair<string, string>("WWW-Authenticate", "Bearer"));
                return Task.FromResult(r);
            }
            switch (req.Path)
            {
                case "/health": return Only(req, "GET", Health);
                case "/state": return Only(req, "GET", State);
                case "/law": return Only(req, "POST", Law);
                case "/reset": return Only(req, "POST", Reset);
                case "/restore": return Only(req, "POST", Restore);
                case "/screenshot": return Only(req, "POST", Screenshot);
                case "/log": return Only(req, "GET", Log);
                case "/narrate": return Only(req, "POST", Narrate);
                case "/interpret": return Only(req, "POST", Interpret);
                case "/slmlog": return Only(req, "GET", SlmLog);
                default: return Task.FromResult(Error(404, "not_found", "unknown endpoint " + req.Path));
            }
        }

        private static Task<HttpResponseData> Only(HttpRequestData req, string method, Func<HttpRequestData, Task<HttpResponseData>> handler)
        {
            if (!string.Equals(req.Method, method, StringComparison.Ordinal))
            {
                var r = Error(405, "method_not_allowed", req.Path + " accepts " + method + " only");
                r.ExtraHeaders.Add(new KeyValuePair<string, string>("Allow", method));
                return Task.FromResult(r);
            }
            return handler(req);
        }

        private bool Authorized(HttpRequestData req)
        {
            string h = req.Header("authorization");
            const string prefix = "Bearer ";
            if (h == null || h.Length <= prefix.Length || !h.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
            return ConstantTimeEquals(h.Substring(prefix.Length).Trim(), _token);
        }

        private static bool ConstantTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        /// <summary>Runs work on the game thread; answers 503 when the game thread does not respond in time.</summary>
        private async Task<HttpResponseData> OnGameThread(Func<HttpResponseData> work)
        {
            Task<HttpResponseData> t = _dispatcher.Invoke(work);
            Task done = await Task.WhenAny(t, Task.Delay(_options.DispatchTimeoutMs)).ConfigureAwait(false);
            if (done != t) return Error(503, "game_thread_timeout", "the game thread did not respond within " + _options.DispatchTimeoutMs + " ms");
            return await t.ConfigureAwait(false);
        }

        // ---- endpoints ----

        private Task<HttpResponseData> Health(HttpRequestData req)
        {
            return OnGameThread(() =>
            {
                GameState s = _session.State;
                return Ok(new JsonObjectBuilder()
                    .Add("status", "ready")
                    .Add("protocolVersion", BridgeOptions.ProtocolVersion)
                    .Add("seed", s.Seed)
                    .Add("turn", s.Turn)
                    .Add("runEnded", s.RunEnded)
                    .Add("screenshot", _screenshots != null));
            });
        }

        private Task<HttpResponseData> State(HttpRequestData req)
        {
            return OnGameThread(() =>
            {
                var b = StateBody(_session.State);
                b.Add("lastReport", _session.LastReport == null ? JsonValue.Null : ReportJson(_session.LastReport));
                return Ok(b);
            });
        }

        private Task<HttpResponseData> Law(HttpRequestData req)
        {
            string text;
            try
            {
                text = new UTF8Encoding(false, true).GetString(req.Body);
            }
            catch (Exception)
            {
                return Task.FromResult(Error(400, ErrorCodes.InvalidInput, "body is not valid UTF-8"));
            }
            var parsed = JsonParser.Parse(text);
            if (!parsed.IsOk) return Task.FromResult(Error(400, ErrorCodes.InvalidInput, "body is not valid JSON: " + parsed.Error.Message));
            JsonValue arr = parsed.Value.Get("statutes");
            if (arr == null || arr.Kind != JsonKind.Array) return Task.FromResult(Error(400, ErrorCodes.InvalidInput, "body must be {\"statutes\":[\"...\"]}"));
            if (arr.Items.Count == 0) return Task.FromResult(Error(400, ErrorCodes.InvalidInput, "at least one statute is required"));
            if (arr.Items.Count > _options.MaxStatutesPerTurn) return Task.FromResult(Error(400, ErrorCodes.InvalidInput, "too many statutes in one turn (max " + _options.MaxStatutesPerTurn + ")"));
            var statutes = new List<string>(arr.Items.Count);
            foreach (JsonValue v in arr.Items)
            {
                if (v.Kind != JsonKind.String) return Task.FromResult(Error(400, ErrorCodes.InvalidInput, "statutes must be strings"));
                if (v.StringValue.Length > _options.MaxStatuteLength) return Task.FromResult(Error(400, ErrorCodes.InvalidInput, "statute too long (max " + _options.MaxStatuteLength + " chars)"));
                statutes.Add(v.StringValue);
            }
            return OnGameThread(() =>
            {
                var r = _session.SubmitTurn(statutes);
                if (!r.IsOk) return FromCoreError(r.Error);
                _log.Write("law: turn " + r.Value.Turn + ", " + statutes.Count + " statute(s), loopholes " + r.Value.Loopholes.Count + (r.Value.RunEnded ? ", run ended with ending " + r.Value.EndingId : ""));
                var b = new JsonObjectBuilder()
                    .Add("report", ReportJson(r.Value))
                    .Add("stateHash", StateSerializer.Hash(_session.State));
                return Ok(b);
            });
        }

        private Task<HttpResponseData> Reset(HttpRequestData req)
        {
            string raw;
            if (!req.Query.TryGetValue("seed", out raw)) return Task.FromResult(Error(400, ErrorCodes.InvalidInput, "query parameter seed is required"));
            int seed;
            if (!TryParseInt32(raw, out seed)) return Task.FromResult(Error(400, ErrorCodes.InvalidInput, "seed must be a 32-bit integer"));
            return OnGameThread(() =>
            {
                _session.Reset(seed);
                _log.Write("reset: seed " + seed.ToString(CultureInfo.InvariantCulture));
                return Ok(StateBody(_session.State));
            });
        }

        private Task<HttpResponseData> Restore(HttpRequestData req)
        {
            string text;
            try
            {
                text = new UTF8Encoding(false, true).GetString(req.Body);
            }
            catch (Exception)
            {
                return Task.FromResult(Error(400, ErrorCodes.InvalidInput, "body is not valid UTF-8"));
            }
            var parsed = JsonParser.Parse(text);
            if (!parsed.IsOk) return Task.FromResult(Error(400, ErrorCodes.InvalidInput, "body is not valid JSON: " + parsed.Error.Message));
            JsonValue root = parsed.Value;
            if (root == null || root.Kind != JsonKind.Object) return Task.FromResult(Error(400, ErrorCodes.InvalidInput, "restore body must be an object"));
            string code;
            string stateJson;
            string expectedRuleset = MedievalPublicState.LegacyRulesetId;
            int expectedVersion = MedievalPublicState.LegacyStateVersion;
            JsonValue rs = root.Get("rulesetId");
            if (rs == null || rs.Kind != JsonKind.String || rs.StringValue.Length == 0) code = "ruleset_required";
            else if (!string.Equals(rs.StringValue, expectedRuleset, StringComparison.Ordinal)) code = "ruleset_mismatch";
            else
            {
                JsonValue ver = root.Get("stateVersion");
                if (ver == null || ver.Kind != JsonKind.Integer || ver.IntValue != (long)expectedVersion) code = "state_version_mismatch";
                else
                {
                    JsonValue st = root.Get("state");
                    code = null;
                    stateJson = null;
                    if (st == null) code = "restore_invalid";
                    else if (st.Kind == JsonKind.String)
                    {
                        stateJson = st.StringValue;
                        if (!JsonParser.Parse(stateJson).IsOk) code = "restore_invalid";
                    }
                    else if (st.Kind == JsonKind.Object) stateJson = CanonicalJson.Write(st);
                    else code = "restore_invalid";
                    if (code != null) return Task.FromResult(RestoreError(code));
                    return OnGameThread(() =>
                    {
                        var r = _session.Restore(stateJson);
                        if (!r.IsOk) return Error(400, "restore_invalid", r.Error.Message);
                        _log.Write("restore: legacy ruleset " + expectedRuleset + " version " + expectedVersion.ToString(CultureInfo.InvariantCulture));
                        return Ok(StateBody(_session.State));
                    });
                }
            }
            return Task.FromResult(RestoreError(code));
        }

        private static HttpResponseData RestoreError(string code)
        {
            string msg = code == "ruleset_required" ? "rulesetId is required"
                : code == "ruleset_mismatch" ? "state rulesetId does not match the selected ruleset"
                : code == "state_version_mismatch" ? "stateVersion does not match the selected state version"
                : "state is missing, not JSON, or invalid";
            return Error(400, code, msg);
        }

        private async Task<HttpResponseData> Screenshot(HttpRequestData req)
        {
            if (_screenshots == null) return Error(503, ScreenshotResult.Unavailable, "this host has no screenshot provider (headless)");
            int seq = System.Threading.Interlocked.Increment(ref _shotSeq);
            string dir;
            try
            {
                dir = Path.GetFullPath(_options.ScreenshotDirectory);
                Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                return Error(500, ErrorCodes.Internal, "cannot create screenshot directory: " + ex.Message);
            }
            string path = Path.Combine(dir, "shot-" + seq.ToString("D4", CultureInfo.InvariantCulture) + ".png");
            Task<ScreenshotResult> t = _screenshots.CaptureAsync(path);
            Task done = await Task.WhenAny(t, Task.Delay(_options.ScreenshotTimeoutMs)).ConfigureAwait(false);
            if (done != t) return Error(503, "screenshot_timeout", "screenshot did not finish within " + _options.ScreenshotTimeoutMs + " ms");
            ScreenshotResult r = await t.ConfigureAwait(false);
            if (r == null || !r.Ok)
            {
                string code = r == null ? ErrorCodes.Internal : r.ErrorCode;
                int status = string.Equals(code, ScreenshotResult.Unavailable, StringComparison.Ordinal) ? 503 : 500;
                return Error(status, code ?? ErrorCodes.Internal, r == null ? "no result" : r.Message);
            }
            _log.Write("screenshot: " + r.Path + " " + r.Width + "x" + r.Height);
            return Ok(new JsonObjectBuilder().Add("path", r.Path).Add("width", r.Width).Add("height", r.Height).Add("bytes", r.Bytes));
        }

        private Task<HttpResponseData> Log(HttpRequestData req)
        {
            int tail = 100;
            string raw;
            if (req.Query.TryGetValue("tail", out raw) && raw.Length > 0)
            {
                if (!TryParseInt32(raw, out tail) || tail < 1) return Task.FromResult(Error(400, ErrorCodes.InvalidInput, "tail must be a positive integer"));
                if (tail > 1000) tail = 1000;
            }
            var lines = new List<JsonValue>();
            foreach (string l in _log.Tail(tail)) lines.Add(JsonValue.Str(l));
            return Task.FromResult(Ok(new JsonObjectBuilder().Add("lines", JsonValue.Arr(lines))));
        }

        /// <summary>The model runs outside the game thread: only the state snapshot is taken there.</summary>
        private async Task<HttpResponseData> Narrate(HttpRequestData req)
        {
            Task<SlmRequest> snap = _dispatcher.Invoke(() => SlmPrompts.ForNarration(_session.State, _session.Engine.Data));
            Task done = await Task.WhenAny(snap, Task.Delay(_options.DispatchTimeoutMs)).ConfigureAwait(false);
            if (done != snap) return Error(503, "game_thread_timeout", "the game thread did not respond within " + _options.DispatchTimeoutMs + " ms");
            SlmRequest request = await snap.ConfigureAwait(false);
            var r = await _slm.RunAsync(request).ConfigureAwait(false);
            if (!r.IsOk) return FromCoreError(r.Error);
            _log.Write("narrate: " + r.Value.Source + (r.Value.FallbackReason == null ? "" : " (" + r.Value.FallbackReason + ")") + " " + r.Value.ElapsedMs.ToString(CultureInfo.InvariantCulture) + "ms");
            return Ok(new JsonObjectBuilder()
                .Add("narration", r.Value.Text)
                .Add("source", r.Value.Source)
                .Add("fallbackReason", r.Value.FallbackReason)
                .Add("detail", r.Value.Detail)
                .Add("elapsedMs", r.Value.ElapsedMs)
                .Add("turn", request.State.Turn)
                .Add("stateHash", StateSerializer.Hash(request.State)));
        }

        private async Task<HttpResponseData> Interpret(HttpRequestData req)
        {
            string text;
            try
            {
                text = new UTF8Encoding(false, true).GetString(req.Body);
            }
            catch (Exception)
            {
                return Error(400, ErrorCodes.InvalidInput, "body is not valid UTF-8");
            }
            var parsed = JsonParser.Parse(text);
            if (!parsed.IsOk) return Error(400, ErrorCodes.InvalidInput, "body is not valid JSON: " + parsed.Error.Message);
            JsonValue s = parsed.Value.Get("statute");
            if (s == null || s.Kind != JsonKind.String) return Error(400, ErrorCodes.InvalidInput, "body must be {\"statute\":\"...\"}");
            if (s.StringValue.Length > _options.MaxStatuteLength) return Error(400, ErrorCodes.InvalidInput, "statute too long (max " + _options.MaxStatuteLength + " chars)");
            var r = await _slm.RunAsync(SlmPrompts.ForInterpretation(s.StringValue)).ConfigureAwait(false);
            if (!r.IsOk) return FromCoreError(r.Error);
            var hint = SlmValidator.ValidateHint(r.Value.Text);
            if (!hint.IsOk) return Error(500, ErrorCodes.Internal, "validated hint failed to parse again");
            _log.Write("interpret: " + r.Value.Source + (r.Value.FallbackReason == null ? "" : " (" + r.Value.FallbackReason + ")") + " " + r.Value.ElapsedMs.ToString(CultureInfo.InvariantCulture) + "ms");
            return Ok(new JsonObjectBuilder()
                .Add("hint", new JsonObjectBuilder().Add("axis", hint.Value.Axis).Add("direction", hint.Value.Direction).Build())
                .Add("source", r.Value.Source)
                .Add("fallbackReason", r.Value.FallbackReason)
                .Add("detail", r.Value.Detail)
                .Add("elapsedMs", r.Value.ElapsedMs));
        }

        private Task<HttpResponseData> SlmLog(HttpRequestData req)
        {
            var lines = new List<JsonValue>();
            foreach (string l in _slm.Log.ToLines()) lines.Add(JsonValue.Str(l));
            return Task.FromResult(Ok(new JsonObjectBuilder().Add("lines", JsonValue.Arr(lines))));
        }

        // ---- helpers ----

        private static JsonObjectBuilder StateBody(GameState s)
        {
            return new JsonObjectBuilder()
                .Add("state", StateSerializer.ToJsonValue(s))
                .Add("stateHash", StateSerializer.Hash(s))
                .Add("validCount", s.ValidStatuteCount());
        }

        public static JsonValue ReportJson(TurnReport r)
        {
            var rules = new List<JsonValue>();
            foreach (Rule x in r.Rules)
            {
                rules.Add(new JsonObjectBuilder().Add("axis", x.Axis).Add("delta", x.Delta).Add("sourceStatuteId", x.SourceStatuteId).Build());
            }
            var delta = new List<JsonValue>();
            foreach (int d in r.DeltaAxis) delta.Add(JsonValue.Int(d));
            var loopholes = new List<JsonValue>();
            foreach (LoopholeEvent e in r.Loopholes)
            {
                loopholes.Add(new JsonObjectBuilder()
                    .Add("ordinal", e.Ordinal).Add("validCount", e.ValidCount).Add("excess", e.Excess)
                    .Add("representativeAxis", e.RepresentativeAxis).Add("rate", e.Rate).Build());
            }
            var mapRates = new List<JsonValue>();
            if (r.MapRates != null) foreach (int m in r.MapRates) mapRates.Add(JsonValue.Int(m));
            var econRates = new List<JsonValue>();
            if (r.EconomicRates != null) foreach (int m in r.EconomicRates) econRates.Add(JsonValue.Int(m));
            return new JsonObjectBuilder()
                .Add("turn", r.Turn)
                .Add("strictnessDelta", r.StrictnessDelta)
                .Add("mapRates", JsonValue.Arr(mapRates))
                .Add("economicRates", JsonValue.Arr(econRates))
                .Add("rules", JsonValue.Arr(rules))
                .Add("deltaAxis", JsonValue.Arr(delta))
                .Add("loopholes", JsonValue.Arr(loopholes))
                .Add("runEnded", r.RunEnded)
                .AddNullable("endingId", r.EndingId)
                .Build();
        }

        private static bool TryParseInt32(string s, out int value)
        {
            return int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
        }

        private static HttpResponseData FromCoreError(CoreError e)
        {
            int status;
            switch (e.Code)
            {
                case ErrorCodes.InvalidInput:
                case ErrorCodes.RunEnded:
                    status = 400;
                    break;
                default:
                    status = 500;
                    break;
            }
            return Error(status, e.Code, e.Message);
        }

        public static HttpResponseData Ok(JsonObjectBuilder body)
        {
            body.Add("ok", true);
            return Json(200, body.Build());
        }

        public static HttpResponseData Error(int status, string code, string message)
        {
            var err = new JsonObjectBuilder().Add("code", code).Add("message", message).Build();
            return Json(status, new JsonObjectBuilder().Add("ok", false).Add("error", err).Build());
        }

        private static HttpResponseData Json(int status, JsonValue body)
        {
            return new HttpResponseData { Status = status, Body = new UTF8Encoding(false).GetBytes(CanonicalJson.Write(body)) };
        }
    }
}
