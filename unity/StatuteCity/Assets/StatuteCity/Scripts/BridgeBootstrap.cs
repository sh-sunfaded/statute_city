using System;
using System.Globalization;
using System.IO;
using StatuteCity.Bridge;
using StatuteCity.Core;
using StatuteCity.Game.Ui;
using StatuteCity.Slm;
using UnityEngine;

namespace StatuteCity.Game
{
    /// <summary>
    /// Creates the game objects at startup (no scene setup needed) and, when enabled, starts the inspection bridge.
    ///
    /// The bridge starts in the editor, in development builds, in -batchmode, or with -bridge. -noBridge disables it.
    /// On Android and iOS it starts only in development builds (-bridge is ignored in release builds).
    /// Command-line options (player or editor):
    ///   -bridgeJson PATH    where to write bridge.json (default: Application.persistentDataPath/bridge.json)
    ///   -bridgePort N       port (default 0 = any free port)
    ///   -bridgeToken T      fixed token (default: random per launch)
    ///   -bridgeSeed N       seed before the first /reset (default 0)
    ///   -screenshotDir DIR  /screenshot output (default: Application.persistentDataPath/screenshots)
    ///   -slmMock            ignore a saved Gemini key and answer from templates only
    /// The desk (DeskView: uGUI papers on a 3D desk and a flat HUD, two cameras) is what /screenshot captures. The settings dialog of SlmPanel
    /// is IMGUI and not part of /screenshot.
    /// Headless batch run: ./StatuteCity.x86_64 -batchmode -logFile - -bridgeJson /tmp/bridge.json
    /// (do not pass -nographics if /screenshot is needed).
    /// </summary>
    public sealed class BridgeBootstrap : MonoBehaviour
    {
        private BridgeServer _server;
        private MedievalBridgeServer _medievalServer;

