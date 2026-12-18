using System;
using System.Globalization;
using System.Threading;
using StatuteCity.Bridge;
using StatuteCity.Core;
using StatuteCity.Slm;

namespace StatuteCity.BridgeHost
{
    /// <summary>
    /// Headless .NET host of the inspection bridge. It runs the same Core and Bridge assemblies as the Unity player,
    /// without graphics, so /screenshot answers 503. Used for batch checks where Unity is not available and in tests.
    ///
    /// Usage: StatuteCity.BridgeHost [--port N] [--token T] [--bridge-json PATH] [--seed N] [--screenshot-dir DIR] [--gemini]
    ///        [--ruleset medieval-city-v1 --state-version 2]
    /// Without --ruleset the legacy 3-zone default is used. The medieval ruleset must be selected explicitly with both flags.
    /// --gemini: answer /narrate and /interpret with the Gemini API (key in the environment variable STATUTECITY_GEMINI_API_KEY).
    /// Stops on Ctrl+C / SIGTERM and removes bridge.json. Exit codes: 0 ok, 2 usage, 3 startup failure.
    /// </summary>
    public static class Program
    {
        public const string GeminiKeyVariable = "STATUTECITY_GEMINI_API_KEY";

        public static int Main(string[] args)
        {
            var options = new BridgeOptions { BridgeJsonPath = "bridge.json" };
            bool useGemini = false;
            bool stateVersionSet = false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--gemini") { useGemini = true; continue; }
                string next = i + 1 < args.Length ? args[i + 1] : null;
                bool consumed = true;
                switch (a)
                {
                    case "--port": if (!TryInt(next, out options.Port)) return Usage(); break;
                    case "--seed": if (!TryInt(next, out options.InitialSeed)) return Usage(); break;
                    case "--token": if (next == null) return Usage(); options.Token = next; break;
                    case "--bridge-json": if (next == null) return Usage(); options.BridgeJsonPath = next; break;
                    case "--screenshot-dir": if (next == null) return Usage(); options.ScreenshotDirectory = next; break;
                    case "--ruleset": if (next == null) return Usage(); options.RulesetId = next; break;
                    case "--state-version":
                        if (!TryInt(next, out options.StateVersion)) return Usage();
                        stateVersionSet = true;
                        break;
                    default: consumed = false; break;
                }
                if (!consumed) return Usage();
                i++;
            }

            bool medieval = !string.IsNullOrEmpty(options.RulesetId);
            if (medieval)
            {
                if (!string.Equals(options.RulesetId, MedievalConstants.RulesetId, System.StringComparison.Ordinal))
                {
                    Console.Error.WriteLine("unsupported ruleset: " + options.RulesetId);
                    return 2;
                }
                if (!stateVersionSet || options.StateVersion != MedievalConstants.StateVersion)
                {
                    Console.Error.WriteLine("ruleset " + MedievalConstants.RulesetId + " requires --state-version " + MedievalConstants.StateVersion.ToString(CultureInfo.InvariantCulture));
                    return 2;
                }
            }
            else if (stateVersionSet)
            {
                Console.Error.WriteLine("--state-version requires --ruleset");
                return 2;
            }

            if (medieval) return RunMedieval(options, useGemini);

            var engine = Engine.CreateDefault();
            if (!engine.IsOk)
            {
                Console.Error.WriteLine("data error: " + engine.Error);
                return 3;
            }
            if (useGemini)
            {
                // Real model for manual checks only; the batch runs without this flag and never touches the network.
                string key = Environment.GetEnvironmentVariable(GeminiKeyVariable);
                var templates = SlmPromptTemplates.LoadEmbedded();
                if (!GeminiSlmProvider.HasKey(key)) { Console.Error.WriteLine("--gemini needs the key in the environment variable " + GeminiKeyVariable); return 2; }
                if (!templates.IsOk) { Console.Error.WriteLine("data error: " + templates.Error); return 3; }
                options.SlmProvider = new GeminiSlmProvider(key, new HttpClientTransport(), templates.Value, options.SlmTimeoutMs);
            }
            using var server = new BridgeServer(engine.Value, options);
            server.Log.LineWritten += line => Console.Out.WriteLine(line);
            var started = server.Start(new LockDispatcher(), null);
            if (!started.IsOk)
            {
                Console.Error.WriteLine(started.Error);
                return 3;
            }

            var stop = new ManualResetEventSlim(false);
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Set(); };
            AppDomain.CurrentDomain.ProcessExit += (_, _) => { stop.Set(); server.Stop(); };
            stop.Wait();
            server.Stop();
            return 0;
        }

        private static int RunMedieval(BridgeOptions options, bool useGemini)
        {
            var data = MedievalCoreData.LoadEmbedded();
            if (!data.IsOk)
            {
                Console.Error.WriteLine("data error: " + data.Error);
                return 3;
            }
            if (useGemini)
            {
                string key = Environment.GetEnvironmentVariable(GeminiKeyVariable);
                var templates = SlmPromptTemplates.LoadEmbedded();
                if (!GeminiSlmProvider.HasKey(key)) { Console.Error.WriteLine("--gemini needs the key in the environment variable " + GeminiKeyVariable); return 2; }
                if (!templates.IsOk) { Console.Error.WriteLine("data error: " + templates.Error); return 3; }
                options.SlmProvider = new GeminiSlmProvider(key, new HttpClientTransport(), templates.Value, options.SlmTimeoutMs);
            }
            using var server = new MedievalBridgeServer(data.Value, options);
            server.Log.LineWritten += line => Console.Out.WriteLine(line);
            var started = server.Start(new LockDispatcher(), null);
            if (!started.IsOk)
            {
                Console.Error.WriteLine(started.Error);
                return 3;
            }
            var stop = new ManualResetEventSlim(false);
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Set(); };
            AppDomain.CurrentDomain.ProcessExit += (_, _) => { stop.Set(); server.Stop(); };
            stop.Wait();
            server.Stop();
            return 0;
        }

        private static bool TryInt(string s, out int v)
        {
            return int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v);
        }

        private static int Usage()
        {
            Console.Error.WriteLine("usage: StatuteCity.BridgeHost [--port N] [--token T] [--bridge-json PATH] [--seed N] [--screenshot-dir DIR] [--gemini] [--ruleset medieval-city-v1 --state-version 2]");
            return 2;
        }
    }
}
