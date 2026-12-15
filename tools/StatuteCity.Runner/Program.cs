using System;
using System.IO;
using System.Text;
using StatuteCity.Core;
using StatuteCity.Testing;

namespace StatuteCity.Runner
{
    /// <summary>
    /// Headless runner for batch scenarios. Used by the cross-process determinism check (batch 6).
    /// Usage: StatuteCity.Runner [--state] scenario.json
    /// Prints the SHA-256 state hash (and, with --state, the canonical JSON on the next line).
    /// Exit codes: 0 ok, 2 usage, 3 scenario/data error.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            bool printState = false;
            string path = null;
            foreach (string a in args)
            {
                if (string.Equals(a, "--state", StringComparison.Ordinal)) printState = true;
                else path = a;
            }
            if (path == null)
            {
                Console.Error.WriteLine("usage: StatuteCity.Runner [--state] scenario.json");
                return 2;
            }
            var engine = Engine.CreateDefault();
            if (!engine.IsOk)
            {
                Console.Error.WriteLine(engine.Error);
                return 3;
            }
            var sc = Scenario.Parse(File.ReadAllText(path, new UTF8Encoding(false)));
            if (!sc.IsOk)
            {
                Console.Error.WriteLine(sc.Error);
                return 3;
            }
            var st = sc.Value.Run(engine.Value);
            if (!st.IsOk)
            {
                Console.Error.WriteLine(st.Error);
                return 3;
            }
            var stdout = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
            stdout.NewLine = "\n";
            stdout.WriteLine(StateSerializer.Hash(st.Value));
            if (printState) stdout.WriteLine(StateSerializer.ToCanonicalJson(st.Value));
            stdout.Flush();
            return 0;
        }
    }
}
