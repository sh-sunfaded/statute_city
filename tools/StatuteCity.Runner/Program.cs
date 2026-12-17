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
    ///        StatuteCity.Runner --simulate [--law-limit N] [--law-rearm N] [--sweep]   (loophole threshold mock play, W2 spec 6)
    /// Prints the SHA-256 state hash (and, with --state, the canonical JSON on the next line).
    /// Exit codes: 0 ok, 2 usage, 3 scenario/data error.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            bool printState = false;
            string path = null;
            bool simulate = false, sweep = false;
            int lawLimit = -1, lawRearm = -1;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "--state", StringComparison.Ordinal)) printState = true;
                else if (string.Equals(a, "--simulate", StringComparison.Ordinal)) simulate = true;
                else if (string.Equals(a, "--sweep", StringComparison.Ordinal)) sweep = true;
                else if (string.Equals(a, "--law-limit", StringComparison.Ordinal) && i + 1 < args.Length) lawLimit = int.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture);
                else if (string.Equals(a, "--law-rearm", StringComparison.Ordinal) && i + 1 < args.Length) lawRearm = int.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture);
                else path = a;
            }
            if (simulate) return Simulate(lawLimit, lawRearm, sweep);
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

        private static int Simulate(int lawLimit, int lawRearm, bool sweep)
        {
            var bal = Engine.CreateDefault();
            if (!bal.IsOk)
            {
                Console.Error.WriteLine(bal.Error);
                return 3;
            }
            int limit = lawLimit >= 0 ? lawLimit : bal.Value.Data.Balance.LawLimit;
            int rearm = lawRearm >= 0 ? lawRearm : bal.Value.Data.Balance.LawRearm;
            var stdout = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
            stdout.NewLine = "\n";
            if (!sweep)
            {
                stdout.Write(LoopholeSimulation.Report(limit, rearm));
            }
            else
            {
                stdout.WriteLine("LAW_LIMIT LAW_REARM 発火ターン中央値 H102/H104(‰) a/b/c 基準i(8〜15) 基準ii(cが偏る)");
                for (int l = 12; l <= 20; l++)
                {
                    for (int r = 3; r <= 5; r++)
                    {
                        var runs = LoopholeSimulation.Run(l, r);
                        double med = LoopholeSimulation.PooledMedianFirstFire(runs);
                        stdout.WriteLine(l + " " + r + " " + (double.IsNaN(med) ? "-" : med.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))
                            + " " + LoopholeSimulation.ExcessShare(runs[0]) + "/" + LoopholeSimulation.ExcessShare(runs[1]) + "/" + LoopholeSimulation.ExcessShare(runs[2])
                            + " " + (!double.IsNaN(med) && med >= 8 && med <= 15 ? "OK" : "NG") + " " + (LoopholeSimulation.SpamSkewsToExcessEndings(runs) ? "OK" : "NG"));
                    }
                }
            }
            stdout.Flush();
            return 0;
        }
    }
}
