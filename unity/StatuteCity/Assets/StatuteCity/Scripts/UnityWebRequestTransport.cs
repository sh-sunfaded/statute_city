using System;
using System.Text;
using System.Threading.Tasks;
using StatuteCity.Bridge;
using StatuteCity.Slm;
using UnityEngine;
using UnityEngine.Networking;

namespace StatuteCity.Game
{
    /// <summary>
    /// HTTPS POST through UnityWebRequest (W2 spec 2.2). The request is created and polled on the main thread through the
    /// dispatcher, while the caller (the SLM provider, on a worker thread) just awaits the task. HTTPS only; the API key is
    /// set as a header and never logged.
    /// </summary>
    public sealed class UnityWebRequestTransport : IHttpTransport
    {
        private readonly IBridgeDispatcher _main;

        public UnityWebRequestTransport(IBridgeDispatcher main)
        {
            _main = main;
        }

        public Task<HttpReply> PostJsonAsync(string url, string apiKey, string jsonBody, int timeoutMs)
        {
            if (url == null || !url.StartsWith("https://", StringComparison.Ordinal)) return Task.FromResult(HttpReply.NoAnswer());
            var tcs = new TaskCompletionSource<HttpReply>(TaskCreationOptions.RunContinuationsAsynchronously);
            _main.Invoke<int>(() =>
            {
                try
                {
                    var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.SetRequestHeader("Content-Type", "application/json");
                    req.SetRequestHeader("x-goog-api-key", apiKey);
                    req.timeout = Math.Max(1, (timeoutMs + 999) / 1000);
                    UnityWebRequestAsyncOperation op = req.SendWebRequest();
                    op.completed += _ =>
                    {
                        HttpReply reply = HttpReply.NoAnswer();
                        // ProtocolError still carries an HTTP status (429, 500, ...); a connection or data error carries none.
                        if (req.result == UnityWebRequest.Result.Success || req.result == UnityWebRequest.Result.ProtocolError)
                        {
                            reply = new HttpReply { Status = (int)req.responseCode, Body = req.downloadHandler.text };
                        }
                        req.Dispose();
                        tcs.TrySetResult(reply);
                    };
                }
                catch (Exception)
                {
                    tcs.TrySetResult(HttpReply.NoAnswer());
                }
                return 0;
            }).ContinueWith(t => { if (t.IsFaulted) tcs.TrySetResult(HttpReply.NoAnswer()); });
            return tcs.Task;
        }
    }

    /// <summary>
    /// Where the player's own API key lives (W2 spec 2.6): PlayerPrefs "slm.api_key". Never written to a file, a log or the
    /// response log. No key means the SLM layer answers from templates (not an error).
    /// </summary>
    public static class SlmKeyStore
    {
        public const string PrefsKey = "slm.api_key";

        private static volatile string _current = "";

        /// <summary>
        /// The key as last loaded or saved. Safe from any thread: PlayerPrefs may only be touched on the main thread, but
        /// the SLM provider reads the key on a worker thread, so it reads this copy.
        /// </summary>
        public static string Current
        {
            get { return _current; }
        }

        /// <summary>Reads PlayerPrefs (main thread only) and refreshes Current.</summary>
        public static string Get()
        {
            _current = PlayerPrefs.GetString(PrefsKey, "");
            return _current;
        }

        /// <summary>Saves (or, when empty, deletes) the key. Main thread only.</summary>
        public static void Set(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                PlayerPrefs.DeleteKey(PrefsKey);
                _current = "";
            }
            else
            {
                _current = key.Trim();
                PlayerPrefs.SetString(PrefsKey, _current);
            }
            PlayerPrefs.Save();
        }
    }
}
