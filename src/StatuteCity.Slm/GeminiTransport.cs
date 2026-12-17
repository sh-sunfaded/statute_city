using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace StatuteCity.Slm
{
    /// <summary>What came back from one HTTP POST. Status 0 means there was no HTTP answer (offline, DNS, TLS, timeout).</summary>
    public sealed class HttpReply
    {
        public int Status;
        public string Body;

        public static HttpReply NoAnswer()
        {
            return new HttpReply { Status = 0, Body = null };
        }
    }

    /// <summary>
    /// One HTTPS POST of a JSON body with the API key header. It keeps the provider free of any HTTP stack: the player uses
    /// UnityWebRequest (Game assembly), headless hosts use HttpClient, tests use a fake. An implementation must not throw
    /// for network problems (return NoAnswer) and must never write the key anywhere.
    /// </summary>
    public interface IHttpTransport
    {
        Task<HttpReply> PostJsonAsync(string url, string apiKey, string jsonBody, int timeoutMs);
    }

    /// <summary>HttpClient transport for headless hosts (BridgeHost, tools). HTTPS only.</summary>
    public sealed class HttpClientTransport : IHttpTransport
    {
        private static readonly HttpClient Client = new HttpClient { Timeout = System.Threading.Timeout.InfiniteTimeSpan };

        public async Task<HttpReply> PostJsonAsync(string url, string apiKey, string jsonBody, int timeoutMs)
        {
            if (url == null || !url.StartsWith("https://", StringComparison.Ordinal)) return HttpReply.NoAnswer();
            using (var cts = new CancellationTokenSource(timeoutMs))
            using (var req = new HttpRequestMessage(HttpMethod.Post, url))
            {
                req.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
                req.Content = new StringContent(jsonBody, new UTF8Encoding(false), "application/json");
                try
                {
                    using (HttpResponseMessage resp = await Client.SendAsync(req, cts.Token).ConfigureAwait(false))
                    {
                        string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        return new HttpReply { Status = (int)resp.StatusCode, Body = body };
                    }
                }
                catch (Exception)
                {
                    return HttpReply.NoAnswer();
                }
            }
        }
    }
}
