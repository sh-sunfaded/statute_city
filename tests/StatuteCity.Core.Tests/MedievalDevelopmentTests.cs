using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using StatuteCity.Core;
using Xunit;

namespace StatuteCity.Core.Tests
{
    public class MedievalDevelopmentTests
    {
        private static string Fixture(string name)
        {
            return File.ReadAllText(Path.Combine(TestSupport.RepoRoot, "tests", "StatuteCity.Core.Tests", "Fixtures", name), new UTF8Encoding(false));
        }

        private static MedievalCoreData LoadData()
        {
            var r = MedievalCoreData.FromJson(Fixture("medieval-balance.json"), Fixture("medieval-districts.json"), Fixture("medieval-keywords.json"));
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        private static MedievalEngine NewEngine(MedievalCoreData data)
        {
            return new MedievalEngine(data);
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
        public void Development_AppliesStepsInSpecifiedOrder()
        {
            MedievalCoreData data = LoadData();
            MedievalEngine engine = NewEngine(data);
            MedievalState s = Reset(engine, 4242);
            // Old land value before step 5 (step 3 tax revenue must use this old value).
            var oldLand = new Dictionary<string, int>(StringComparer.Ordinal);
            var oldBuildings = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (MedievalDistrict d in s.Districts)
            {
                oldLand[d.Id] = d.LandValue;
                int n = 0;
                for (int i = 0; i < s.Buildings.Count; i++) if (string.Equals(s.Buildings[i].DistrictId, d.Id, StringComparison.Ordinal)) n++;
                oldBuildings[d.Id] = n;
            }
            long oldTreasury = s.Treasury;
            int oldCount = s.Buildings.Count;

            MedievalTurnReport report = Turn(engine, s, "十分金");
            Assert.Equal(250, s.W[0]);
            Assert.Equal(250, report.DeltaAxis[0]);
            Assert.Single(report.Rules);
            Assert.Equal(0, report.Rules[0].Axis);
            Assert.Equal(250, report.Rules[0].Delta);

            // Step 3: district rules already see the new W, but the pre-step-5 land value.
            int idx = 0;
            long sumNet = 0;
            foreach (MedievalDistrict d in s.Districts)
            {
                int taxRate = FixedPoint.Clamp(d.BaseTax + FixedPoint.Mul(s.W[data.Balance.FiscalAxis], data.Balance.TaxWeight), 0, data.Balance.TaxRateMax);
                Assert.Equal(taxRate, report.TaxRates[idx]);
                Assert.Equal(taxRate, d.TaxRate);
                int taxRevenue = FixedPoint.Mul(oldLand[d.Id], taxRate);
                Assert.Equal(taxRevenue, report.TaxRevenues[idx]);
                Assert.Equal(taxRevenue, d.TaxRevenue);
                // Step 3 runs before step 5 construction, so the upkeep uses the pre-turn building count.
                int count = oldBuildings[d.Id];
                int upkeep = d.BaseUpkeep + count * data.Balance.UpkeepPerBuilding - FixedPoint.Mul(s.W[3], data.Balance.UpkeepWeight);
                if (upkeep < 0) upkeep = 0;
                Assert.Equal(upkeep, report.UpkeepCosts[idx]);
                Assert.Equal(upkeep, d.UpkeepCost);
                Assert.Equal(s.W[3] >= data.Balance.InspectionRequiredThreshold, report.InspectionRequired[idx]);
                sumNet += taxRevenue - upkeep;
                idx++;
            }
            Assert.True(report.LandValues.Length == s.Districts.Count);
            Assert.True(report.Populations.Length == s.Districts.Count);
            Assert.True(report.Demands.Length == s.Districts.Count);

            // Step 4: networks computed before step 5 land values.
            Assert.Equal(8, s.Network.Districts.Count);
            Assert.True(s.Network.Find("market").RoadConnected);
            Assert.True(report.LandValues[0] != oldLand["artisan"] || report.Populations[0] != 0);

            // Step 5: construction is applied last in the turn and charged from the treasury.
            Assert.True(s.Buildings.Count > oldCount);
            Assert.Equal(s.Buildings.Count - oldCount, report.ConstructedBuildingIds.Count);
            foreach (string id in report.ConstructedBuildingIds) Assert.NotNull(s.FindBuilding(id));
            long expectedTreasury = oldTreasury + sumNet - (long)report.ConstructedBuildingIds.Count * data.Balance.BuildingCost;
            Assert.Equal(expectedTreasury, s.Treasury);
        }

        [Fact]
        public void LandValue_RespondsToAccessWaterAndPollution()
        {
            MedievalCoreData data = LoadData();
            var gen = MedievalCityGenerator.Generate(data, 4242);
            Assert.True(gen.IsOk);
            MedievalState baseline = gen.Value;
            MedievalRoadNetwork.Recompute(baseline, data.Balance);
            MedievalWaterNetwork.Recompute(baseline, data.Balance);
            MedievalDistrict d = baseline.FindDistrict("market");
            int baseValue = MedievalDevelopmentSimulation.ComputeLandValue(baseline, d, data.Balance);

            MedievalState noAccess = baseline.Clone();
            MedievalDistrictNetworkState na = noAccess.Network.Find("market");
            na.RoadConnected = false;
            na.RoadCapacity = 0;
            na.RoadDistance = 0;
            int noAccessValue = MedievalDevelopmentSimulation.ComputeLandValue(noAccess, noAccess.FindDistrict("market"), data.Balance);
            Assert.True(noAccessValue < baseValue);

            MedievalState poorWater = baseline.Clone();
            MedievalDistrictNetworkState pw = poorWater.Network.Find("market");
            pw.WaterSupply = 0;
            pw.WaterShortage = pw.WaterDemand;
            pw.WaterQuality = 200;
            pw.WaterPollution = 800;
            int poorWaterValue = MedievalDevelopmentSimulation.ComputeLandValue(poorWater, poorWater.FindDistrict("market"), data.Balance);
            Assert.True(poorWaterValue < baseValue);
        }

        [Fact]
        public void Construction_IsDeterministicAndRespectsOneBuildingPerParcel()
        {
            MedievalCoreData data = LoadData();
            MedievalEngine engine = NewEngine(data);
            MedievalState a = Reset(engine, 4242);
            MedievalState b = Reset(engine, 4242);
            MedievalTurnReport ra = Turn(engine, a, "ただの条例");
            MedievalTurnReport rb = Turn(engine, b, "ただの条例");
            Assert.Equal(MedievalStateSerializer.ToCanonicalJson(a), MedievalStateSerializer.ToCanonicalJson(b));
            Assert.Equal(ra.ConstructedBuildingIds, rb.ConstructedBuildingIds);
            Assert.NotEmpty(ra.ConstructedBuildingIds);
            AssertAtMostOneBuildingPerParcel(a);

            // Force one mismatch in the market district so the use-conversion branch is exercised.
            MedievalDistrict market = a.FindDistrict("market");
            MedievalBuilding target = null;
            for (int i = 0; i < a.Buildings.Count; i++)
            {
                if (string.Equals(a.Buildings[i].DistrictId, market.Id, StringComparison.Ordinal))
                {
                    target = a.Buildings[i];
                    break;
                }
            }
            Assert.NotNull(target);
            target.Use = "warehouse";
            target.Type = "warehouse";
            // Keep its ID consistent with its type so the state stays well formed.
            MedievalParcel targetParcel = a.FindParcel(target.ParcelId);
            string oldId = target.Id;
            target.Id = MedievalCityGenerator.BuildingId(market.Id, targetParcel.Col, targetParcel.Row, target.Type);
            targetParcel.BuildingId = target.Id;
            Assert.NotEqual(oldId, target.Id);
            MedievalTurnReport conv = Turn(engine, a, "ただの条例");
            Assert.NotEmpty(conv.ConvertedBuildingIds);
            AssertAtMostOneBuildingPerParcel(a);

            // Fill up to the 384 cap and verify it is never exceeded.
            MedievalState maxed = Reset(engine, 4242);
            int turns = 0;
            while (maxed.Buildings.Count < MedievalConstants.MaxBuildingCount && turns < 30)
            {
                Turn(engine, maxed, "ただの条例");
                turns++;
                Assert.True(maxed.Buildings.Count <= MedievalConstants.MaxBuildingCount);
                AssertAtMostOneBuildingPerParcel(maxed);
            }
            Assert.Equal(MedievalConstants.MaxBuildingCount, maxed.Buildings.Count);
            Turn(engine, maxed, "ただの条例");
            Assert.Equal(MedievalConstants.MaxBuildingCount, maxed.Buildings.Count);
            AssertAtMostOneBuildingPerParcel(maxed);
        }

        [Fact]
        public void TaxesAndUpkeep_UseFixedPoint()
        {
            MedievalCoreData data = LoadData();
            var gen = MedievalCityGenerator.Generate(data, 4242);
            Assert.True(gen.IsOk);
            MedievalState s = gen.Value;
            s.W[data.Balance.FiscalAxis] = 337;
            s.W[3] = -107;
            Assert.Equal(67, FixedPoint.Mul(337, data.Balance.TaxWeight));
            Assert.Equal(-10, FixedPoint.Mul(-107, data.Balance.UpkeepWeight));
            var report = new MedievalTurnReport();
            long before = s.Treasury;
            MedievalDevelopmentSimulation.ApplyDistrictRules(s, data.Balance, report);
            long net = 0;
            for (int i = 0; i < s.Districts.Count; i++)
            {
                MedievalDistrict d = s.Districts[i];
                int expectedTax = FixedPoint.Clamp(d.BaseTax + 67, 0, data.Balance.TaxRateMax);
                Assert.Equal(expectedTax, d.TaxRate);
                Assert.Equal(expectedTax, report.TaxRates[i]);
                int expectedRevenue = FixedPoint.Mul(d.LandValue, expectedTax);
                Assert.Equal(expectedRevenue, d.TaxRevenue);
                Assert.Equal(expectedRevenue, report.TaxRevenues[i]);
                int buildings = 0;
                for (int b = 0; b < s.Buildings.Count; b++) if (string.Equals(s.Buildings[b].DistrictId, d.Id, StringComparison.Ordinal)) buildings++;
                int expectedUpkeep = d.BaseUpkeep + buildings * data.Balance.UpkeepPerBuilding + 10;
                Assert.Equal(expectedUpkeep, d.UpkeepCost);
                Assert.Equal(expectedUpkeep, report.UpkeepCosts[i]);
                Assert.Equal(s.W[3] >= data.Balance.InspectionRequiredThreshold, d.InspectionRequired);
                Assert.Equal(d.InspectionRequired, report.InspectionRequired[i]);
                net += expectedRevenue - expectedUpkeep;
            }
            Assert.Equal(before + net, s.Treasury);
        }

        [Fact]
        public void Conversion_RequiresTemplateForPreferredUse()
        {
            MedievalCoreData data = LoadData();
            var gen = MedievalCityGenerator.Generate(data, 4242);
            Assert.True(gen.IsOk);
            MedievalState s = gen.Value;
            MedievalDistrict outer = s.FindDistrict("outer");
            // Outer uses "trade" as preferred use but its templates only offer "commercial".
            outer.BaseLandValue = 50000;
            MedievalRoadNetwork.Recompute(s, data.Balance);
            MedievalWaterNetwork.Recompute(s, data.Balance);
            var report = new MedievalTurnReport();
            MedievalDevelopmentSimulation.ApplyDevelopment(s, data.Balance, 1, report);
            Assert.True(outer.ConstructionDemand >= data.Balance.ConversionDemandThreshold);
            for (int i = 0; i < report.ConvertedBuildingIds.Count; i++)
            {
                Assert.False(report.ConvertedBuildingIds[i].StartsWith("outer/", StringComparison.Ordinal));
            }
        }

        private static void AssertAtMostOneBuildingPerParcel(MedievalState s)
        {
            var seenParcels = new HashSet<string>(StringComparer.Ordinal);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (MedievalBuilding b in s.Buildings)
            {
                Assert.True(ids.Add(b.Id), "duplicate building id " + b.Id);
                Assert.True(seenParcels.Add(b.ParcelId), "two buildings on parcel " + b.ParcelId);
                MedievalParcel p = s.FindParcel(b.ParcelId);
                Assert.NotNull(p);
                Assert.Equal(b.Id, p.BuildingId);
            }
            foreach (MedievalParcel p in s.Parcels)
            {
                if (!string.IsNullOrEmpty(p.BuildingId)) Assert.NotNull(s.FindBuilding(p.BuildingId));
            }
        }
    }
}
