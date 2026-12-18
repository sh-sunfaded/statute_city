using System;
using System.IO;
using System.Text;
using StatuteCity.Core;
using Xunit;

namespace StatuteCity.Core.Tests
{
    public class MedievalEndingTests
    {
        private static string Fixture(string name)
        {
            return File.ReadAllText(Path.Combine(TestSupport.RepoRoot, "tests", "StatuteCity.Core.Tests", "Fixtures", name), new UTF8Encoding(false));
        }

        private static MedievalCoreData LoadData()
        {
            var r = MedievalCoreData.FromJson(
                Fixture("medieval-balance.json"),
                Fixture("medieval-districts.json"),
                Fixture("medieval-keywords.json"),
                Fixture("medieval-endings.json"));
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        private static MedievalState Reset(MedievalEngine e, int seed)
        {
            var r = e.Reset(seed);
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        private static MedievalTurnReport Turn(MedievalEngine e, MedievalState s, params string[] statutes)
        {
            var r = e.SubmitTurn(s, statutes);
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        [Fact]
        public void Turn20AndThreshold_SelectExpectedEnding()
        {
            MedievalCoreData data = LoadData();
            Assert.NotNull(data.Endings);
            MedievalEngine engine = new MedievalEngine(data);
            MedievalState s = Reset(engine, 4242);
            for (int t = 1; t <= 19; t++)
            {
                MedievalTurnReport report = Turn(engine, s, new string[0]);
                Assert.False(s.RunEnded, "run ended early at turn " + t);
                Assert.False(report.RunEnded);
                Assert.Equal(t + 1, s.Turn);
            }
            Assert.Equal(20, s.Turn);
            MedievalTurnReport last = Turn(engine, s, new string[0]);
            Assert.True(s.RunEnded);
            Assert.True(last.RunEnded);
            Assert.True(s.EndingId.HasValue);
            Assert.Equal(s.EndingId, last.EndingId);
            Assert.Equal(20, s.Turn);
            Assert.Equal(MedievalEndingJudge.Judge(s, data.Endings), s.EndingId.Value);
            Assert.Equal(5, s.EndingId.Value);
            Assert.Contains(last.Causes, c => c.Kind == "ending" && c.Outcome == "ending:5");
            var after = engine.SubmitTurn(s, new string[0]);
            Assert.False(after.IsOk);

            // Ending threshold at any earlier turn.
            MedievalState threshold = Reset(engine, 4242);
            threshold.W[15] = 900;
            MedievalTurnReport ended = Turn(engine, threshold, new string[0]);
            Assert.True(threshold.RunEnded);
            Assert.True(ended.RunEnded);
            Assert.True(threshold.EndingId.HasValue);
            Assert.Equal(MedievalEndingJudge.Judge(threshold, data.Endings), threshold.EndingId.Value);
            Assert.Contains(ended.Causes, c => c.Kind == "ending" && c.Cause == "endThreshold");

            MedievalState below = Reset(engine, 4242);
            below.W[15] = 500;
            MedievalTurnReport open = Turn(engine, below, new string[0]);
            Assert.False(below.RunEnded);
            Assert.False(open.RunEnded);
            Assert.Equal(2, below.Turn);

            // Reference tie goes to the smaller ending id.
            var table = new MedievalEndingTable
            {
                References = new[]
                {
                    new MedievalEndingReference { Id = 7, Name = "b", Point = new int[16] },
                    new MedievalEndingReference { Id = 2, Name = "a", Point = new int[16] },
                },
                Hidden = new MedievalHiddenEnding[0],
            };
            var zero = new MedievalState();
            Assert.Equal(2, MedievalEndingJudge.Judge(zero, table));
        }

        [Fact]
        public void HiddenConditions_UseMedievalMetrics()
        {
            MedievalCoreData data = LoadData();
            MedievalEndingTable table = data.Endings;
            Assert.NotNull(table);

            // Hidden 101 matches only with clean water, no fire/flood and high average condition at turn 20.
            MedievalState clean = MedievalCityGenerator.Generate(data, 4242).Value;
            clean.Turn = 20;
            Assert.Equal(0, clean.Network.TotalWaterPollution);
            Assert.Equal(101, MedievalEndingJudge.Judge(clean, table));
            MedievalState dirty = clean.Clone();
            for (int i = 0; i < 50; i++) dirty.FindBuilding(dirty.Buildings[i].Id).Condition = 0;
            int notHidden = MedievalEndingJudge.Judge(dirty, table);
            Assert.NotEqual(101, notHidden);
            Assert.Equal(5, notHidden);

            // Hidden 103 uses the medieval water pollution metric and axis 7 weight.
            MedievalState polluted = MedievalCityGenerator.Generate(data, 4242).Value;
            polluted.Turn = 20;
            polluted.W[7] = -250;
            polluted.Network.TotalWaterPollution = 150;
            Assert.Equal(103, MedievalEndingJudge.Judge(polluted, table));
            polluted.Network.TotalWaterPollution = 99;
            Assert.NotEqual(103, MedievalEndingJudge.Judge(polluted, table));

            // Metric values are read from the medieval state.
            var c = new MedievalEndingCondition { Metric = MedievalEndingMetrics.BuildingCount, Op = ">=", Value = 0 };
            Assert.Equal(clean.Buildings.Count, MedievalEndingJudge.Metric(clean, c));
            c = new MedievalEndingCondition { Metric = MedievalEndingMetrics.Population, Op = ">=", Value = 0 };
            long expectedPop = 0;
            for (int i = 0; i < clean.Districts.Count; i++) expectedPop += clean.Districts[i].Population;
            Assert.Equal(expectedPop, MedievalEndingJudge.Metric(clean, c));
            c = new MedievalEndingCondition { Metric = MedievalEndingMetrics.LandValue, Op = ">=", Value = 0 };
            long expectedLand = 0;
            for (int i = 0; i < clean.Districts.Count; i++) expectedLand += clean.Districts[i].LandValue;
            Assert.Equal(expectedLand, MedievalEndingJudge.Metric(clean, c));
            c = new MedievalEndingCondition { Metric = MedievalEndingMetrics.AvgCondition, Op = ">=", Value = 0 };
            Assert.Equal(1000, MedievalEndingJudge.Metric(clean, c));
            c = new MedievalEndingCondition { Metric = MedievalEndingMetrics.RepairCount, Op = ">=", Value = 0 };
            Assert.Equal(0, MedievalEndingJudge.Metric(clean, c));
            c = new MedievalEndingCondition { Metric = MedievalEndingMetrics.RoadConnectedCount, Op = ">=", Value = 0 };
            int connected = 0;
            for (int i = 0; i < clean.Network.Districts.Count; i++) if (clean.Network.Districts[i].RoadConnected) connected++;
            Assert.Equal(connected, MedievalEndingJudge.Metric(clean, c));
            c = new MedievalEndingCondition { Metric = MedievalEndingMetrics.IsolatedDistrictCount, Op = "<=", Value = 0 };
            int isolated = 0;
            for (int i = 0; i < clean.Network.Districts.Count; i++) if (!clean.Network.Districts[i].RoadConnected) isolated++;
            Assert.Equal(isolated, MedievalEndingJudge.Metric(clean, c));
            c = new MedievalEndingCondition { Metric = MedievalEndingMetrics.WaterSupply, Op = ">=", Value = 0 };
            Assert.Equal(clean.Network.TotalWaterSupply, MedievalEndingJudge.Metric(clean, c));
            c = new MedievalEndingCondition { Metric = MedievalEndingMetrics.WaterPollution, Op = ">=", Value = 0 };
            Assert.Equal(clean.Network.TotalWaterPollution, MedievalEndingJudge.Metric(clean, c));
            c = new MedievalEndingCondition { Metric = MedievalEndingMetrics.WaterShortage, Op = ">=", Value = 0 };
            Assert.Equal(0, MedievalEndingJudge.Metric(clean, c));
            c = new MedievalEndingCondition { Metric = MedievalEndingMetrics.Treasury, Op = ">=", Value = 0 };
            Assert.Equal(clean.Treasury, MedievalEndingJudge.Metric(clean, c));
        }
    }
}
