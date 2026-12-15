using System;
using System.Security.Cryptography;
using System.Text;
using StatuteCity.Core;
using StatuteCity.Slm;

namespace StatuteCity.Bridge
{
    /// <summary>
    /// Facade that wires session, router, HTTP server and bridge.json. Hosts (Unity, the headless .NET host,
    /// tests) create one, call Start, and Stop on shutdown.
    /// </summary>
    public sealed class BridgeServer : IDisposable
    {
        private readonly BridgeOptions _options;
        private MiniHttpServer _http;

        public BridgeSession Session { get; }
        public BridgeLog Log { get; }
        public SlmService Slm { get; }
        public string Token { get; }
        public int Port { get { return _http == null ? 0 : _http.Port; } }

        public BridgeServer(Engine engine, BridgeOptions options)
        {
            _options = options ?? new BridgeOptions();
            Log = new BridgeLog(_options.LogCapacity);
            Session = new BridgeSession(engine, _options.InitialSeed);
            var template = new TemplateSlmProvider(engine);
            Slm = new SlmService(_options.SlmProvider ?? template, template, _options.SlmTimeoutMs);
            Token = string.IsNullOrEmpty(_options.Token) ? NewToken() : _options.Token;
        }

        /// <summary>Starts listening and writes bridge.json. Returns the bound port.</summary>
        public Result<int> Start(IBridgeDispatcher dispatcher, IScreenshotProvider screenshots)
        {
            if (_http != null) return Result<int>.Fail(ErrorCodes.Internal, "already started");
            var router = new BridgeRouter(Session, dispatcher ?? new LockDispatcher(), screenshots, _options, Log, Token, Slm);
            var http = new MiniHttpServer(_options, Log, router.Handle);
            string err = http.Start(_options.Port);
            if (err != null) return Result<int>.Fail(ErrorCodes.Internal, err);
            _http = http;
            if (!string.IsNullOrEmpty(_options.BridgeJsonPath))
            {
                err = BridgeFile.Write(_options.BridgeJsonPath, http.Port, Token);
                if (err != null)
                {
                    Stop();
                    return Result<int>.Fail(ErrorCodes.Internal, err);
                }
            }
            Log.Write("bridge listening on 127.0.0.1:" + http.Port + (_options.BridgeJsonPath == null ? "" : ", bridge.json at " + _options.BridgeJsonPath));
            return Result<int>.Ok(http.Port);
        }

        public void Stop()
        {
            if (_http == null) return;
            _http.Stop();
            _http = null;
            BridgeFile.Delete(_options.BridgeJsonPath);
            Log.Write("bridge stopped");
        }

        public void Dispose()
        {
            Stop();
        }

        /// <summary>256-bit random token (OS CSPRNG; unrelated to the game PRNG).</summary>
        public static string NewToken()
        {
            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            var sb = new StringBuilder(64);
            foreach (byte b in bytes) sb.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }
}
