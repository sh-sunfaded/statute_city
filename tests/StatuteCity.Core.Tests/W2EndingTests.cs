using System;
using System.Collections.Generic;
using System.Linq;
using StatuteCity.Core;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    /// <summary>W2 spec 5: reference coordinates E01-E12, hidden endings H101-H104 and their checks (5.3).</summary>
    public class W2EndingTests
    {
        // Spec 5.1, sparse form: axis -> value.
        private static readonly Dictionary<int, Dictionary<int, int>> Expected = new Dictionary<int, Dictionary<int, int>>
        {
            { 1, new Dictionary<int, int> { { 0, 700 }, { 13, 300 }, { 12, 200 } } },
            { 2, new Dictionary<int, int> { { 9, 700 }, { 1, -500 }, { 0, -400 } } },
            { 3, new Dictionary<int, int> { { 2, 600 }, { 8, 400 }, { 4, 300 } } },
            { 4, new Dictionary<int, int> { { 3, 700 }, { 5, 400 }, { 7, 200 } } },
            { 5, new Dictionary<int, int> { { 6, 700 }, { 13, 400 }, { 12, 300 } } },
            { 6, new Dictionary<int, int> { { 7, 700 }, { 14, 400 }, { 2, -300 } } },
            { 7, new Dictionary<int, int> { { 10, 700 }, { 9, 400 }, { 11, 300 } } },
            { 8, new Dictionary<int, int> { { 11, 700 }, { 9, 500 }, { 14, 200 } } },
            { 9, new Dictionary<int, int> { { 8, 700 }, { 2, 300 }, { 6, 200 } } },
            { 10, new Dictionary<int, int> { { 15, 700 }, { 12, 300 }, { 0, 300 } } },
            { 11, new Dictionary<int, int> { { 14, 700 }, { 11, 300 }, { 5, 100 } } },
            { 12, new Dictionary<int, int>() },
        };

        private static int[] Point(int id)
        {
            var p = new int[16];
            foreach (var kv in Expected[id]) p[kv.Key] = kv.Value;
            return p;
        }

        public static IEnumerable<object[]> ReferenceIds()
        {
            for (int id = 1; id <= 12; id++) yield return new object[] { id };
        }

        private static GameState StateWith(Engine e, int[] w, int turn = 19)
        {
            var s = e.Reset(1);
            Array.Copy(w, s.W, 16);
            s.Turn = turn;
            return s;
        }

        // ---- the table itself ----

        [Fact]
        public void TableHoldsTwelveReferencesAndFourHiddenEndings()
        {
            var t = DefaultEngine().Data.Endings;
            Assert.Equal(Enumerable.Range(1, 12), t.References.Select(r => r.Id));
            Assert.Equal(new[] { 101, 102, 103, 104 }, t.Hidden.Select(h => h.Id));
        }

        [Theory]
        [MemberData(nameof(ReferenceIds))]
        public void ReferencePointMatchesTheSpecCoordinates(int id)
        {
            var r = DefaultEngine().Data.Endings.References.Single(x => x.Id == id);
            Assert.Equal(Point(id), r.Point);
        }

        [Fact]
        public void HiddenWeightThresholdsStayBelowTheEndThreshold()
        {
            var e = DefaultEngine();
            foreach (var h in e.Data.Endings.Hidden)
            {
                foreach (var c in h.All.Where(c => c.Metric == EndingMetrics.W))
                {
                    Assert.True(Math.Abs(c.Value) < e.Data.Balance.EndThreshold, "H" + h.Id + " axis " + c.Axis);
                }
            }
            // The loader rejects a hidden weight threshold at or above the end threshold.
            var bal = e.Data.Balance;
            var bad = CoreData.ParseEndings("{\"references\":[{\"id\":1,\"name\":\"o\",\"point\":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0]}]," +
                "\"hidden\":[{\"id\":9,\"name\":\"x\",\"all\":[{\"metric\":\"w\",\"axis\":0,\"op\":\">=\",\"value\":800}]}]}", bal);
            Assert.False(bad.IsOk);
        }

        // ---- 5.3: each reference point as the final weight vector ----

        [Theory]
        [MemberData(nameof(ReferenceIds))]
        public void FinalWeightsAtAReferencePointGiveThatEnding(int id)
        {
            var e = DefaultEngine();
            var s = StateWith(e, Point(id));
            Assert.Equal(id, EndingJudge.Judge(s, e.Data.Endings));
            Assert.Equal(id, EndingJudge.Nearest(s.W, e.Data.Endings));
        }

        [Fact]
        public void BalancedTypeIsTheOriginAndWinsTheTieAgainstNobodyCloser()
        {
            var e = DefaultEngine();
            Assert.Equal(12, EndingJudge.Nearest(new int[16], e.Data.Endings));
            // Within +-100 of the origin on every axis it stays the balanced type.
            for (int a = 0; a < 16; a++)
            {
                var w = new int[16];
                w[a] = 100;
                Assert.Equal(12, EndingJudge.Nearest(w, e.Data.Endings));
                w[a] = -100;
                Assert.Equal(12, EndingJudge.Nearest(w, e.Data.Endings));
            }
        }

        [Fact]
        public void ZeroWeightRunEndsAsBalancedTypeWhenNoHiddenEndingApplies()
        {
            var e = DefaultEngine();
            var s = e.Reset(5);
            for (int t = 1; t <= 20; t++) Submit(e, s, "[期限:2][曖昧:500]" + Filler(t));
            Assert.True(s.RunEnded);
            Assert.All(s.W, w => Assert.Equal(0, w));
            Assert.Equal(12, s.EndingId);
        }

        [Fact]
        public void EqualDistanceGoesToTheSmallerIdOnTheRealTable()
        {
            // Half-way between the origin (E12) and any other point is equally far from both: the smaller id wins.
            var e = DefaultEngine();
            for (int id = 1; id <= 11; id++)
            {
                var p = Point(id);
                var half = p.Select(x => x / 2).ToArray();
                long dOrigin = EndingJudge.SquaredDistance(half, new int[16]);
                long dPoint = EndingJudge.SquaredDistance(half, p);
                Assert.Equal(dOrigin, dPoint);
                Assert.Equal(id, EndingJudge.Nearest(half, e.Data.Endings));
            }
        }

        // ---- 5.3: hidden endings, with priority over the references ----

        [Fact]
        public void HiddenEndingsTakePriorityOverTheNearestReference()
        {
            var e = DefaultEngine();
            // H103: w5 = +700, w6 = -500. The nearest reference alone would be something else.
            var w = new int[16];
            w[5] = 700;
            w[6] = -500;
            var s = StateWith(e, w);
            Assert.NotEqual(103, EndingJudge.Nearest(w, e.Data.Endings));
            Assert.Equal(103, EndingJudge.Judge(s, e.Data.Endings));
        }

        [Fact]
        public void LawParadiseConditionsAreIndependentANDs()
        {
            var e = DefaultEngine();
            var h = e.Data.Endings.Hidden.Single(x => x.Id == 101);
            GameState Clean()
            {
                var s = e.Reset(1);
                s.Turn = 20;
                s.Statutes.Add(e.ParseStatute("[曖昧:100]" + Filler(1), 1, 1).Value);
                return s;
            }
            Assert.True(EndingJudge.HiddenMatches(Clean(), h));

            var notYet = Clean(); notYet.Turn = 19;                         // T=20 not reached
            Assert.False(EndingJudge.HiddenMatches(notYet, h));
            var strong = Clean(); strong.W[4] = 300;                        // |w| < 300 on every axis
            Assert.False(EndingJudge.HiddenMatches(strong, h));
            var weak = Clean(); weak.W[4] = -299;
            Assert.True(EndingJudge.HiddenMatches(weak, h));
            var loophole = Clean(); loophole.LoopholeCount = 1;             // no loophole firings
            Assert.False(EndingJudge.HiddenMatches(loophole, h));
            var preempted = Clean(); preempted.Statutes[0].InvalidReason = InvalidReasons.Preempted; preempted.Statutes[0].IsValid = false;
            Assert.False(EndingJudge.HiddenMatches(preempted, h));          // no overridden statute
            var vague = Clean(); vague.Statutes[0].Ambiguity = 200;         // average ambiguity < 200
            Assert.False(EndingJudge.HiddenMatches(vague, h));
            vague.Statutes[0].Ambiguity = 199;
            Assert.True(EndingJudge.HiddenMatches(vague, h));
        }

        [Fact]
        public void FiscalCollapseConditionsAreIndependentANDs()
        {
            var e = DefaultEngine();
            var h = e.Data.Endings.Hidden.Single(x => x.Id == 102);
            var s = e.Reset(1);
            s.W[0] = -600; s.LoopholeCount = 2;
            Assert.True(EndingJudge.HiddenMatches(s, h));
            s.W[0] = -599;
            Assert.False(EndingJudge.HiddenMatches(s, h));
            s.W[0] = -600; s.LoopholeCount = 1;
            Assert.False(EndingJudge.HiddenMatches(s, h));
        }

        [Fact]
        public void SecurityOverWelfareConditionsAreIndependentANDs()
        {
            var e = DefaultEngine();
            var h = e.Data.Endings.Hidden.Single(x => x.Id == 103);
            var s = e.Reset(1);
            s.W[5] = 700; s.W[6] = -500;
            Assert.True(EndingJudge.HiddenMatches(s, h));
            s.W[5] = 699;
            Assert.False(EndingJudge.HiddenMatches(s, h));
            s.W[5] = 700; s.W[6] = -499;
            Assert.False(EndingJudge.HiddenMatches(s, h));
        }

        [Fact]
        public void OverRegulatedSocietyConditionsAreIndependentANDs()
        {
            var e = DefaultEngine();
            var h = e.Data.Endings.Hidden.Single(x => x.Id == 104);
            GameState Make(int valid, int loopholes, int ambiguity)
            {
                var s = e.Reset(1);
                for (int i = 0; i < valid; i++) s.Statutes.Add(e.ParseStatute("[曖昧:" + ambiguity + "]" + Filler(i), 1, i + 1).Value);
                s.LoopholeCount = loopholes;
                return s;
            }
            Assert.True(EndingJudge.HiddenMatches(Make(18, 3, 500), h));
            Assert.False(EndingJudge.HiddenMatches(Make(17, 3, 500), h));
            Assert.False(EndingJudge.HiddenMatches(Make(18, 2, 500), h));
            Assert.False(EndingJudge.HiddenMatches(Make(18, 3, 499), h));
        }

        [Fact]
        public void AverageAmbiguityUsesValidStatutesOnlyAndIsZeroWithNone()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            var c = new EndingCondition { Metric = EndingMetrics.AvgValidAmbiguity, Op = ">=", Value = 0 };
            Assert.Equal(0, EndingJudge.Metric(s, c));
            s.Statutes.Add(e.ParseStatute("[曖昧:600]" + Filler(1), 1, 1).Value);
            s.Statutes.Add(e.ParseStatute("[曖昧:301]" + Filler(2), 1, 2).Value);
            var dead = e.ParseStatute("[曖昧:1000]" + Filler(3), 1, 3).Value;
            dead.IsValid = false;
            s.Statutes.Add(dead);
            Assert.Equal(450, EndingJudge.Metric(s, c));   // (600 + 301) / 2, integer division
        }

        // ---- 5.3: reachability over random statute sequences ----

        /// <summary>
        /// A play style per seed. Random keywords from a few focus axes (with a random sign), noise, random tags and sizes.
        /// The mix is part of the check: a plain uniform draw over all 16 axes almost never builds a coordinate by itself.
        /// </summary>
        private static int Play(Engine e, int seed)
        {
            var rng = new SplitMix64((ulong)seed * 2654435761UL + 17UL);
            var kws = e.Data.Keywords;
            var s = e.Reset(seed);
            int style = seed % 5;
            var focus = new List<int>();
            int nFocus = 1 + (int)rng.NextBelow(3);
            while (focus.Count < nFocus)
            {
                int a = (int)rng.NextBelow(16);
                if (!focus.Contains(a)) focus.Add(a);
            }
            var focusSign = focus.ToDictionary(a => a, a => rng.NextBelow(4) == 0 ? -1 : 1);
            string[] tags = { "", "", "[ナッジ]", "[ナッジ+説明]", "[曖昧:600]", "[曖昧:150]", "[期限:3]" };

            for (int turn = 1; turn <= 20 && !s.RunEnded; turn++)
            {
                var texts = new List<string>();
                int n = 1 + (int)rng.NextBelow(3);
                for (int i = 0; i < n; i++)
                {
                    string tag = tags[(int)rng.NextBelow(tags.Length)];
                    if (style == 4)
                    {
                        // sprawl: many ambiguous filler statutes
                        for (int k = 0; k < 6; k++) texts.Add("[曖昧:600]" + Filler(turn * 100 + k));
                        break;
                    }
                    if (style == 0)
                    {
                        // quiet: fillers only
                        texts.Add("[期限:2]" + Filler(turn * 10 + i));
                        continue;
                    }
                    int axis = focus[(int)rng.NextBelow(focus.Count)];
                    var pool = kws.Where(k => k.Axis == axis && Math.Sign(k.Delta) == focusSign[axis]).ToArray();
                    if (pool.Length == 0) pool = kws.Where(k => k.Axis == axis).ToArray();
                    texts.Add(tag + pool[(int)rng.NextBelow(pool.Length)].Keyword + "を進める");
                    if (style == 3) texts.Add(Filler(turn * 10 + i));   // padding that builds up valid statutes
                }
                var r = e.SubmitTurn(s, texts);
                Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            }
            if (!s.RunEnded) return -1;
            return s.EndingId.Value;
        }

        [Fact]
        public void AtLeastTwelveOfSixteenEndingsAppearOverHundredSeeds()
        {
            var e = DefaultEngine();
            var seen = new SortedDictionary<int, int>();
            for (int seed = 1; seed <= 100; seed++)
            {
                int id = Play(e, seed);
                Assert.True(id > 0, "seed " + seed + " did not end");
                seen[id] = seen.TryGetValue(id, out int c) ? c + 1 : 1;
            }
            Assert.True(seen.Count >= 12, "only " + seen.Count + " endings: " + string.Join(", ", seen.Select(kv => kv.Key + "x" + kv.Value)));
        }
    }
}
