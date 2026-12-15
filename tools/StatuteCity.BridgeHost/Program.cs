using System;
using System.Globalization;
using System.Threading;
using StatuteCity.Bridge;
using StatuteCity.Core;

namespace StatuteCity.BridgeHost
{
    /// <summary>
    /// Headless .NET host of the inspection bridge. It runs the same Core and Bridge assemblies as the Unity player,
    /// without graphics, so /screenshot answers 503. Used for batch checks where Unity is not available and in tests.
    ///
    /// Usage: StatuteCity.BridgeHost [--port N] [--token T] [--bridge-json PATH] [--seed N] [--screenshot-dir DIR]
    /// Stops on Ctrl+C / SIGTERM and removes bridge.json. Exit codes: 0 ok, 2 usage, 3 startup failure.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            var options = new BridgeOptions { BridgeJsonPath = "bridge.json" };
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                string next = i + 1 < args.Length ? args[i + 1] : null;
                bool consumed = true;
                switch (a)
                {
                    case "--port": if (!TryInt(next, out options.Port)) return Usage(); break;
                    case "--seed": if (!TryInt(next, out options.InitialSeed)) return Usage(); break;
                    case "--token": if (next == null) return Usage(); options.Token = next; break;
                    case "--bridge-json": if (next == null) return Usage(); options.BridgeJsonPath = next; break;
                    case "--screenshot-dir": if (next == null) return Usage(); options.ScreenshotDirectory = next; break;
                    default: consumed = false; break;
                }
                if (!consumed) return Usage();
                i++;
            }

            var engine = Engine.CreateDefault();
            if (!engine.IsOk)
            {
                Console.Error.WriteLine("data error: " + engine.Error);
                return 3;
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

        private static bool TryInt(string s, out int v)
        {
            return int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v);
        }

        private static int Usage()
        {
            Console.Error.WriteLine("usage: StatuteCity.BridgeHost [--port N] [--token T] [--bridge-json PATH] [--seed N] [--screenshot-dir DIR]");
            return 2;
        }
    }
}
