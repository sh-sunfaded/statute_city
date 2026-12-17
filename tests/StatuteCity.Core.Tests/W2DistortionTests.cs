using System.Linq;
using StatuteCity.Core;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    /// <summary>W2 spec 3 (rule and economic distortion) and the section 11 cases for them.</summary>
    public class W2DistortionTests
    {
        private static Balance Bal()
        {
            return DefaultEngine().Data.Balance;
        }

        /// <summary>A weight that decays (x0.9, truncated toward zero) to exactly `decayed`.</summary>
        private static int PreWeight(int decayed)
        {
            for (int w = -1000; w <= 1000; w++)
            {
                if (w * 900 / 1000 == decayed) return w;
            }
            throw new Xunit.Sdk.XunitException("no pre-weight for " + decayed);
        }

        /// <summary>Runs one turn of a +300 statute on `axis` starting from a weight chosen so the updated weight is `target`.</summary>
        private static GameState PushTo(int axis, int target, int seed = 1)
        {
            var e = EngineWithKeywords(("強化", axis, 300, 1));
            var s = e.Reset(seed);
            s.W[axis] = PreWeight(target - 300);
            Submit(e, s, "強化する");
            Assert.Equal(target, s.W[axis]);
            return s;
        }

        [Theory]
        [InlineData(0)]
        [InlineData(5)]
        [InlineData(9)]
        [InlineData(15)]
        public void RulePlus800ReachesStrictCeilingInEveryZone(int axis)
        {
            var s = PushTo(axis, 800);
            Assert.All(s.Zones, z => Assert.Equal(1000, z.Strictness));
            Assert.All(s.Zones, z => Assert.Equal(2, Distortion.Interpretation(z.Strictness, Bal())));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(5)]
        [InlineData(14)]
        public void RuleMinus800ReachesLaxFloorInEveryZone(int axis)
        {
            var e = EngineWithKeywords(("緩和", axis, -300, 1));
            var s = e.Reset(2);
            s.W[axis] = PreWeight(-800 + 300);
            Submit(e, s, "緩和する");
            Assert.Equal(-800, s.W[axis]);
            Assert.All(s.Zones, z => Assert.Equal(0, z.Strictness));
            Assert.All(s.Zones, z => Assert.Equal(0, Distortion.Interpretation(z.Strictness, Bal())));
        }

        [Fact]
        public void RuleDistortionIsDeterministic()
        {
            var a = PushTo(5, 800, 77);
            var b = PushTo(5, 800, 77);
            Assert.Equal(StateSerializer.Hash(a), StateSerializer.Hash(b));
        }

        [Fact]
        public void RuleDeltaAndInterpretationBands()
        {
            var bal = Bal();
            Assert.Equal(640, Distortion.RuleDelta(800, 0, bal));
            Assert.Equal(-640, Distortion.RuleDelta(-800, 0, bal));
            Assert.Equal(0, Distortion.RuleDelta(0, 1000, bal));
            Assert.Equal(2, Distortion.Interpretation(668, bal));
            Assert.Equal(1, Distortion.Interpretation(667, bal));
            Assert.Equal(1, Distortion.Interpretation(333, bal));
            Assert.Equal(0, Distortion.Interpretation(332, bal));
            Assert.Equal(500, DefaultEngine().Reset(1).Zones[0].Strictness);
        }

        [Fact]
        public void AmbiguityDoublesTheRuleDistortionAndZeroesTheRiaPreview()
        {
            var bal = Bal();
            Assert.Equal(2 * Distortion.RuleDelta(300, 0, bal), Distortion.RuleDelta(300, 1000, bal));
            Assert.Equal(Distortion.RuleDelta(300, 0, bal) * 15 / 10, Distortion.RuleDelta(300, 500, bal));

            var e = DefaultEngine();
            Assert.True(e.Preview("警察を増員する").Value.Score > 0);
            Assert.Equal(0, e.Preview("[曖昧:1000]警察を増員する").Value.Score);

            // Through the engine: the same statute moves the strictness twice as far when it is fully ambiguous.
            var plain = e.Reset(3);
            var vague = e.Reset(3);
            Submit(e, plain, "警察を増員する");
            Submit(e, vague, "[曖昧:1000]警察を増員する");
            int dPlain = plain.Zones[0].Strictness - 500;
            int dVague = vague.Zones[0].Strictness - 500;
            Assert.Equal(2 * dPlain, dVague);
        }

        [Fact]
        public void EconomicRateCases()
        {
            var bal = Bal();
            Assert.Equal(300, Distortion.EconomicRate(500, 0, bal));      // plain
            Assert.Equal(450, Distortion.EconomicRate(500, 400, bal));    // fiscal weight >= +300: x1.5
            Assert.Equal(150, Distortion.EconomicRate(500, -400, bal));   // fiscal weight <= -300: x0.5
            Assert.Equal(-300, Distortion.EconomicRate(-500, 0, bal));    // signed: a negative weight lowers the indicator
            Assert.Equal(-450, Distortion.EconomicRate(-500, 400, bal));
            Assert.Equal(-150, Distortion.EconomicRate(-500, -400, bal));
            // Boundaries of the fiscal band: +300 and -300 count, +299 and -299 do not.
            Assert.Equal(450, Distortion.EconomicRate(500, 300, bal));
            Assert.Equal(300, Distortion.EconomicRate(500, 299, bal));
            Assert.Equal(150, Distortion.EconomicRate(500, -300, bal));
            Assert.Equal(300, Distortion.EconomicRate(500, -299, bal));
        }

        [Fact]
        public void EconomicDistortionChangesTheZoneIndicatorByTheRate()
        {
            // Industrial zone (axis 9) with w=+500 after the update and a neutral fiscal axis: map +500, economic +300.
            var s = PushTo(9, 500, 5);
            var e = DefaultEngine();
            long baseInd = e.Reset(5).Zones[0].Indicator;
            long afterMap = Distortion.ApplyRate(baseInd, 500);
            long afterEconomic = Distortion.ApplyRate(afterMap, 300);
            Assert.Equal(Distortion.ApplyRate(afterEconomic, -50), s.Zones[0].Indicator); // one statute: fixed compliance cost -50
        }

        [Fact]
        public void ZonesAreDistortedInTheFixedOrderMapThenEconomic()
        {
            // Truncation makes the two orders differ for some starting indicators; find one and check the engine uses map -> economic.
            var e = EngineWithKeywords(("強化", 9, 250, 1));
            bool sawDifference = false;
            for (int seed = 1; seed <= 60 && !sawDifference; seed++)
            {
                long b = e.Reset(seed).Zones[0].Indicator;
                long mapFirst = Distortion.ApplyRate(Distortion.ApplyRate(b, 250), 150);
                long econFirst = Distortion.ApplyRate(Distortion.ApplyRate(b, 150), 250);
                mapFirst = Distortion.ApplyRate(mapFirst, -50);   // then the fixed compliance cost of the one statute
                econFirst = Distortion.ApplyRate(econFirst, -50);
                if (mapFirst == econFirst) continue;
                sawDifference = true;
                var s = e.Reset(seed);
                Submit(e, s, "強化する");
                Assert.Equal(mapFirst, s.Zones[0].Indicator);
            }
            Assert.True(sawDifference, "no seed distinguished the two orders");
        }

        [Fact]
        public void EventDistortionComesAfterEconomicAndCompliance()
        {
            // 16 valid statutes: the loophole fires in the same turn as the zone distortions, after them.
            var e = DefaultEngine();
            var s = e.Reset(9);
            var texts = new[] { "企業誘致を進める" }.Concat(Fillers(0, 15)).ToArray();
            long b = s.Zones[0].Indicator;
            var report = Submit(e, s, texts);
            Assert.Single(report.Loopholes);
            long expected = Distortion.ApplyRate(b, report.MapRates[0]);
            expected = Distortion.ApplyRate(expected, report.EconomicRates[0]);
            expected = Distortion.ApplyRate(expected, report.ComplianceRates[0]);
            expected = Distortion.ApplyRate(expected, report.Loopholes[0].Rate);
            Assert.Equal(expected, s.Zones[0].Indicator);
        }

        [Fact]
        public void ReportExposesTheRatesPerZone()
        {
            var e = DefaultEngine();
            var s = e.Reset(4);
            var r = Submit(e, s, "企業誘致を進める");
            Assert.Equal(3, r.MapRates.Length);
            Assert.Equal(3, r.EconomicRates.Length);
            Assert.Equal(250, r.MapRates[0]);
            Assert.Equal(150, r.EconomicRates[0]);
        }

        [Fact]
        public void SnapshotRoundTripKeepsStrictness()
        {
            var s = PushTo(5, 800, 6);
            var back = StateSerializer.FromJson(StateSerializer.ToCanonicalJson(s));
            Assert.True(back.IsOk);
            Assert.Equal(StateSerializer.Hash(s), StateSerializer.Hash(back.Value));
            Assert.Equal(1000, back.Value.Zones[1].Strictness);
        }
    }
}
