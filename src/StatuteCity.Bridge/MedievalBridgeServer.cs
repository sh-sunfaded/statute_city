using System;
using System.Security.Cryptography;
using System.Text;
using StatuteCity.Core;
using StatuteCity.Slm;

namespace StatuteCity.Bridge
{
    /// <summary>Facade for the explicitly selected medieval ruleset. Default BridgeServer remains the legacy 3-zone host.</summary>
    public sealed class MedievalBridgeServer : IDisposable
    {
        private readonly BridgeOptions _options;
        private readonly MedievalCoreData _data;
        private MiniHttpServer _http;

        public MedievalBridgeSession Session { get; }
        public BridgeLog Log { get; }
        public SlmService Slm { get; }
        public string Token { get; }
        public int Port { get { return _http == null ? 0 : _http.Port; } }

        public MedievalBridgeServer(MedievalCoreData data, BridgeOptions options)
            : this(new MedievalEngine(data), data, options)
        {
        }

        public MedievalBridgeServer(MedievalEngine engine, MedievalCoreData data, BridgeOptions options)
        {
            _data = data;
            _options = options ?? new BridgeOptions();
            Log = new BridgeLog(_options.LogCapacity);
            Session = new MedievalBridgeSession(engine, _options.InitialSeed, data);
            var template = new MedievalTemplateSlmProvider(data);
            Slm = new SlmService(_options.SlmProvider ?? template, template, _options.SlmTimeoutMs);
            Token = string.IsNullOrEmpty(_options.Token) ? NewToken() : _options.Token;
        }

        public Result<int> Start(IBridgeDispatcher dispatcher, IScreenshotProvider screenshots)
        {
            if (_http != null) return Result<int>.Fail(ErrorCodes.Internal, "already started");
            var router = new MedievalBridgeRouter(Session, dispatcher ?? new LockDispatcher(), screenshots, _options, Log, Token, Slm);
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
            Log.Write("medieval bridge listening on 127.0.0.1:" + http.Port + (_options.BridgeJsonPath == null ? "" : ", bridge.json at " + _options.BridgeJsonPath));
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
