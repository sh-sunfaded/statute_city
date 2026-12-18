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
    /// Medieval inspection endpoints. Existing paths, bearer auth, error shape and limits match BridgeRouter, while every
    /// state response uses the allowlisted MedievalPublicState projection instead of the raw MedievalState.
    /// </summary>
    public sealed class MedievalBridgeRouter
    {
        private readonly MedievalBridgeSession _session;
        private readonly IBridgeDispatcher _dispatcher;
        private readonly IScreenshotProvider _screenshots;
        private readonly BridgeOptions _options;
        private readonly BridgeLog _log;
        private readonly string _token;
        private readonly SlmService _slm;
        private int _shotSeq;

        public MedievalBridgeRouter(MedievalBridgeSession session, IBridgeDispatcher dispatcher, IScreenshotProvider screenshots, BridgeOptions options, BridgeLog log, string token, SlmService slm)
        {
            _session = session;
            _dispatcher = dispatcher;
            _screenshots = screenshots;
            _options = options;
            _log = log;
            _token = token;
            _slm = slm;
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
                resp = BridgeRouter.Error(500, ErrorCodes.Internal, ex.GetType().Name + ": " + ex.Message);
            }
            _log.Write(req.Method + " " + req.Path + " " + resp.Status + " " + sw.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + "ms");
            return resp;
        }

        private Task<HttpResponseData> Route(HttpRequestData req)
        {
            if (!Authorized(req))
            {
                var r = BridgeRouter.Error(401, "unauthorized", "missing or invalid bearer token");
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
                default: return Task.FromResult(BridgeRouter.Error(404, "not_found", "unknown endpoint " + req.Path));
            }
        }

        private static Task<HttpResponseData> Only(HttpRequestData req, string method, Func<HttpRequestData, Task<HttpResponseData>> handler)
        {
            if (!string.Equals(req.Method, method, StringComparison.Ordinal))
            {
                var r = BridgeRouter.Error(405, "method_not_allowed", req.Path + " accepts " + method + " only");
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

        private async Task<HttpResponseData> OnGameThread(Func<HttpResponseData> work)
        {
            Task<HttpResponseData> t = _dispatcher.Invoke(work);
            Task done = await Task.WhenAny(t, Task.Delay(_options.DispatchTimeoutMs)).ConfigureAwait(false);
            if (done != t) return BridgeRouter.Error(503, "game_thread_timeout", "the game thread did not respond within " + _options.DispatchTimeoutMs + " ms");
            return await t.ConfigureAwait(false);
        }

        private Task<HttpResponseData> Health(HttpRequestData req)
        {
            return OnGameThread(() =>
            {
                MedievalState s = _session.State;
                return BridgeRouter.Ok(new JsonObjectBuilder()
                    .Add("status", "ready")
                    .Add("protocolVersion", BridgeOptions.ProtocolVersion)
                    .Add("rulesetId", s.RulesetId)
                    .Add("stateVersion", s.StateVersion)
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
                b.Add("lastReport", _session.LastReport == null ? JsonValue.Null : MedievalPublicState.ReportJson(_session.LastReport));
                return BridgeRouter.Ok(b);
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
                return Task.FromResult(BridgeRouter.Error(400, ErrorCodes.InvalidInput, "body is not valid UTF-8"));
            }
            var parsed = JsonParser.Parse(text);
            if (!parsed.IsOk) return Task.FromResult(BridgeRouter.Error(400, ErrorCodes.InvalidInput, "body is not valid JSON: " + parsed.Error.Message));
            JsonValue arr = parsed.Value.Get("statutes");
            if (arr == null || arr.Kind != JsonKind.Array) return Task.FromResult(BridgeRouter.Error(400, ErrorCodes.InvalidInput, "body must be {\"statutes\":[\"...\"]}"));
            if (arr.Items.Count == 0) return Task.FromResult(BridgeRouter.Error(400, ErrorCodes.InvalidInput, "at least one statute is required"));
            if (arr.Items.Count > _options.MaxStatutesPerTurn) return Task.FromResult(BridgeRouter.Error(400, ErrorCodes.InvalidInput, "too many statutes in one turn (max " + _options.MaxStatutesPerTurn + ")"));
            var statutes = new List<string>(arr.Items.Count);
            foreach (JsonValue v in arr.Items)
            {
                if (v.Kind != JsonKind.String) return Task.FromResult(BridgeRouter.Error(400, ErrorCodes.InvalidInput, "statutes must be strings"));
                if (v.StringValue.Length > _options.MaxStatuteLength) return Task.FromResult(BridgeRouter.Error(400, ErrorCodes.InvalidInput, "statute too long (max " + _options.MaxStatuteLength + " chars)"));
                statutes.Add(v.StringValue);
            }
            return OnGameThread(() =>
            {
                var r = _session.SubmitTurn(statutes);
                if (!r.IsOk) return FromCoreError(r.Error);
                _log.Write("law: turn " + r.Value.Turn + ", " + statutes.Count + " statute(s), loopholes " + r.Value.Loopholes.Count + (r.Value.RunEnded ? ", run ended with ending " + r.Value.EndingId : ""));
                var b = new JsonObjectBuilder()
                    .Add("rulesetId", _session.State.RulesetId)
                    .Add("stateVersion", _session.State.StateVersion)
                    .Add("report", MedievalPublicState.ReportJson(r.Value))
                    .Add("stateHash", MedievalStateSerializer.Hash(_session.State));
                return BridgeRouter.Ok(b);
            });
        }

        private Task<HttpResponseData> Reset(HttpRequestData req)
        {
            string raw;
            if (!req.Query.TryGetValue("seed", out raw)) return Task.FromResult(BridgeRouter.Error(400, ErrorCodes.InvalidInput, "query parameter seed is required"));
            int seed;
            if (!TryParseInt32(raw, out seed)) return Task.FromResult(BridgeRouter.Error(400, ErrorCodes.InvalidInput, "seed must be a 32-bit integer"));
            return OnGameThread(() =>
            {
                var r = _session.Reset(seed);
                if (!r.IsOk) return FromCoreError(r.Error);
                _log.Write("reset: medieval turn " + r.Value.Turn);
                return BridgeRouter.Ok(StateBody(_session.State));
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
                return Task.FromResult(BridgeRouter.Error(400, ErrorCodes.InvalidInput, "body is not valid UTF-8"));
            }
            var parsed = JsonParser.Parse(text);
            if (!parsed.IsOk) return Task.FromResult(BridgeRouter.Error(400, ErrorCodes.InvalidInput, "body is not valid JSON: " + parsed.Error.Message));
            JsonValue root = parsed.Value;
            if (root == null || root.Kind != JsonKind.Object) return Task.FromResult(BridgeRouter.Error(400, ErrorCodes.InvalidInput, "restore body must be an object"));
            string code = ValidateRestoreSelector(root, MedievalConstants.RulesetId, MedievalConstants.StateVersion, out string stateJson);
            if (code != null) return Task.FromResult(SelectorError(code));
            return OnGameThread(() =>
            {
                var r = _session.Restore(stateJson);
                if (!r.IsOk) return BridgeRouter.Error(400, "restore_invalid", r.Error.Message);
                _log.Write("restore: medieval ruleset " + MedievalConstants.RulesetId + " version " + MedievalConstants.StateVersion.ToString(CultureInfo.InvariantCulture));
                return BridgeRouter.Ok(StateBody(_session.State));
            });
        }

        private static string ValidateRestoreSelector(JsonValue root, string expectedRuleset, int expectedVersion, out string stateJson)
        {
            stateJson = null;
            JsonValue rs = root.Get("rulesetId");
            if (rs == null || rs.Kind != JsonKind.String || rs.StringValue.Length == 0) return "ruleset_required";
            if (!string.Equals(rs.StringValue, expectedRuleset, StringComparison.Ordinal)) return "ruleset_mismatch";
            JsonValue ver = root.Get("stateVersion");
            if (ver == null || ver.Kind != JsonKind.Integer) return "state_version_mismatch";
            if (ver.IntValue != (long)expectedVersion) return "state_version_mismatch";
            JsonValue st = root.Get("state");
            if (st == null) return "restore_invalid";
            if (st.Kind == JsonKind.String)
            {
                stateJson = st.StringValue;
                var p = JsonParser.Parse(stateJson);
                if (!p.IsOk) return "restore_invalid";
            }
            else if (st.Kind == JsonKind.Object)
            {
                stateJson = CanonicalJson.Write(st);
            }
            else return "restore_invalid";
            return null;
        }

        private static HttpResponseData SelectorError(string code)
        {
            string msg = code == "ruleset_required" ? "rulesetId is required"
                : code == "ruleset_mismatch" ? "state rulesetId does not match the selected ruleset"
                : code == "state_version_mismatch" ? "stateVersion does not match the selected state version"
                : "state is missing, not JSON, or invalid";
            return BridgeRouter.Error(400, code, msg);
        }

        private async Task<HttpResponseData> Screenshot(HttpRequestData req)
        {
            if (_screenshots == null) return BridgeRouter.Error(503, ScreenshotResult.Unavailable, "this host has no screenshot provider (headless)");
            int seq = System.Threading.Interlocked.Increment(ref _shotSeq);
            string dir;
            try
            {
                dir = Path.GetFullPath(_options.ScreenshotDirectory);
                Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                return BridgeRouter.Error(500, ErrorCodes.Internal, "cannot create screenshot directory: " + ex.Message);
            }
            string path = Path.Combine(dir, "shot-" + seq.ToString("D4", CultureInfo.InvariantCulture) + ".png");
            Task<ScreenshotResult> t = _screenshots.CaptureAsync(path);
            Task done = await Task.WhenAny(t, Task.Delay(_options.ScreenshotTimeoutMs)).ConfigureAwait(false);
            if (done != t) return BridgeRouter.Error(503, "screenshot_timeout", "screenshot did not finish within " + _options.ScreenshotTimeoutMs + " ms");
            ScreenshotResult r = await t.ConfigureAwait(false);
            if (r == null || !r.Ok)
            {
                string code = r == null ? ErrorCodes.Internal : r.ErrorCode;
                int status = string.Equals(code, ScreenshotResult.Unavailable, StringComparison.Ordinal) ? 503 : 500;
                return BridgeRouter.Error(status, code ?? ErrorCodes.Internal, r == null ? "no result" : r.Message);
            }
            _log.Write("screenshot: " + r.Path + " " + r.Width + "x" + r.Height);
            return BridgeRouter.Ok(new JsonObjectBuilder().Add("path", r.Path).Add("width", r.Width).Add("height", r.Height).Add("bytes", r.Bytes));
        }

        private Task<HttpResponseData> Log(HttpRequestData req)
        {
            int tail = 100;
            string raw;
            if (req.Query.TryGetValue("tail", out raw) && raw.Length > 0)
            {
                if (!TryParseInt32(raw, out tail) || tail < 1) return Task.FromResult(BridgeRouter.Error(400, ErrorCodes.InvalidInput, "tail must be a positive integer"));
                if (tail > 1000) tail = 1000;
            }
            var lines = new List<JsonValue>();
            foreach (string l in _log.Tail(tail)) lines.Add(JsonValue.Str(l));
            return Task.FromResult(BridgeRouter.Ok(new JsonObjectBuilder().Add("lines", JsonValue.Arr(lines))));
        }

        private async Task<HttpResponseData> Narrate(HttpRequestData req)
        {
            Task<SlmRequest> snap = _dispatcher.Invoke(() => MedievalSlmPrompts.ForNarration(_session.State));
            Task done = await Task.WhenAny(snap, Task.Delay(_options.DispatchTimeoutMs)).ConfigureAwait(false);
            if (done != snap) return BridgeRouter.Error(503, "game_thread_timeout", "the game thread did not respond within " + _options.DispatchTimeoutMs + " ms");
            SlmRequest request = await snap.ConfigureAwait(false);
            var r = await _slm.RunAsync(request).ConfigureAwait(false);
            if (!r.IsOk) return FromCoreError(r.Error);
            Task<string> afterTask = _dispatcher.Invoke(() => MedievalStateSerializer.Hash(_session.State));
            Task doneAfter = await Task.WhenAny(afterTask, Task.Delay(_options.DispatchTimeoutMs)).ConfigureAwait(false);
            if (doneAfter != afterTask) return BridgeRouter.Error(503, "game_thread_timeout", "the game thread did not respond within " + _options.DispatchTimeoutMs + " ms");
            string after = await afterTask.ConfigureAwait(false);
            if (!string.Equals(after, request.StateHash, StringComparison.Ordinal))
                return BridgeRouter.Error(500, ErrorCodes.Internal, "SLM call changed the medieval state");
            _log.Write("narrate: " + r.Value.Source + (r.Value.FallbackReason == null ? "" : " (" + r.Value.FallbackReason + ")") + " " + r.Value.ElapsedMs.ToString(CultureInfo.InvariantCulture) + "ms");
            return BridgeRouter.Ok(new JsonObjectBuilder()
                .Add("narration", r.Value.Text)
                .Add("source", r.Value.Source)
                .Add("fallbackReason", r.Value.FallbackReason)
                .Add("detail", r.Value.Detail)
                .Add("elapsedMs", r.Value.ElapsedMs)
                .Add("turn", request.Turn)
                .Add("stateHash", after));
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
                return BridgeRouter.Error(400, ErrorCodes.InvalidInput, "body is not valid UTF-8");
            }
            var parsed = JsonParser.Parse(text);
            if (!parsed.IsOk) return BridgeRouter.Error(400, ErrorCodes.InvalidInput, "body is not valid JSON: " + parsed.Error.Message);
            JsonValue s = parsed.Value.Get("statute");
            if (s == null || s.Kind != JsonKind.String) return BridgeRouter.Error(400, ErrorCodes.InvalidInput, "body must be {\"statute\":\"...\"}");
            if (s.StringValue.Length > _options.MaxStatuteLength) return BridgeRouter.Error(400, ErrorCodes.InvalidInput, "statute too long (max " + _options.MaxStatuteLength + " chars)");
            Task<SlmRequest> snap = _dispatcher.Invoke(() => MedievalSlmPrompts.ForInterpretation(s.StringValue, _session.State));
            Task done = await Task.WhenAny(snap, Task.Delay(_options.DispatchTimeoutMs)).ConfigureAwait(false);
            if (done != snap) return BridgeRouter.Error(503, "game_thread_timeout", "the game thread did not respond within " + _options.DispatchTimeoutMs + " ms");
            SlmRequest request = await snap.ConfigureAwait(false);
            var r = await _slm.RunAsync(request).ConfigureAwait(false);
            if (!r.IsOk) return FromCoreError(r.Error);
            var hint = SlmValidator.ValidateHint(r.Value.Text);
            if (!hint.IsOk) return BridgeRouter.Error(500, ErrorCodes.Internal, "validated hint failed to parse again");
            _log.Write("interpret: " + r.Value.Source + (r.Value.FallbackReason == null ? "" : " (" + r.Value.FallbackReason + ")") + " " + r.Value.ElapsedMs.ToString(CultureInfo.InvariantCulture) + "ms");
            return BridgeRouter.Ok(new JsonObjectBuilder()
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
            return Task.FromResult(BridgeRouter.Ok(new JsonObjectBuilder().Add("lines", JsonValue.Arr(lines))));
        }

        private static JsonObjectBuilder StateBody(MedievalState s)
        {
            return new JsonObjectBuilder()
                .Add("rulesetId", s.RulesetId)
                .Add("stateVersion", s.StateVersion)
                .Add("state", MedievalPublicState.ToJsonValue(s))
                .Add("stateHash", MedievalStateSerializer.Hash(s))
                .Add("validCount", s.ValidStatuteCount());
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
            return BridgeRouter.Error(status, e.Code, e.Message);
        }
    }
}