        /// <summary>
        /// Explicit ruleset selection for the player/editor. Absent -ruleset/-stateVersion keeps the legacy default.
        /// medieval-city-v1 requires stateVersion 2; any partial or unknown pair is rejected instead of falling back.
        /// </summary>
        public static bool TryResolveSelection(string[] args, out bool medieval, out string error)
        {
            medieval = false;
            error = null;
            string ruleset = null, version = null;
            bool sawRuleset = false, sawVersion = false;
            for (int i = 0; args != null && i < args.Length; i++)
            {
                bool isRuleset = string.Equals(args[i], "-ruleset", StringComparison.Ordinal);
                bool isVersion = string.Equals(args[i], "-stateVersion", StringComparison.Ordinal);
                if (!isRuleset && !isVersion) continue;
                if (i + 1 >= args.Length || string.IsNullOrEmpty(args[i + 1]) || args[i + 1].StartsWith("-", StringComparison.Ordinal))
                {
                    error = args[i] + " requires a value";
                    return false;
                }
                if (isRuleset)
                {
                    sawRuleset = true;
                    ruleset = args[i + 1];
                }
                else
                {
                    sawVersion = true;
                    version = args[i + 1];
                }
                i++;
            }
            if (!sawRuleset && !sawVersion) return true;
            if (ruleset == null || version == null)
            {
                error = "both -ruleset and -stateVersion are required";
                return false;
            }
            if (!string.Equals(ruleset, MedievalConstants.RulesetId, StringComparison.Ordinal))
            {
                error = "unsupported ruleset: " + ruleset;
                return false;
            }
            if (!int.TryParse(version, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int v) || v != MedievalConstants.StateVersion)
            {
                error = "ruleset " + MedievalConstants.RulesetId + " requires stateVersion " + MedievalConstants.StateVersion.ToString(CultureInfo.InvariantCulture);
                return false;
            }
            medieval = true;
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateOnLoad()
        {
            if (FindAnyObjectByType<BridgeBootstrap>() != null) return;
            var go = new GameObject("StatuteCity");
            DontDestroyOnLoad(go);
            go.AddComponent<BridgeBootstrap>();
        }

        private void Awake()
        {
            Application.runInBackground = true;
            if (Application.isBatchMode) Application.targetFrameRate = 30;

            if (!TryResolveSelection(Environment.GetCommandLineArgs(), out bool medieval, out string selectionError))
            {
                Debug.LogError("[StatuteCity] ruleset selection error: " + selectionError);
                if (Application.isBatchMode) Application.Quit(2);
                return;
            }
            if (medieval)
            {
                AwakeMedieval();
                return;
            }

            var engine = Engine.CreateDefault();
            if (!engine.IsOk)
            {
                Debug.LogError("[StatuteCity] data error: " + engine.Error);
                return;
            }

            var dispatcher = gameObject.AddComponent<MainThreadDispatcher>();
            var view = gameObject.AddComponent<DeskView>();

            var options = new BridgeOptions
            {
                BridgeJsonPath = Arg("-bridgeJson") ?? Path.Combine(Application.persistentDataPath, "bridge.json"),
                ScreenshotDirectory = Arg("-screenshotDir") ?? Path.Combine(Application.persistentDataPath, "screenshots"),
                Token = Arg("-bridgeToken"),
                Port = IntArg("-bridgePort", 0),
                InitialSeed = IntArg("-bridgeSeed", 0),
            };

            // The player's own Gemini key (PlayerPrefs, entered in the settings panel) is read at every request. Without a key, or
            // with -slmMock, answers come from templates only. Batch runs and CI never have a key, so they never call the network
            // (W2 spec 2.7).
            SlmKeyStore.Get();   // loads PlayerPrefs once on the main thread; workers read SlmKeyStore.Current
            bool slmMock = HasArg("-slmMock");
            var template = new TemplateSlmProvider(engine.Value, () => UiSettings.Locale == "en");
            SwitchableGeminiProvider slmProvider = null;
            var templates = SlmPromptTemplates.LoadEmbedded();
            if (templates.IsOk)
            {
                slmProvider = new SwitchableGeminiProvider(() => slmMock ? "" : SlmKeyStore.Current, new UnityWebRequestTransport(dispatcher), templates.Value, template, options.SlmTimeoutMs);
                options.SlmProvider = slmProvider;
            }
            else
            {
                Debug.LogWarning("[StatuteCity] SLM templates unavailable, using the mock: " + templates.Error);
            }
            var panel = gameObject.AddComponent<SlmPanel>();

            if (!BridgeEnabled())
            {
                // Without the bridge the game still owns a session; the UI (later stages) drives it directly.
                var session = new BridgeSession(engine.Value, options.InitialSeed);
                panel.Bind(session, new SlmService(options.SlmProvider ?? template, template, options.SlmTimeoutMs), slmProvider);
                view.Bind(session, panel);
                return;
            }

            _server = new BridgeServer(engine.Value, options);
            _server.Log.LineWritten += line => Debug.Log("[StatuteCity.Bridge] " + line);
            panel.Bind(_server.Session, _server.Slm, slmProvider);
            view.Bind(_server.Session, panel);
            var started = _server.Start(dispatcher, new UnityScreenshotProvider(dispatcher, () => view.Cameras));
            if (!started.IsOk)
            {
                Debug.LogError("[StatuteCity] bridge failed to start: " + started.Error);
                _server = null;
                if (Application.isBatchMode) Application.Quit(3);
            }
        }

        private void AwakeMedieval()
        {
            var data = MedievalCoreData.LoadEmbedded();
            if (!data.IsOk)
            {
                Debug.LogError("[StatuteCity] medieval data error: " + data.Error);
                if (Application.isBatchMode) Application.Quit(3);
                return;
            }
            var dispatcher = gameObject.AddComponent<MainThreadDispatcher>();
            var view = gameObject.AddComponent<MedievalDeskView>();
            var options = new BridgeOptions
            {
                BridgeJsonPath = Arg("-bridgeJson") ?? Path.Combine(Application.persistentDataPath, "bridge.json"),
                ScreenshotDirectory = Arg("-screenshotDir") ?? Path.Combine(Application.persistentDataPath, "screenshots"),
                Token = Arg("-bridgeToken"),
                Port = IntArg("-bridgePort", 0),
                InitialSeed = IntArg("-bridgeSeed", 0),
                RulesetId = MedievalConstants.RulesetId,
                StateVersion = MedievalConstants.StateVersion,
            };
            SlmKeyStore.Get();
            bool slmMock = HasArg("-slmMock");
            var template = new MedievalTemplateSlmProvider(data.Value);
            SwitchableGeminiProvider slmProvider = null;
            var templates = SlmPromptTemplates.LoadEmbedded();
            if (templates.IsOk)
            {
                slmProvider = new SwitchableGeminiProvider(() => slmMock ? "" : SlmKeyStore.Current, new UnityWebRequestTransport(dispatcher), templates.Value, template, options.SlmTimeoutMs);
                options.SlmProvider = slmProvider;
            }
            else
            {
                Debug.LogWarning("[StatuteCity] SLM templates unavailable, using the medieval mock: " + templates.Error);
            }
            var panel = gameObject.AddComponent<MedievalSlmPanel>();
            if (!BridgeEnabled())
            {
                var engine = new MedievalEngine(data.Value);
                var session = new MedievalBridgeSession(engine, options.InitialSeed, data.Value);
                var service = new SlmService(options.SlmProvider ?? template, template, options.SlmTimeoutMs);
                panel.Bind(session, service, slmProvider);
                view.Bind(session, panel);
                return;
            }
            _medievalServer = new MedievalBridgeServer(data.Value, options);
            _medievalServer.Log.LineWritten += line => Debug.Log("[StatuteCity.MedievalBridge] " + line);
            panel.Bind(_medievalServer.Session, _medievalServer.Slm, slmProvider);
            view.Bind(_medievalServer.Session, panel);
            var started = _medievalServer.Start(dispatcher, new UnityScreenshotProvider(dispatcher, () => view.Cameras));
            if (!started.IsOk)
            {
                Debug.LogError("[StatuteCity] medieval bridge failed to start: " + started.Error);
                _medievalServer = null;
                if (Application.isBatchMode) Application.Quit(3);
            }
        }

        private void OnApplicationQuit()
        {
            if (_server != null) _server.Stop();
            if (_medievalServer != null) _medievalServer.Stop();
        }

        private void OnDestroy()
        {
            if (_server != null) _server.Stop();
            if (_medievalServer != null) _medievalServer.Stop();
        }

        private static bool BridgeEnabled()
        {
            if (HasArg("-noBridge")) return false;
            // On a phone a release build never opens the bridge, even with -bridge: any app can start the activity with
            // extra command-line arguments, and the permission set of the release app should not grow a debug surface.
            if (Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer) return Debug.isDebugBuild;
            return Application.isEditor || Debug.isDebugBuild || Application.isBatchMode || HasArg("-bridge");
        }

        private static bool HasArg(string name)
        {
            foreach (string a in Environment.GetCommandLineArgs())
            {
                if (string.Equals(a, name, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.Ordinal)) return args[i + 1];
            }
            return null;
        }

        private static int IntArg(string name, int fallback)
        {
            string v = Arg(name);
            return v != null && int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n) ? n : fallback;
        }
    }
}
