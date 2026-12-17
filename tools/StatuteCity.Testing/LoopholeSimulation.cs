using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using StatuteCity.Core;

namespace StatuteCity.Testing
{
    /// <summary>One play pattern of the loophole-threshold simulation (W2 spec 6).</summary>
    public sealed class SimPattern
    {
        public string Name;
        public int Turns;           // turns the pattern spans (0 = no statutes at all)
        public int Statutes;        // statutes over those turns
        public int AmbiguityMax;    // each statute gets [曖昧:r] with r uniform in 0..AmbiguityMax (a sloppier drafter has a larger range)

        /// <summary>
        /// The four patterns of the spec. The engine has no turn without a statute, so a pattern with fewer statutes than turns
        /// (b: 18 statutes in 20 turns) is played one statute per turn over as many turns as it has statutes.
        /// </summary>
        public static SimPattern[] Default()
        {
            return new[]
            {
                new SimPattern { Name = "a 短期集中 (5ターンで10本)", Turns = 5, Statutes = 10, AmbiguityMax = 200 },
                new SimPattern { Name = "b 長期分散 (20ターンで18本)", Turns = 20, Statutes = 18, AmbiguityMax = 500 },
                new SimPattern { Name = "c 乱発 (20ターンで30本)", Turns = 20, Statutes = 30, AmbiguityMax = 1000 },
                new SimPattern { Name = "d 無投入 (0本)", Turns = 0, Statutes = 0, AmbiguityMax = 0 },
            };
        }

        /// <summary>Statutes to submit in turn t (1-based) and the number of turns actually played.</summary>
        public int[] Schedule()
        {
            if (Statutes <= 0 || Turns <= 0) return new int[0];
            int turns = Turns;
            int[] s = Spread(Statutes, turns);
            if (s.Any(x => x == 0))
            {
                turns = Statutes;           // one per turn
                s = Spread(Statutes, turns);
            }
            return s;
        }

        private static int[] Spread(int statutes, int turns)
        {
            var r = new int[turns];
            for (int t = 1; t <= turns; t++) r[t - 1] = statutes * t / turns - statutes * (t - 1) / turns;
            return r;
        }
    }

    /// <summary>Result of one simulated run.</summary>
    public sealed class SimRun
    {
        public int Seed;
        public int TurnsPlayed;
        public bool Ended;                // the run ended by itself (|w| >= threshold or the turn limit)
        public int EndingId;              // the ending, or the judgement of the final state when the run did not end ("provisional")
        public int FirstFireTurn;         // turn of the first loophole firing, 0 when it never fired
        public int Fires;
        public int FinalValid;
    }

    /// <summary>Aggregate of the runs of one pattern.</summary>
    public sealed class SimSummary
    {
        public SimPattern Pattern;
        public List<SimRun> Runs = new List<SimRun>();

        public int Fired { get { return Runs.Count(r => r.FirstFireTurn > 0); } }

        public double MedianFirstFire { get { return Median(Runs.Where(r => r.FirstFireTurn > 0).Select(r => r.FirstFireTurn)); } }

        public double MedianTurns { get { return Median(Runs.Select(r => r.TurnsPlayed)); } }

        public double MedianValid { get { return Median(Runs.Select(r => r.FinalValid)); } }

        /// <summary>Share (per mille) of the runs whose ending is one of the given ids.</summary>
        public int ShareOf(params int[] ids)
        {
            if (Runs.Count == 0) return 0;
            return Runs.Count(r => ids.Contains(r.EndingId)) * 1000 / Runs.Count;
        }

        public static double Median(IEnumerable<int> values)
        {
            int[] v = values.OrderBy(x => x).ToArray();
            if (v.Length == 0) return double.NaN;
            if (v.Length % 2 == 1) return v[v.Length / 2];
            return (v[v.Length / 2 - 1] + v[v.Length / 2]) / 2.0;
        }
    }

    /// <summary>
    /// Mock play for the loophole threshold (W2 spec 6): seeds 1..100, four patterns, statutes drawn from the dictionary
    /// (half of them hit a keyword, the rest are filler), each with a random ambiguity. Everything is a function of the seed.
    /// This is a measuring tool, not part of the deterministic core.
    /// </summary>
    public static class LoopholeSimulation
    {
        public const int SeedCount = 100;
        public const int HitPercent = 50;

        public static SimSummary[] Run(int lawLimit, int lawRearm, int hitPercent = HitPercent)
        {
            var data = CoreData.LoadEmbedded();
            if (!data.IsOk) throw new InvalidOperationException(data.Error.ToString());
            data.Value.Balance.LawLimit = lawLimit;
            data.Value.Balance.LawRearm = lawRearm;
            var engine = new Engine(data.Value);
            SimPattern[] patterns = SimPattern.Default();
            var result = new SimSummary[patterns.Length];
            for (int p = 0; p < patterns.Length; p++)
            {
                var sum = new SimSummary { Pattern = patterns[p] };
                for (int seed = 1; seed <= SeedCount; seed++) sum.Runs.Add(Play(engine, patterns[p], p, seed, hitPercent));
                result[p] = sum;
            }
            return result;
        }

