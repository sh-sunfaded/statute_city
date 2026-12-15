using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using StatuteCity.Core;
using StatuteCity.Testing;

namespace StatuteCity.BatchCheck
{
    /// <summary>
    /// Runs the six batch scenarios through the inspection bridge.
    ///
    ///   StatuteCity.BatchCheck [options] -- &lt;launch command ...&gt;
    ///
    /// The launch command starts a bridge host and must make it write bridge.json to "{bridgeJson}", e.g.
    ///   -- dotnet StatuteCity.BridgeHost.dll --bridge-json {bridgeJson}
    ///   -- ./Build/StatuteCity.x86_64 -batchmode -logFile - -bridgeJson {bridgeJson}
    /// Options:
    ///   --scenarios DIR          scenario directory (default tests/batch)
    ///   --attach PATH            use a running bridge for process A (scenario 6 still needs a launch command)
    ///   --report PATH            write the JSON report
    ///   --work DIR               directory for bridge-a.json / bridge-b.json
    ///   --startup-timeout SEC    wait for the host (default 120)
    ///   --with-slm               also call /narrate and /interpret after every turn; the state hash must not change
    ///   --require-screenshot     fail when /screenshot is unavailable (503)
    ///   --no-screenshot          skip /screenshot
    /// Exit codes: 0 all green, 1 failures, 2 usage.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            var o = new BatchOptions();
            string reportPath = null;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "--", StringComparison.Ordinal))
                {
                    o.Launch = new List<string>();
                    for (int j = i + 1; j < args.Length; j++) o.Launch.Add(args[j]);
                    break;
                }
                string next = i + 1 < args.Length ? args[i + 1] : null;
                switch (a)
                {
                    case "--scenarios": if (next == null) return Usage(); o.ScenarioDirectory = next; i++; break;
                    case "--attach": if (next == null) return Usage(); o.AttachBridgeJson = next; i++; break;
                    case "--report": if (next == null) return Usage(); reportPath = next; i++; break;
                    case "--work": if (next == null) return Usage(); o.WorkDirectory = next; i++; break;
                    case "--startup-timeout":
                        if (!int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out int sec)) return Usage();
                        o.StartupTimeout = TimeSpan.FromSeconds(sec);
                        i++;
                        break;
                    case "--require-screenshot": o.RequireScreenshot = true; break;
                    case "--no-screenshot": o.TakeScreenshot = false; break;
                    case "--with-slm": o.WithSlm = true; break;
                    default: return Usage();
                }
            }

            BatchReport report = BatchRunner.Run(o).GetAwaiter().GetResult();
            Console.Out.Write(report.Summary());
            if (reportPath != null)
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(reportPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(reportPath, CanonicalJson.Write(report.ToJson()) + "\n", new UTF8Encoding(false));
            }
            return report.Ok ? 0 : 1;
        }

        private static int Usage()
        {
            Console.Error.WriteLine("usage: StatuteCity.BatchCheck [--scenarios DIR] [--attach PATH] [--report PATH] [--work DIR] [--startup-timeout SEC] [--require-screenshot] [--no-screenshot] [--with-slm] -- <launch command>");
            return 2;
        }
    }
}
