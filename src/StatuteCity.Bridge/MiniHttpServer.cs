using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace StatuteCity.Bridge
{
    public sealed class HttpRequestData
    {
        public string Method;
        public string Path;
        public Dictionary<string, string> Query = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>Header names are lower-cased (ASCII) on parse.</summary>
        public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.Ordinal);
        public byte[] Body = new byte[0];

        public string Header(string lowerName)
        {
            string v;
            return Headers.TryGetValue(lowerName, out v) ? v : null;
        }
    }

    public sealed class HttpResponseData
    {
        public int Status;
        public string ContentType = "application/json; charset=utf-8";
        public byte[] Body = new byte[0];
        public List<KeyValuePair<string, string>> ExtraHeaders = new List<KeyValuePair<string, string>>();
    }

    /// <summary>
    /// Minimal HTTP/1.1 server on TcpListener, bound to 127.0.0.1 only. One request per connection
    /// (Connection: close), Content-Length bodies only. TcpListener is used instead of HttpListener because
    /// it behaves the same on .NET, Unity Mono and IL2CPP (including Android).
    /// </summary>
    public sealed class MiniHttpServer : IDisposable
    {
        private readonly Func<HttpRequestData, Task<HttpResponseData>> _handler;
        private readonly BridgeOptions _options;
        private readonly BridgeLog _log;
        private TcpListener _listener;
        private Thread _acceptThread;
        private volatile bool _running;

        public int Port { get; private set; }

        public MiniHttpServer(BridgeOptions options, BridgeLog log, Func<HttpRequestData, Task<HttpResponseData>> handler)
        {
            _options = options;
            _log = log;
            _handler = handler;
        }

        public string Start(int port)
        {
            try
            {
                _listener = new TcpListener(IPAddress.Loopback, port);
                _listener.Start();
                Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            }
            catch (Exception ex)
            {
                return "cannot listen on 127.0.0.1:" + port + ": " + ex.Message;
            }
            _running = true;
            _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "StatuteCity.Bridge.Accept" };
            _acceptThread.Start();
            return null;
        }

        public void Stop()
        {
            _running = false;
            try { if (_listener != null) _listener.Stop(); } catch (Exception) { }
        }

        public void Dispose()
        {
            Stop();
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                TcpClient client;
                try
                {
                    client = _listener.AcceptTcpClient();
                }
                catch (Exception)
                {
                    if (!_running) return;
                    continue;
                }
                // Fully asynchronous per connection: no thread-pool thread is blocked while waiting for the client,
                // so a slow or idle client cannot starve other requests (or an in-process client) of threads.
                Task.Run(() => ServeAsync(client));
            }
        }

        private async Task ServeAsync(TcpClient client)
        {
            using (client)
            using (var deadline = new CancellationTokenSource())
            // Closing the socket is the timeout mechanism: it aborts pending reads on .NET, Mono and IL2CPP alike,
            // whereas cancellation tokens on socket reads are not honoured everywhere.
            using (deadline.Token.Register(() => { try { client.Close(); } catch (Exception) { } }))
            {
                try
                {
                    var remote = client.Client.RemoteEndPoint as IPEndPoint;
                    NetworkStream stream = client.GetStream();
                    if (remote == null || !IPAddress.IsLoopback(remote.Address))
                    {
                        await WriteAsync(stream, Simple(403, "forbidden", "only loopback clients are accepted")).ConfigureAwait(false);
                        return;
                    }
                    deadline.CancelAfter(_options.ReadTimeoutMs);
                    ReadOutcome read = await ReadRequestAsync(stream).ConfigureAwait(false);
                    deadline.CancelAfter(Timeout.Infinite); // the handler has its own timeouts
                    if (read.Early != null)
                    {
                        _log.Write("HTTP " + read.Early.Status + " (malformed request)");
                        await WriteAsync(stream, read.Early).ConfigureAwait(false);
                        return;
                    }
                    HttpResponseData resp;
                    try
                    {
                        resp = await _handler(read.Request).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        _log.Write("internal error: " + ex.GetType().Name + ": " + ex.Message);
                        resp = Simple(500, "internal", ex.GetType().Name + ": " + ex.Message);
                    }
                    deadline.CancelAfter(_options.ReadTimeoutMs);
                    await WriteAsync(stream, resp).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    // Client went away or timed out. Nothing to answer, but record it.
                    _log.Write("connection dropped: " + ex.GetType().Name + (deadline.IsCancellationRequested ? " (timeout)" : ""));
                }
            }
        }

        private sealed class ReadOutcome
        {
            public HttpRequestData Request;
            public HttpResponseData Early;
        }

        private static ReadOutcome Fail(int status, string code, string message)
        {
            return new ReadOutcome { Early = Simple(status, code, message) };
        }

        private async Task<ReadOutcome> ReadRequestAsync(Stream stream)
        {
            var buf = new byte[4096];
            var head = new MemoryStream();
            int headerEnd = -1;
            while (headerEnd < 0)
            {
                int n = await stream.ReadAsync(buf, 0, buf.Length).ConfigureAwait(false);
                if (n <= 0) return Fail(400, "bad_request", "connection closed before the request was complete");
                head.Write(buf, 0, n);
                headerEnd = FindHeaderEnd(head.GetBuffer(), (int)head.Length);
                if (headerEnd < 0 && head.Length > _options.MaxHeaderBytes) return Fail(400, "bad_request", "request header too large");
            }
            byte[] all = head.ToArray();
            string headerText = Encoding.ASCII.GetString(all, 0, headerEnd);
            string[] lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] parts = lines[0].Split(' ');
            if (parts.Length != 3 || !parts[2].StartsWith("HTTP/1.", StringComparison.Ordinal)) return Fail(400, "bad_request", "malformed request line");
            var req = new HttpRequestData { Method = parts[0] };
            string target = parts[1];
            int q = target.IndexOf('?');
            req.Path = q < 0 ? target : target.Substring(0, q);
            if (q >= 0 && !ParseQuery(target.Substring(q + 1), req.Query)) return Fail(400, "bad_request", "malformed query string");
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) continue;
                int c = lines[i].IndexOf(':');
                if (c <= 0) return Fail(400, "bad_request", "malformed header");
                req.Headers[AsciiLower(lines[i].Substring(0, c).Trim())] = lines[i].Substring(c + 1).Trim();
            }

            if (req.Header("transfer-encoding") != null) return Fail(400, "bad_request", "chunked bodies are not supported; send Content-Length");
            int length = 0;
            string cl = req.Header("content-length");
            if (cl != null && (!int.TryParse(cl, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out length) || length < 0))
            {
                return Fail(400, "bad_request", "invalid Content-Length");
            }
            if (length > _options.MaxBodyBytes) return Fail(413, "payload_too_large", "body exceeds " + _options.MaxBodyBytes + " bytes");
            if (length > 0 && string.Equals(req.Header("expect"), "100-continue", StringComparison.OrdinalIgnoreCase))
            {
                byte[] cont = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                await stream.WriteAsync(cont, 0, cont.Length).ConfigureAwait(false);
            }
            var body = new byte[length];
            int have = Math.Min(all.Length - (headerEnd + 4), length);
            Array.Copy(all, headerEnd + 4, body, 0, have);
            while (have < length)
            {
                int n = await stream.ReadAsync(body, have, length - have).ConfigureAwait(false);
                if (n <= 0) return Fail(400, "bad_request", "body shorter than Content-Length");
                have += n;
            }
            req.Body = body;
            return new ReadOutcome { Request = req };
        }

        private static int FindHeaderEnd(byte[] b, int len)
        {
            for (int i = 0; i + 3 < len; i++)
            {
                if (b[i] == '\r' && b[i + 1] == '\n' && b[i + 2] == '\r' && b[i + 3] == '\n') return i;
            }
            return -1;
        }

        private static bool ParseQuery(string query, Dictionary<string, string> into)
        {
            if (query.Length == 0) return true;
            foreach (string pair in query.Split('&'))
            {
                if (pair.Length == 0) continue;
                int eq = pair.IndexOf('=');
                string k = eq < 0 ? pair : pair.Substring(0, eq);
                string v = eq < 0 ? "" : pair.Substring(eq + 1);
                try
                {
                    k = Uri.UnescapeDataString(k.Replace('+', ' '));
                    v = Uri.UnescapeDataString(v.Replace('+', ' '));
                }
                catch (Exception)
                {
                    return false;
                }
                into[k] = v;
            }
            return true;
        }

        private static string AsciiLower(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s) sb.Append(ch >= 'A' && ch <= 'Z' ? (char)(ch + 32) : ch);
            return sb.ToString();
        }

        internal static HttpResponseData Simple(int status, string code, string message)
        {
            return BridgeRouter.Error(status, code, message);
        }

        private static async Task WriteAsync(Stream stream, HttpResponseData r)
        {
            var sb = new StringBuilder();
            sb.Append("HTTP/1.1 ").Append(r.Status).Append(' ').Append(Reason(r.Status)).Append("\r\n");
            sb.Append("Content-Type: ").Append(r.ContentType).Append("\r\n");
            sb.Append("Content-Length: ").Append(r.Body.Length).Append("\r\n");
            sb.Append("Cache-Control: no-store\r\n");
            sb.Append("Connection: close\r\n");
            foreach (var h in r.ExtraHeaders) sb.Append(h.Key).Append(": ").Append(h.Value).Append("\r\n");
            sb.Append("\r\n");
            byte[] head = Encoding.ASCII.GetBytes(sb.ToString());
            await stream.WriteAsync(head, 0, head.Length).ConfigureAwait(false);
            await stream.WriteAsync(r.Body, 0, r.Body.Length).ConfigureAwait(false);
            await stream.FlushAsync().ConfigureAwait(false);
        }

        private static string Reason(int status)
        {
            switch (status)
            {
                case 200: return "OK";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 405: return "Method Not Allowed";
                case 413: return "Payload Too Large";
                case 500: return "Internal Server Error";
                case 503: return "Service Unavailable";
                default: return "Status";
            }
        }
    }
}
