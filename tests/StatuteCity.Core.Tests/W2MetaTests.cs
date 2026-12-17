using System;
using System.Collections.Generic;
using System.Linq;
using StatuteCity.Core;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    /// <summary>W2 spec 4 (nudge, compliance cost, omnibus, capture) and the section 11 cases for them.</summary>
    public class W2MetaTests
    {
        private static Balance Bal()
        {
            return DefaultEngine().Data.Balance;
        }

        // ---- tag parsing ----

        [Theory]
        [InlineData("[ナッジ]公共交通を整備する", NudgeKinds.Nudge)]
        [InlineData("[ナッジ+説明]公共交通を整備する", NudgeKinds.NudgePlusExplanation)]
        [InlineData("［ナッジ＋説明］公共交通を整備する", NudgeKinds.NudgePlusExplanation)]   // full-width, NFKC
        [InlineData("[期限:3][ナッジ][階層:2]公共交通を整備する", NudgeKinds.Nudge)]
        [InlineData("公共交通を整備する", NudgeKinds.None)]
        [InlineData("[ナッジ ]公共交通を整備する", NudgeKinds.Nudge)]
        public void NudgeTagIsParsed(string text, int expected)
        {
            var s = DefaultEngine().ParseStatute(text, 1, 1);
            Assert.True(s.IsOk);
            Assert.Equal(expected, s.Value.Nudge);
        }

        [Fact]
        public void NudgeTagKeepsOtherTagsAndBody()
        {
            var s = DefaultEngine().ParseStatute("[期限:3][ナッジ][階層:2][曖昧:300]公共交通を整備する", 1, 1).Value;
            Assert.Equal(3, s.SunsetTurns);
            Assert.Equal(2, s.Hierarchy);
            Assert.Equal(300, s.Ambiguity);
            Assert.Equal("公共交通", s.Keyword);
        }

        [Fact]
        public void UnknownFlagTagStopsTagParsingAsBefore()
        {
            var tags = TagParser.Parse("[ナッジも]本文");
            Assert.Equal(NudgeKinds.None, tags.Nudge);
            Assert.Equal("[ナッジも]本文", tags.Body);
        }

        // ---- ambiguity (4.1) ----

        [Fact]
        public void ZeroAmbiguityKeepsTheOriginalRia()
        {
            var e = DefaultEngine();
            Assert.Equal(e.Preview("警察を増員する").Value.Score, e.Preview("[曖昧:0]警察を増員する").Value.Score);
            Assert.Equal(200, e.Preview("警察を増員する").Value.Score);
            Assert.Equal(100, e.Preview("[曖昧:500]警察を増員する").Value.Score);
        }

        // ---- nudge (4.2) ----

        [Fact]
        public void NudgeScalesDeltaTo160AndPlusExplanationKeeps200()
        {
            var bal = Bal();
            Assert.Equal(160, Meta.EffectiveDelta(200, NudgeKinds.Nudge, false, bal));
            Assert.Equal(200, Meta.EffectiveDelta(200, NudgeKinds.NudgePlusExplanation, false, bal));
            Assert.Equal(200, Meta.EffectiveDelta(200, NudgeKinds.None, false, bal));
            Assert.Equal(-160, Meta.EffectiveDelta(-200, NudgeKinds.Nudge, false, bal));
        }

        [Fact]
        public void NudgeThroughTheEngineChangesWeightAndHalvesTheCost()
        {
            var e = EngineWithKeywords(("強化", 3, 200, 1));
            var plain = e.Reset(1);
            var nudge = e.Reset(1);
            var explained = e.Reset(1);
            var rp = Submit(e, plain, "強化する");
            var rn = Submit(e, nudge, "[ナッジ]強化する");
            var rx = Submit(e, explained, "[ナッジ+説明]強化する");
            Assert.Equal(200, plain.W[3]);
            Assert.Equal(160, nudge.W[3]);
            Assert.Equal(200, explained.W[3]);
            Assert.Equal(-50, rp.ComplianceRates[0]);
            Assert.Equal(-25, rn.ComplianceRates[0]);
            Assert.Equal(-25, rx.ComplianceRates[0]);
        }

        [Fact]
        public void RiaPreviewShowsTheNudgedDelta()
        {
            var e = DefaultEngine();
            Assert.Equal(160, e.Preview("[ナッジ]警察を増員する").Value.Score);
            Assert.Equal(200, e.Preview("[ナッジ+説明]警察を増員する").Value.Score);
        }

        // ---- compliance cost (4.3) ----

        [Fact]
        public void TenStatutesCostEveryStandardZone500()
        {
            var e = DefaultEngine();
            var s = e.Reset(3);
            long[] before = s.Zones.Select(z => z.Indicator).ToArray();
            var r = Submit(e, s, Fillers(0, 10));
            Assert.All(r.ComplianceRates, x => Assert.Equal(-500, x));
            for (int z = 0; z < 3; z++) Assert.Equal(Distortion.ApplyRate(before[z], -500), s.Zones[z].Indicator);
        }

        [Fact]
        public void ZoneBelow200PaysDouble()
        {
            var e = DefaultEngine();
            var s = e.Reset(3);
            s.Zones[0].Indicator = 150;
            var r = Submit(e, s, Fillers(0, 10));
            Assert.Equal(-1000, r.ComplianceRates[0]);
            Assert.Equal(-500, r.ComplianceRates[1]);
            Assert.Equal(0, s.Zones[0].Indicator);
        }

        [Fact]
        public void SmallZoneBoundaryIs200()
        {
            var bal = Bal();
            Assert.Equal(-100, Meta.ComplianceRate(50, 199, bal));
            Assert.Equal(-50, Meta.ComplianceRate(50, 200, bal));
            Assert.Equal(-1000, Meta.ComplianceRate(5000, 10000, bal));  // clipped to -X
            Assert.Equal(0, Meta.ComplianceRate(0, 0, bal));
        }

        [Fact]
        public void CostIsChargedOncePerStatuteAtEnactmentOnly()
        {
            var e = DefaultEngine();
            var s = e.Reset(8);
            Submit(e, s, Filler(1));
            long after1 = s.Zones[1].Indicator;
            // A turn with a statute that is invalid on arrival costs nothing for it: a lower-level statute on a taken axis.
            var e2 = EngineWithKeywords(("強化", 3, 100, 1));
            var t = e2.Reset(8);
            Submit(e2, t, "[階層:3]強化する");
            var r = Submit(e2, t, "[階層:1]強化する");   // preempted at once
            Assert.Equal(0, r.ComplianceRates[0]);
            Assert.True(after1 > 0);
        }

        [Fact]
        public void PreemptedAndUnmatchedStatutesAreHandledByValidity()
        {
            var e = EngineWithKeywords(("強化", 3, 100, 1));
            var s = e.Reset(2);
            var r = Submit(e, s, "[階層:2]強化する", "強化も進める", Filler(1));   // 2nd preempted in the turn, filler valid
            Assert.Equal(-100, r.ComplianceRates[0]); // 2 valid statutes x 50
        }

        // ---- omnibus (4.4) ----

        /// <summary>Plays 10 turns so that exactly `validAtTurn10` statutes are valid when turn 10 is processed (6..8 supported).</summary>
        private static GameState PlayToTurn10(Engine e, int seed, int validAtTurn10, out TurnReport turn10)
        {
            int permanent = validAtTurn10 - 2; // plus turn 9's and turn 10's short-lived statutes
            var s = e.Reset(seed);
            for (int t = 1; t <= 9; t++)
            {
                Submit(e, s, t <= permanent ? Filler(t) : "[期限:2]" + Filler(t));
            }
            Assert.Equal(10, s.Turn);
            turn10 = Submit(e, s, "[期限:2]" + Filler(10));
            return s;
        }

        [Fact]
        public void OmnibusFiresAtTurnTenWithEightValidStatutes()
        {
            var e = DefaultEngine();
            var s = PlayToTurn10(e, 21, 8, out var report);
            Assert.True(report.OmnibusFired);
            Assert.True(s.OmnibusFired);
            Assert.Contains(report.OmnibusAxis, Bal().OmnibusAxes);
            Assert.Equal(Meta.OmnibusAxis(21, Bal()), report.OmnibusAxis);
            for (int a = 0; a < 16; a++) Assert.Equal(a == report.OmnibusAxis ? -100 : 0, s.W[a]);
        }

        [Fact]
        public void OmnibusDoesNotFireWithSevenValidStatutes()
        {
            var e = DefaultEngine();
            var s = PlayToTurn10(e, 21, 7, out var report);
            Assert.False(report.OmnibusFired);
            Assert.False(s.OmnibusFired);
            Assert.All(s.W, w => Assert.Equal(0, w));
            // It is judged at turn 10 only: more statutes later do not fire it.
            for (int t = 11; t <= 13; t++) Submit(e, s, Fillers(100 * t, 5));
            Assert.False(s.OmnibusFired);
        }

        [Fact]
        public void OmnibusCutsLaterComplianceCostTo70Percent()
        {
            var e = DefaultEngine();
            var s = PlayToTurn10(e, 21, 8, out _);
            var r11 = Submit(e, s, Filler(500));
            Assert.Equal(-35, r11.ComplianceRates[0]);          // 50 * 7 / 10
            var rN = Submit(e, s, "[ナッジ]" + Filler(501));
            Assert.Equal(-17, rN.ComplianceRates[0]);           // nudge first (25), then omnibus (25 * 7 / 10 = 17)
        }

        [Fact]
        public void OmnibusIsJudgedOnlyOnce()
        {
            var e = DefaultEngine();
            var s = PlayToTurn10(e, 21, 8, out _);
            int[] w = (int[])s.W.Clone();
            var r = Submit(e, s, Filler(600));
            Assert.False(r.OmnibusFired);
            for (int a = 0; a < 16; a++) Assert.Equal(w[a] * 900 / 1000, s.W[a]);
        }

        [Fact]
        public void OmnibusAxisIsDeterministicAndVariesWithTheSeed()
        {
            var bal = Bal();
            var seen = new HashSet<int>();
            for (int seed = 1; seed <= 60; seed++)
            {
                int a = Meta.OmnibusAxis(seed, bal);
                Assert.Equal(a, Meta.OmnibusAxis(seed, bal));
                Assert.Contains(a, bal.OmnibusAxes);
                seen.Add(a);
            }
            Assert.True(seen.Count >= 4, "only " + seen.Count + " distinct axes over 60 seeds");
        }

        // ---- capture (4.5) ----

        private static Engine CaptureEngine()
        {
            return EngineWithKeywords(("強化", 3, 100, 1));
        }

        [Fact]
        public void FiveValidStatutesOnOneAxisFixTheAxis()
        {
            var e = CaptureEngine();
            var s = e.Reset(5);
            for (int t = 1; t <= 4; t++)
            {
                Submit(e, s, "強化する");
                Assert.False(s.Captured[3], "captured too early at turn " + t);
            }
            Submit(e, s, "強化する");
            Assert.True(s.Captured[3]);
            Assert.All(Enumerable.Range(0, 16).Where(a => a != 3), a => Assert.False(s.Captured[a]));
        }

        [Fact]
        public void CapturedAxisMultipliesDeltaBy1_5AndDecaysBy1080()
        {
            var e = CaptureEngine();
            var s = e.Reset(5);
            for (int t = 1; t <= 5; t++) Submit(e, s, "強化する");
            Assert.True(s.Captured[3]);
            int before = s.W[3];
            var r = Submit(e, s, "強化する");
            Assert.Equal(150, r.DeltaAxis[3]);                         // 100 * 3 / 2
            Assert.Equal(before * 1080 / 1000 + 150, s.W[3]);          // decay factor 1080, then +150
        }

        [Fact]
        public void CaptureDecayAppliesToTheWeightEvenWithoutNewStatutes()
        {
            var e = CaptureEngine();
            var s = e.Reset(5);
            for (int t = 1; t <= 5; t++) Submit(e, s, "強化する");
            int before = s.W[3];
            Submit(e, s, Filler(1));
            Assert.Equal(Math.Min(1000, before * 1080 / 1000), s.W[3]);
        }

        [Fact]
        public void CapturedAxisIsReleasedBelowTwoValidStatutes()
        {
            var e = CaptureEngine();
            var s = e.Reset(5);
            for (int t = 1; t <= 5; t++) Submit(e, s, "強化する");
            Assert.True(s.Captured[3]);
            // A higher-level statute preempts all five older ones: one valid statute is left on the axis.
            Submit(e, s, "[階層:3]強化する");
            Assert.Equal(1, s.Statutes.Count(x => x.IsValid && x.Axis == 3));
            Assert.False(s.Captured[3]);
        }

        [Fact]
        public void CapturedAxisStaysFixedWhileTwoOrMoreRemain()
        {
            var e = CaptureEngine();
            var s = e.Reset(5);
            Submit(e, s, "強化する");
            Submit(e, s, "強化する");
            s.Captured[3] = true;                      // two valid statutes, fixed
            Submit(e, s, Filler(1));
            Assert.True(s.Captured[3]);
            Submit(e, s, "[階層:3]強化する");           // preempts two: one left
            Assert.False(s.Captured[3]);
        }

        [Fact]
        public void CaptureKeepsTheDeltaRangeAndStacksWithNudge()
        {
            var bal = Bal();
            Assert.Equal(300, Meta.EffectiveDelta(250, NudgeKinds.None, true, bal));   // 375 clipped back to 300
            Assert.Equal(240, Meta.EffectiveDelta(200, NudgeKinds.Nudge, true, bal));  // 200 -> 160 -> 240
            Assert.Equal(300, Meta.EffectiveDelta(200, NudgeKinds.NudgePlusExplanation, true, bal));
            Assert.Equal(-300, Meta.EffectiveDelta(-10000, NudgeKinds.None, true, bal));
        }

        [Fact]
        public void CaptureDoesNotChangeTheComplianceCost()
        {
            var e = CaptureEngine();
            var s = e.Reset(5);
            for (int t = 1; t <= 5; t++) Submit(e, s, "強化する");
            var r = Submit(e, s, "強化する");
            Assert.Equal(-50, r.ComplianceRates[0]);
        }

        // ---- state, determinism, invariants ----

        [Fact]
        public void SnapshotRoundTripKeepsMetaState()
        {
            var e = CaptureEngine();
            var s = e.Reset(5);
            for (int t = 1; t <= 5; t++) Submit(e, s, t == 2 ? "[ナッジ]強化する" : "強化する");
            Assert.True(s.Captured[3]);
            var back = StateSerializer.FromJson(StateSerializer.ToCanonicalJson(s));
            Assert.True(back.IsOk, back.IsOk ? "" : back.Error.ToString());
            Assert.Equal(StateSerializer.Hash(s), StateSerializer.Hash(back.Value));
            Assert.True(back.Value.Captured[3]);
            Assert.Equal(NudgeKinds.Nudge, back.Value.Statutes[1].Nudge);

            var o = PlayToTurn10(DefaultEngine(), 21, 8, out _);
            var back2 = StateSerializer.FromJson(StateSerializer.ToCanonicalJson(o));
            Assert.True(back2.Value.OmnibusFired);
        }

        [Fact]
        public void RestoredStateContinuesLikeTheOriginal()
        {
            var e = DefaultEngine();
            var a = PlayToTurn10(e, 33, 8, out _);
            var b = StateSerializer.FromJson(StateSerializer.ToCanonicalJson(a)).Value;
            Submit(e, a, Filler(900), "[ナッジ]" + Filler(901));
            Submit(e, b, Filler(900), "[ナッジ]" + Filler(901));
            Assert.Equal(StateSerializer.Hash(a), StateSerializer.Hash(b));
        }

        [Fact]
        public void RandomMetaPlayKeepsInvariantsAndIsDeterministic()
        {
            var e = DefaultEngine();
            var kws = e.Data.Keywords;
            string[] tags = { "", "", "[ナッジ]", "[ナッジ+説明]", "[曖昧:700]", "[階層:2]", "[期限:3]", "[階層:3][曖昧:1000]" };
            for (int seed = 1; seed <= 40; seed++)
            {
                string Run(out GameState final)
                {
                    var rng = new SplitMix64((ulong)seed * 7919UL);
                    var s = e.Reset(seed);
                    for (int t = 0; t < 20 && !s.RunEnded; t++)
                    {
                        int n = 1 + (int)rng.NextBelow(6);
                        var texts = new List<string>();
                        for (int i = 0; i < n; i++)
                        {
                            string tag = tags[(int)rng.NextBelow(tags.Length)];
                            texts.Add(tag + kws[(int)rng.NextBelow(kws.Length)].Keyword + "を進める");
                        }
                        Submit(e, s, texts.ToArray());
                        Assert.All(s.W, w => Assert.InRange(w, -1000, 1000));
                        Assert.All(s.Zones, z => { Assert.True(z.Indicator >= 0); Assert.InRange(z.Strictness, 0, 1000); });
                    }
                    final = s;
                    return StateSerializer.Hash(s);
                }
                string h1 = Run(out var f1);
                string h2 = Run(out _);
                Assert.Equal(h1, h2);
                var back = StateSerializer.FromJson(StateSerializer.ToCanonicalJson(f1));
                Assert.True(back.IsOk);
                Assert.Equal(h1, StateSerializer.Hash(back.Value));
            }
        }
    }
}
