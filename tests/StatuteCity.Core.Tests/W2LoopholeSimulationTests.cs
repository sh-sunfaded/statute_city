using System.Linq;
using StatuteCity.Core;
using StatuteCity.Testing;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    /// <summary>W2 spec 6: the mock play that fixed LAW_LIMIT / LAW_REARM, kept as a regression check on the committed balance.</summary>
    public class W2LoopholeSimulationTests
    {
        [Fact]
        public void CommittedThresholdsAreTheConfirmedOnes()
        {
            var bal = DefaultEngine().Data.Balance;
            Assert.Equal(15, bal.LawLimit);
            Assert.Equal(4, bal.LawRearm);
        }

        [Fact]
        public void PatternsFollowTheSpec()
        {
            var p = SimPattern.Default();
            Assert.Equal(new[] { 2, 2, 2, 2, 2 }, p[0].Schedule());
            Assert.Equal(Enumerable.Repeat(1, 18), p[1].Schedule());   // 18 statutes cannot fill 20 turns: one per turn
            Assert.Equal(20, p[2].Schedule().Length);
            Assert.Equal(30, p[2].Schedule().Sum());
            Assert.All(p[2].Schedule(), n => Assert.True(n >= 1));
            Assert.Empty(p[3].Schedule());
        }

        [Fact]
        public void SimulationIsDeterministic()
        {
            Assert.Equal(LoopholeSimulation.Report(15, 4), LoopholeSimulation.Report(15, 4));
        }

        [Fact]
        public void ConfirmedThresholdsMeetBothCriteria()
        {
            var bal = DefaultEngine().Data.Balance;
            var runs = LoopholeSimulation.Run(bal.LawLimit, bal.LawRearm);
            double median = LoopholeSimulation.PooledMedianFirstFire(runs);
            Assert.InRange(median, 8.0, 15.0);                                   // criterion i
            Assert.True(LoopholeSimulation.SpamSkewsToExcessEndings(runs), "criterion ii");
            Assert.Equal(0, runs[0].Fired);                                      // 10 statutes never exceed the limit
            Assert.Equal(0, runs[3].Runs.Count(r => r.TurnsPlayed > 0));         // no statutes, no run
        }

        [Theory]
        [InlineData(12, 3)]
        [InlineData(12, 5)]
        [InlineData(14, 4)]
        [InlineData(16, 4)]
        [InlineData(16, 5)]
        public void CriteriaSurviveNearbyThresholds(int limit, int rearm)
        {
            var runs = LoopholeSimulation.Run(limit, rearm);
            Assert.InRange(LoopholeSimulation.PooledMedianFirstFire(runs), 8.0, 15.0);
            Assert.True(LoopholeSimulation.SpamSkewsToExcessEndings(runs));
        }
    }
}
