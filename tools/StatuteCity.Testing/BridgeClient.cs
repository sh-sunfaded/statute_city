using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using StatuteCity.Core;

namespace StatuteCity.Testing
{
    public sealed class BridgeResponse
    {
        public int Status;
        public JsonValue Body;
        public string Raw;

        public bool Ok
        {
            get { return Status == 200; }
        }

        public string ErrorCode
        {
            get
            {
                JsonValue e = Body == null ? null : Body.Get("error");
                JsonValue c = e == null ? null : e.Get("code");
                return c == null ? null : c.StringValue;
            }
        }

        public override string ToString()
        {
            return Status + " " + Raw;
        }
    }

    /// <summary>HTTP client for the inspection bridge.</summary>
    public sealed class BridgeClient : IDisposable
    {
        private readonly HttpClient _http;

        public int Port { get; }
        public string Token { get; }

        public BridgeClient(int port, string token, TimeSpan? timeout = null)
        {
            Port = port;
            Token = token;
            _http = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture)), Timeout = timeout ?? TimeSpan.FromSeconds(30) };
        }

        /// <summary>Reads host/port/token from bridge.json.</summary>
        public static Result<BridgeClient> FromBridgeJson(string path)
        {
            string text;
            try
            {
                text = File.ReadAllText(path, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                return Result<BridgeClient>.Fail(ErrorCodes.InvalidData, "cannot read " + path + ": " + ex.Message);
            }
            var p = JsonParser.Parse(text);
            if (!p.IsOk) return Result<BridgeClient>.Fail(p.Error);
            JsonValue port = p.Value.Get("port");
            JsonValue token = p.Value.Get("token");
            if (port == null || port.Kind != JsonKind.Integer || token == null || token.Kind != JsonKind.String)
            {
                return Result<BridgeClient>.Fail(ErrorCodes.InvalidData, path + " lacks port/token");
            }
            return Result<BridgeClient>.Ok(new BridgeClient((int)port.IntValue, token.StringValue));
        }

        public Task<BridgeResponse> Health() { return Send(HttpMethod.Get, "/health", null); }
        public Task<BridgeResponse> State() { return Send(HttpMethod.Get, "/state", null); }
        public Task<BridgeResponse> Screenshot() { return Send(HttpMethod.Post, "/screenshot", null); }
        public Task<BridgeResponse> Log(int tail) { return Send(HttpMethod.Get, "/log?tail=" + tail.ToString(CultureInfo.InvariantCulture), null); }

        public Task<BridgeResponse> Narrate() { return Send(HttpMethod.Post, "/narrate", null); }
        public Task<BridgeResponse> SlmLog() { return Send(HttpMethod.Get, "/slmlog", null); }

        public Task<BridgeResponse> Interpret(string statute)
        {
            return Send(HttpMethod.Post, "/interpret", CanonicalJson.Write(new JsonObjectBuilder().Add("statute", statute).Build()));
        }

        public Task<BridgeResponse> Reset(int seed)
        {
            return Send(HttpMethod.Post, "/reset?seed=" + seed.ToString(CultureInfo.InvariantCulture), null);
        }

        public Task<BridgeResponse> Restore(string rulesetId, int stateVersion, JsonValue state)
        {
            string body = CanonicalJson.Write(new JsonObjectBuilder()
                .Add("rulesetId", rulesetId)
                .Add("stateVersion", stateVersion)
                .Add("state", state)
                .Build());
            return Send(HttpMethod.Post, "/restore", body);
        }

        public Task<BridgeResponse> Restore(string rulesetId, int stateVersion, string stateJson)
        {
            string body = CanonicalJson.Write(new JsonObjectBuilder()
                .Add("rulesetId", rulesetId)
                .Add("stateVersion", stateVersion)
                .Add("state", stateJson)
                .Build());
            return Send(HttpMethod.Post, "/restore", body);
        }

        public Task<BridgeResponse> Law(IEnumerable<string> statutes)
        {
            var items = new List<JsonValue>();
            foreach (string s in statutes) items.Add(JsonValue.Str(s));
            string body = CanonicalJson.Write(new JsonObjectBuilder().Add("statutes", JsonValue.Arr(items)).Build());
            return Send(HttpMethod.Post, "/law", body);
        }

        public async Task<BridgeResponse> Send(HttpMethod method, string path, string jsonBody, string tokenOverride = null)
        {
            using var req = new HttpRequestMessage(method, path);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenOverride ?? Token);
            if (jsonBody != null) req.Content = new StringContent(jsonBody, new UTF8Encoding(false), "application/json");
            else if (method == HttpMethod.Post) req.Content = new ByteArrayContent(new byte[0]);
            using var resp = await _http.SendAsync(req).ConfigureAwait(false);
            string raw = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            var parsed = JsonParser.Parse(raw);
            return new BridgeResponse { Status = (int)resp.StatusCode, Raw = raw, Body = parsed.IsOk ? parsed.Value : null };
        }

        public void Dispose()
        {
            _http.Dispose();
        }
    }
}
