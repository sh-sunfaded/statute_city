using System.Linq;
using StatuteCity.Core;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    /// <summary>The individual cases listed in S1 spec 13.</summary>
    public class SpecSection13Tests
    {
        [Fact]
        public void DeltaIsClippedTo300PerStatute()
        {
            var e = EngineWithKeywords(("巨大", 3, 10000, 0), ("負巨大", 4, -10000, 0));
            var s = e.Reset(1);
            var rep = Submit(e, s, "巨大な予算をつける", "負巨大な削減をする");
            Assert.Equal(300, s.W[3]);
            Assert.Equal(-300, s.W[4]);
            Assert.Equal(300, rep.DeltaAxis[3]);
            Assert.Equal(10000, rep.Rules[0].Delta); // the rule keeps the raw value; clipping happens in the update
        }

        [Fact]
        public void RunEndsExactlyAt800()
        {
            // 300 -> 270+300=570 -> 513+287=800
            var e = EngineWithKeywords(("上げる", 0, 300, 0), ("端数", 0, 287, 0));
            var s = e.Reset(1);
            Submit(e, s, "上げる");
            Submit(e, s, "上げる");
            Assert.False(s.RunEnded);
            Submit(e, s, "端数");
            Assert.Equal(800, s.W[0]);
            Assert.True(s.RunEnded);
            Assert.NotNull(s.EndingId);
            Assert.Equal(3, s.Turn); // not advanced after the end
        }

        [Fact]
        public void RunDoesNotEndAt799()
        {
            var e = EngineWithKeywords(("上げる", 0, 300, 0), ("端数", 0, 286, 0));
            var s = e.Reset(1);
            Submit(e, s, "上げる");
            Submit(e, s, "上げる");
            Submit(e, s, "端数");
            Assert.Equal(799, s.W[0]);
            Assert.False(s.RunEnded);
            Assert.Null(s.EndingId);
            Assert.Equal(4, s.Turn);
        }

        [Fact]
        public void RunEndsAtMinus800()
        {
            var e = EngineWithKeywords(("下げる", 0, -300, 0), ("端数", 0, -287, 0));
            var s = e.Reset(1);
            Submit(e, s, "下げる");
            Submit(e, s, "下げる");
            Submit(e, s, "端数");
            Assert.Equal(-800, s.W[0]);
            Assert.True(s.RunEnded);
        }

        [Fact]
        public void DecayTruncatesTowardZeroForNegativeWeights()
        {
            var e = EngineWithKeywords(("下げる", 0, -7, 0));
            var s = e.Reset(1);
            Submit(e, s, "下げる");          // -7
            Submit(e, s, Filler(1));         // -7*900/1000 = -6.3 -> -6 (toward zero)
            Assert.Equal(-6, s.W[0]);
        }

        [Fact]
        public void RunEndsAfterTwentyTurns()
        {
            var e = DefaultEngine();
            var s = e.Reset(9);
            for (int t = 1; t <= 19; t++)
            {
                Submit(e, s, "[期限:2]" + Filler(t));
                Assert.False(s.RunEnded);
                Assert.Equal(t + 1, s.Turn);
            }
            Submit(e, s, "[期限:2]" + Filler(20));
            Assert.True(s.RunEnded);
            Assert.Equal(20, s.Turn);
            Assert.NotNull(s.EndingId);
            var again = e.SubmitTurn(s, new[] { Filler(21) });
            Assert.False(again.IsOk);
            Assert.Equal(ErrorCodes.RunEnded, again.Error.Code);
        }

        [Fact]
        public void TurnLimitEndingUsesNearestReference()
        {
            var e = DefaultEngine();
            var s = e.Reset(9);
            // Ambiguous statutes keep the "law paradise" hidden ending (average ambiguity < 200) from applying.
            for (int t = 1; t <= 20; t++) Submit(e, s, "[期限:2][曖昧:500]" + Filler(t));
            // All weights are zero: the balanced reference (id 12, origin).
            Assert.Equal(EndingJudge.Judge(s, e.Data.Endings), s.EndingId);
            Assert.Equal(12, s.EndingId);
        }

        [Fact]
        public void HigherHierarchyInvalidatesLowerInSameTurn()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            Submit(e, s, "[階層:1]警察を増員する", "[階層:3]監視カメラを設置する");
            Assert.False(Find(s, "s1-1").IsValid);
            Assert.Equal(InvalidReasons.Preempted, Find(s, "s1-1").InvalidReason);
            Assert.True(Find(s, "s1-2").IsValid);
            Assert.Equal(250, s.W[5]); // only the level-3 statute contributes
        }

        [Fact]
        public void HigherHierarchyInvalidatesLowerFromEarlierTurn()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            Submit(e, s, "[階層:1]警察を増員する");
            Submit(e, s, "[階層:3]刑罰を重くする");
            Assert.False(Find(s, "s1-1").IsValid);
            Assert.True(Find(s, "s2-1").IsValid);
        }

        [Fact]
        public void LowerHierarchyIsPreemptedByExistingHigher()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            Submit(e, s, "[階層:3]刑罰を重くする");
            Submit(e, s, "[階層:1]警察を増員する");
            Assert.True(Find(s, "s1-1").IsValid);
            Assert.False(Find(s, "s2-1").IsValid);
            Assert.Equal(180, s.W[5]); // decay only, the preempted delta is not applied
        }

        [Fact]
        public void SameHierarchyInSameTurnKeepsEarlierStatute()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            Submit(e, s, "[階層:2]警察を増員する", "[階層:2]監視カメラを設置する");
            Assert.True(Find(s, "s1-1").IsValid);
            Assert.False(Find(s, "s1-2").IsValid);
            Assert.Equal(200, s.W[5]);
        }

        [Fact]
        public void SameHierarchyAcrossTurnsAccumulates()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            Submit(e, s, "警察を増員する");
            Submit(e, s, "警察を増員する");
            Assert.True(Find(s, "s1-1").IsValid);
            Assert.True(Find(s, "s2-1").IsValid);
            Assert.Equal(380, s.W[5]);
        }

        [Fact]
        public void SunsetTwoTurnsExpiresOnThirdTurn()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            Submit(e, s, "[期限:2]観光を振興する");
            var st = Find(s, "s1-1");
            Assert.Equal(3, st.ExpiresTurn);
            Assert.True(st.IsValid);
            Submit(e, s, Filler(1));
            Assert.True(st.IsValid);
            Submit(e, s, Filler(2));
            Assert.False(st.IsValid);
            Assert.Equal(InvalidReasons.Expired, st.InvalidReason);
            Assert.Equal(3, st.InvalidatedTurn);
        }

        [Fact]
        public void LoopholeFiresAtSixteenthAndTwentiethValidStatute()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            var r1 = Submit(e, s, Fillers(1, 15));
            Assert.Empty(r1.Loopholes);
            Assert.Equal(0, s.LoopholeCount);

            long before = s.Zones[0].Indicator;
            var r2 = Submit(e, s, Filler(16));
            Assert.Single(r2.Loopholes);
            Assert.Equal(16, r2.Loopholes[0].ValidCount);
            Assert.Equal(1, r2.Loopholes[0].Excess);
            Assert.True(r2.Loopholes[0].Rate < 0);
            Assert.True(s.Zones[0].Indicator < before);
            Assert.Equal(1, s.LoopholeCount);

            var r3 = Submit(e, s, Fillers(17, 3)); // 19 valid
            Assert.Empty(r3.Loopholes);
            Assert.Equal(1, s.LoopholeCount);

            var r4 = Submit(e, s, Filler(20)); // 20 valid = 15 + 4 + 1
            Assert.Single(r4.Loopholes);
            Assert.Equal(20, r4.Loopholes[0].ValidCount);
            Assert.Equal(2, s.LoopholeCount);

            Submit(e, s, Fillers(21, 3)); // 23 valid
            Assert.Equal(2, s.LoopholeCount);
            Submit(e, s, Filler(24)); // 24 valid
            Assert.Equal(3, s.LoopholeCount);
        }

        [Fact]
        public void LoopholeCanFireSeveralTimesInOneTurn()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            var r = Submit(e, s, Fillers(1, 24));
            Assert.Equal(3, r.Loopholes.Count);
            Assert.Equal(new[] { 1, 2, 3 }, r.Loopholes.Select(l => l.Ordinal).ToArray());
        }

        [Fact]
        public void LoopholeCountsOnlyValidStatutes()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            // 15 statutes that expire at turn 3, so after turn 3 they are no longer counted.
            Submit(e, s, Fillers(1, 15).Select(x => "[期限:2]" + x).ToArray());
            Submit(e, s, Filler(100));   // 16 valid at turn 2 -> fires
            Assert.Equal(1, s.LoopholeCount);
            Submit(e, s, Filler(101));   // the 15 expire at turn 3 -> 2 valid
            Assert.Equal(2, s.ValidStatuteCount());
            Assert.Equal(1, s.LoopholeCount);
        }

        [Fact]
        public void PreemptedStatutesAreNotCounted()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            // 16 statutes on the same axis in one turn: only one stays valid.
            var stat = Enumerable.Range(0, 16).Select(i => "警察を増員する" + i).ToArray();
            Submit(e, s, stat);
            Assert.Equal(1, s.ValidStatuteCount());
            Assert.Equal(0, s.LoopholeCount);
        }

        [Fact]
        public void StatuteOutsideDictionaryHasZeroDelta()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            Submit(e, s, "警察を増員する");
            var rep = Submit(e, s, "市の花を桜とする");
            var st = Find(s, "s2-1");
            Assert.True(st.IsValid);
            Assert.Equal(Constants.NoAxis, st.Axis);
            Assert.Equal(0, st.Delta);
            Assert.Null(st.Keyword);
            Assert.Equal(0, rep.Rules[0].Delta);
            Assert.Equal(Constants.NoAxis, rep.Rules[0].Axis);
            Assert.All(rep.DeltaAxis, d => Assert.Equal(0, d));
            Assert.Equal(180, s.W[5]); // decay only
        }

        [Fact]
        public void NegationIsMisreadDeterministically_TaxCut()
        {
            // Known behaviour (duet L8): "減税しない" ("no tax cut") is read as "減税" (tax cut).
            var e = DefaultEngine();
            var a = e.Reset(1);
            var b = e.Reset(1);
            Submit(e, a, "減税しない");
            Submit(e, b, "減税する");
            Assert.Equal(0, Find(a, "s1-1").Axis);
            Assert.Equal(-250, a.W[0]);
            Assert.Equal(b.W, a.W);
        }

        [Fact]
        public void NegationIsMisreadDeterministically_AbolishRegulation()
        {
            // Known behaviour: "規制を廃止する" (deregulation) matches "規制" (regulation, negative on axis index 9).
            var e = DefaultEngine();
            var s = e.Reset(1);
            Submit(e, s, "規制を廃止する");
            var st = Find(s, "s1-1");
            Assert.Equal("規制", st.Keyword);
            Assert.Equal(9, st.Axis);
            Assert.Equal(-150, s.W[9]);
        }
    }
}
