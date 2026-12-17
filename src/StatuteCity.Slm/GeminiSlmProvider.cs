using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using StatuteCity.Core;

namespace StatuteCity.Slm
{
    /// <summary>
    /// ISlmProvider backed by the Gemini generateContent API (W2 spec 2.2 to 2.5). It only turns a request into one HTTPS call and
    /// pulls the text out of the answer; schema checks and the fallback are the SlmService's job. It never throws, never
    /// touches game state, and never writes the API key anywhere (not in errors, not in the response log).
    ///
    /// HTTP 429 is retried after the backoff waits of the templates (2 s then 4 s); any other HTTP error, a network error or an
    /// answer without text fails at once. Retrying stops when the next wait would pass the total budget (the SlmService timeout),
    /// because the service has given up on the call by then.
    /// </summary>
    public sealed class GeminiSlmProvider : ISlmProvider
    {
        private readonly string _apiKey;
        private readonly IHttpTransport _http;
        private readonly SlmPromptTemplates _t;
        private readonly int _budgetMs;
        private readonly Func<int, Task> _delay;

        /// <param name="budgetMs">Total time one request may use including retries (default: the SlmService timeout).</param>
        /// <param name="delay">Wait between retries; tests replace it so they do not sleep.</param>
        public GeminiSlmProvider(string apiKey, IHttpTransport http, SlmPromptTemplates templates, int budgetMs = SlmService.DefaultTimeoutMs, Func<int, Task> delay = null)
        {
            _apiKey = apiKey;
            _http = http;
            _t = templates;
            _budgetMs = budgetMs;
            _delay = delay ?? (ms => Task.Delay(ms));
        }

        /// <summary>True when a key is set. Callers use the template provider alone when it is not (no error).</summary>
        public static bool HasKey(string apiKey)
        {
            return !string.IsNullOrWhiteSpace(apiKey);
        }

        public async Task<Result<string>> GenerateAsync(SlmRequest request)
        {
            if (request == null) return Result<string>.Fail(ErrorCodes.InvalidInput, "request is null");
            if (!HasKey(_apiKey)) return Result<string>.Fail(ErrorCodes.InvalidInput, "no api key");
            try
            {
                string body = BuildBody(request);
                string url = _t.Url;
                var sw = Stopwatch.StartNew();
                int retries = 0;
                while (true)
                {
                    HttpReply r = await _http.PostJsonAsync(url, _apiKey, body, _t.RequestTimeoutMs).ConfigureAwait(false);
                    if (r == null || r.Status == 0) return Result<string>.Fail(ErrorCodes.Internal, "no answer from the model service");
                    if (r.Status == 200)
                    {
                        request.Diagnostics = "http 200; " + Describe(r.Body) + "; " + sw.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms" + (retries > 0 ? "; after " + retries + " retry" : "");
                        return ExtractText(r.Body);
                    }
                    request.Diagnostics = "http " + r.Status.ToString(CultureInfo.InvariantCulture) + "; " + sw.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms" + (retries > 0 ? "; after " + retries + " retry" : "");
                    if (r.Status != 429) return Result<string>.Fail(ErrorCodes.Internal, "model service answered HTTP " + r.Status.ToString(CultureInfo.InvariantCulture));
                    if (retries >= _t.BackoffMs.Length) return Result<string>.Fail(ErrorCodes.Internal, "model service is rate limiting (HTTP 429)");
                    int wait = _t.BackoffMs[retries];
                    if (sw.ElapsedMilliseconds + wait >= _budgetMs) return Result<string>.Fail(ErrorCodes.Internal, "rate limited and no time left to retry");
                    retries++;
                    await _delay(wait).ConfigureAwait(false);
                }
            }
            catch (Exception)
            {
                return Result<string>.Fail(ErrorCodes.Internal, "model request failed");
            }
        }

        /// <summary>The request body of W2 spec 2.2. Temperature and topP are written from per-mille integers.</summary>
        public string BuildBody(SlmRequest request)
        {
            var sb = new StringBuilder();
            sb.Append("{\"contents\":[{\"role\":\"user\",\"parts\":[{\"text\":").Append(Quote(request.Prompt)).Append("}]}]");
            string system = request.SystemPrompt ?? _t.System;
            if (!string.IsNullOrEmpty(system)) sb.Append(",\"systemInstruction\":{\"parts\":[{\"text\":").Append(Quote(system)).Append("}]}");
            sb.Append(",\"generationConfig\":{\"temperature\":").Append(Milli(_t.TemperatureMilli));
            sb.Append(",\"maxOutputTokens\":").Append(_t.MaxOutputTokens.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"topP\":").Append(Milli(_t.TopPMilli)).Append("}}");
            return sb.ToString();
        }

        /// <summary>finishReason and token counts of a 200 answer, for diagnosis (no text, no key).</summary>
        public static string Describe(string json)
        {
            if (!LooseJson.TryParse(json, out object root)) return "unparsable";
            var o = root as Dictionary<string, object>;
            var cands = Member(o, "candidates") as List<object>;
            var c = cands != null && cands.Count > 0 ? cands[0] as Dictionary<string, object> : null;
            string finish = Member(c, "finishReason") as string ?? "-";
            var usage = Member(o, "usageMetadata") as Dictionary<string, object>;
            return "finish=" + finish + " prompt=" + Num(Member(usage, "promptTokenCount")) + " out=" + Num(Member(usage, "candidatesTokenCount")) + " thoughts=" + Num(Member(usage, "thoughtsTokenCount"));
        }

        private static string Num(object v)
        {
            return v is double ? ((long)(double)v).ToString(CultureInfo.InvariantCulture) : "-";
        }

        /// <summary>candidates[0].content.parts[0].text of a 200 answer (spec 2.4 step 1); a failure when it is not there (e.g. blocked for safety).</summary>
        public static Result<string> ExtractText(string json)
        {
            if (!LooseJson.TryParse(json, out object root)) return Result<string>.Fail(ErrorCodes.JsonParse, "answer is not JSON");
            var o = root as Dictionary<string, object>;
            var cands = Member(o, "candidates") as List<object>;
            if (cands == null || cands.Count == 0) return Result<string>.Fail(ErrorCodes.InvalidData, "answer has no candidates");
            var content = Member(cands[0] as Dictionary<string, object>, "content") as Dictionary<string, object>;
            var parts = Member(content, "parts") as List<object>;
            if (parts == null || parts.Count == 0) return Result<string>.Fail(ErrorCodes.InvalidData, "answer has no text");
            var text = Member(parts[0] as Dictionary<string, object>, "text") as string;
            if (text == null) return Result<string>.Fail(ErrorCodes.InvalidData, "answer has no text");
            return Result<string>.Ok(text);
        }

        private static object Member(Dictionary<string, object> o, string key)
        {
            object v;
            return o != null && o.TryGetValue(key, out v) ? v : null;
        }

        private static string Quote(string s)
        {
            return CanonicalJson.Write(JsonValue.Str(s ?? ""));
        }

        private static string Milli(int v)
        {
            return (v / 1000).ToString(CultureInfo.InvariantCulture) + "." + (v % 1000).ToString("000", CultureInfo.InvariantCulture);
        }
    }
}