        private static SimRun Play(Engine engine, SimPattern pattern, int patternIndex, int seed, int hitPercent)
        {
            var rng = new SplitMix64(unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + (ulong)(patternIndex + 1) * 0xBF58476D1CE4E5B9UL));
            KeywordEntry[] kws = engine.Data.Keywords;
            GameState s = engine.Reset(seed);
            int[] schedule = pattern.Schedule();
            var run = new SimRun { Seed = seed };
            int filler = 0;
            for (int t = 0; t < schedule.Length && !s.RunEnded; t++)
            {
                var texts = new List<string>();
                for (int i = 0; i < schedule[t]; i++)
                {
                    var sb = new StringBuilder();
                    long amb = pattern.AmbiguityMax > 0 ? rng.NextBelow(pattern.AmbiguityMax + 1) : 0;
                    if (amb > 0) sb.Append("[曖昧:").Append(amb.ToString(CultureInfo.InvariantCulture)).Append(']');
                    if (rng.NextBelow(100) < hitPercent) sb.Append(kws[(int)rng.NextBelow(kws.Length)].Keyword).Append("を進める");
                    else sb.Append("記念条例その").Append((++filler).ToString(CultureInfo.InvariantCulture));
                    texts.Add(sb.ToString());
                }
                int firesBefore = s.LoopholeCount;
                var r = engine.SubmitTurn(s, texts);
                if (!r.IsOk) throw new InvalidOperationException(r.Error.ToString());
                if (run.FirstFireTurn == 0 && s.LoopholeCount > firesBefore) run.FirstFireTurn = r.Value.Turn;
            }
            run.TurnsPlayed = schedule.Length == 0 ? 0 : Math.Min(schedule.Length, s.RunEnded ? s.Turn : s.Turn - 1);
            run.Ended = s.RunEnded;
            run.EndingId = s.RunEnded ? s.EndingId.Value : EndingJudge.Judge(s, engine.Data.Endings);
            run.Fires = s.LoopholeCount;
            run.FinalValid = s.ValidStatuteCount();
            return run;
        }

        /// <summary>Median first-firing turn over the runs of patterns a-c that fired (the pooled figure of criterion i).</summary>
        public static double PooledMedianFirstFire(SimSummary[] runs)
        {
            return SimSummary.Median(runs.SelectMany(x => x.Runs).Where(r => r.FirstFireTurn > 0).Select(r => r.FirstFireTurn));
        }

        /// <summary>Share (per mille) of runs ending in H102 or H104.</summary>
        public static int ExcessShare(SimSummary s)
        {
            return s.ShareOf(102, 104);
        }

        /// <summary>Criterion ii: pattern c ends in H102/H104 more often than patterns a and b.</summary>
        public static bool SpamSkewsToExcessEndings(SimSummary[] runs)
        {
            int c = ExcessShare(runs[2]);
            return c > ExcessShare(runs[0]) && c > ExcessShare(runs[1]);
        }

        public static string Report(int lawLimit, int lawRearm)
        {
            SimSummary[] runs = Run(lawLimit, lawRearm);
            var sb = new StringBuilder();
            sb.Append("LAW_LIMIT=").Append(lawLimit).Append(" LAW_REARM=").Append(lawRearm).Append(" seeds=1..").Append(SeedCount).Append('\n');
            foreach (SimSummary s in runs)
            {
                sb.Append(s.Pattern.Name).Append(": 発火 ").Append(s.Fired).Append("/").Append(s.Runs.Count)
                  .Append(", 発火ターン中央値 ").Append(Fmt(s.MedianFirstFire))
                  .Append(", run長中央値 ").Append(Fmt(s.MedianTurns))
                  .Append(", 最終有効条文数中央値 ").Append(Fmt(s.MedianValid))
                  .Append(", 自然終了 ").Append(s.Runs.Count(r => r.Ended)).Append("\n");
                var dist = s.Runs.GroupBy(r => r.EndingId).OrderBy(g => g.Key).Select(g => (g.Key >= 100 ? "H" : "E") + g.Key + "×" + g.Count());
                sb.Append("    エンディング (終了しなかったrunは最終状態の仮判定): ").Append(string.Join(", ", dist)).Append("\n");
            }
            sb.Append("発火ターンの中央値 (a〜c全体): ").Append(Fmt(PooledMedianFirstFire(runs))).Append("\n");
            sb.Append("H102/H104 の割合 (‰): a ").Append(ExcessShare(runs[0])).Append(", b ").Append(ExcessShare(runs[1])).Append(", c ").Append(ExcessShare(runs[2])).Append("\n");
            return sb.ToString();
        }

        private static string Fmt(double d)
        {
            return double.IsNaN(d) ? "-" : d.ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
