using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using StatuteCity.Core;
using Xunit;

namespace StatuteCity.Core.Tests
{
    public class MedievalDisasterTests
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
        public void AgingAndRepair_AreDeterministic()
        {
            MedievalCoreData data = LoadData();
            MedievalBalance bal = data.Balance;
            var gen = MedievalCityGenerator.Generate(data, 4242);
            Assert.True(gen.IsOk);
            MedievalState baseState = gen.Value;

            // Determinism: two identical calls produce identical states.
            MedievalState a = baseState.Clone();
            MedievalState b = baseState.Clone();
            var ra = new MedievalTurnReport();
            var rb = new MedievalTurnReport();
            MedievalDisasterSimulation.ApplyAgingAndRepair(a, bal, 1, ra);
            MedievalDisasterSimulation.ApplyAgingAndRepair(b, bal, 1, rb);
            Assert.Equal(MedievalStateSerializer.ToCanonicalJson(a), MedievalStateSerializer.ToCanonicalJson(b));
            Assert.Equal(ra.Repairs.Count, rb.Repairs.Count);

            // Inspection halves aging and records the inspection turn.
            MedievalBuilding wood = null;
            for (int i = 0; i < baseState.Buildings.Count; i++)
            {
                if (string.Equals(baseState.Buildings[i].Material, "wood", StringComparison.Ordinal))
                {
                    wood = baseState.Buildings[i];
                    break;
                }
            }
            Assert.NotNull(wood);
            MedievalState plain = baseState.Clone();
            MedievalState inspected = baseState.Clone();
            inspected.FindDistrict(wood.DistrictId).InspectionRequired = true;
            var rp = new MedievalTurnReport();
            var ri = new MedievalTurnReport();
            MedievalDisasterSimulation.ApplyAgingAndRepair(plain, bal, 1, rp);
            MedievalDisasterSimulation.ApplyAgingAndRepair(inspected, bal, 1, ri);
            int plainCond = plain.FindBuilding(wood.Id).Condition;
            int inspectedCond = inspected.FindBuilding(wood.Id).Condition;
            Assert.Equal(MedievalConstants.ConditionMax - FixedPoint.Mul(bal.AgingPerTurn, bal.WoodAgingMul), plainCond);
            Assert.Equal(MedievalConstants.ConditionMax - FixedPoint.Mul(FixedPoint.Mul(bal.AgingPerTurn, bal.WoodAgingMul), bal.InspectionAgingMul), inspectedCond);
            Assert.True(inspectedCond > plainCond);
            Assert.Equal(0, plain.FindBuilding(wood.Id).InspectedTurn);
            Assert.Equal(1, inspected.FindBuilding(wood.Id).InspectedTurn);

            // Repair triggers at or below the threshold, restores condition, and charges the cost.
            MedievalState repairState = baseState.Clone();
            MedievalBuilding target = repairState.FindBuilding(wood.Id);
            target.Condition = bal.RepairThreshold - 50;
            long before = repairState.Treasury;
            var rr = new MedievalTurnReport();
            MedievalDisasterSimulation.ApplyAgingAndRepair(repairState, bal, 1, rr);
            MedievalBuilding repaired = repairState.FindBuilding(target.Id);
            int expectedAfterAging = bal.RepairThreshold - 50 - FixedPoint.Mul(FixedPoint.Mul(bal.AgingPerTurn, bal.WoodAgingMul), 1);
            // Use the base wood aging rate for this assertion (district may or may not require inspection).
            int aged = repairState.FindDistrict(target.DistrictId).InspectionRequired
                ? FixedPoint.Mul(FixedPoint.Mul(bal.AgingPerTurn, bal.WoodAgingMul), bal.InspectionAgingMul)
                : FixedPoint.Mul(bal.AgingPerTurn, bal.WoodAgingMul);
            expectedAfterAging = bal.RepairThreshold - 50 - aged;
            if (expectedAfterAging < 0) expectedAfterAging = 0;
            Assert.True(repaired.Condition >= expectedAfterAging);
            Assert.Equal(FixedPoint.Clamp(expectedAfterAging + bal.RepairRestore, 0, MedievalConstants.ConditionMax), repaired.Condition);
            Assert.Equal(before - bal.RepairCost, repairState.Treasury);
            Assert.NotEmpty(repairState.Repairs);
            Assert.Equal(target.Id, repairState.Repairs[repairState.Repairs.Count - 1].BuildingId);
            Assert.Equal(bal.RepairCost, repairState.Repairs[repairState.Repairs.Count - 1].Cost);
            Assert.Equal(repaired.Condition, repairState.Repairs[repairState.Repairs.Count - 1].RestoredTo);
            Assert.Equal(1, repaired.RepairCount);

            MedievalState repairCopy = baseState.Clone();
            repairCopy.FindBuilding(wood.Id).Condition = bal.RepairThreshold - 50;
            var rc = new MedievalTurnReport();
            MedievalDisasterSimulation.ApplyAgingAndRepair(repairCopy, bal, 1, rc);
            Assert.Equal(MedievalStateSerializer.ToCanonicalJson(repairState), MedievalStateSerializer.ToCanonicalJson(repairCopy));
        }

        [Fact]
        public void FireAndFlood_UseFixedPrngOrder()
        {
            MedievalCoreData data = LoadData();
            MedievalBalance bal = data.Balance;
            MedievalState original = MedievalCityGenerator.Generate(data, 4242).Value;
            MedievalState state = original.Clone();
            // Raise both risks so that fire and flood certainly occur in this deterministic fixture.
            for (int i = 0; i < state.Buildings.Count; i++) state.Buildings[i].Condition = 600;
            for (int i = 0; i < state.Network.Districts.Count; i++) state.Network.Districts[i].WaterPollution = 800;
            MedievalState reversed = state.Clone();
            reversed.Buildings.Reverse();

            var conditionsBefore = new Dictionary<string, int>(StringComparer.Ordinal);
            var materialBefore = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < state.Buildings.Count; i++)
            {
                conditionsBefore[state.Buildings[i].Id] = state.Buildings[i].Condition;
                materialBefore[state.Buildings[i].Id] = state.Buildings[i].Material;
            }

            var reportA = new MedievalTurnReport();
            var reportB = new MedievalTurnReport();
            MedievalDisasterSimulation.ApplyDisasters(state, bal, 1, reportA);
            MedievalDisasterSimulation.ApplyDisasters(reversed, bal, 1, reportB);

            Assert.Equal(reportA.Disasters.Count, reportB.Disasters.Count);
            for (int i = 0; i < reportA.Disasters.Count; i++)
            {
                Assert.Equal(reportA.Disasters[i].BuildingId, reportB.Disasters[i].BuildingId);
                Assert.Equal(reportA.Disasters[i].Kind, reportB.Disasters[i].Kind);
                Assert.Equal(reportA.Disasters[i].Roll, reportB.Disasters[i].Roll);
                Assert.Equal(reportA.Disasters[i].Risk, reportB.Disasters[i].Risk);
                Assert.Equal(reportA.Disasters[i].Destroyed, reportB.Disasters[i].Destroyed);
            }
            bool sawFire = false, sawFlood = false;
            for (int i = 0; i < reportA.Disasters.Count; i++)
            {
                if (string.Equals(reportA.Disasters[i].Kind, "fire", StringComparison.Ordinal)) sawFire = true;
                if (string.Equals(reportA.Disasters[i].Kind, "flood", StringComparison.Ordinal)) sawFlood = true;
            }
            Assert.True(sawFire, "expected at least one fire with the deterministic test risk");
            Assert.True(sawFlood, "expected at least one flood with the deterministic test risk");

            // Recompute the expected roll stream: buildings sorted by ID, fire roll then flood roll each.
            var sorted = new List<MedievalBuilding>(state.Buildings);
            sorted.Sort((x, y) => string.CompareOrdinal(x.Id, y.Id));
            var expected = new Dictionary<string, int>(StringComparer.Ordinal);
            var rng = new SplitMix64(MedievalDisasterSimulation.TurnSeed(state.Seed, 1));
            for (int i = 0; i < sorted.Count; i++)
            {
                expected[sorted[i].Id + "|fire"] = (int)rng.NextBelow(bal.DisasterChanceScale);
                expected[sorted[i].Id + "|flood"] = (int)rng.NextBelow(bal.DisasterChanceScale);
            }
            for (int i = 0; i < reportA.Disasters.Count; i++)
            {
                MedievalDisasterRecord rec = reportA.Disasters[i];
                Assert.Equal(expected[rec.BuildingId + "|" + rec.Kind], rec.Roll);
                Assert.True(rec.Roll < rec.Risk, "a disaster record must have roll < risk");
            }
        }

        [Fact]
        public void CausalLedger_LinksLawNetworkAndOutcome()
        {
            MedievalCoreData data = LoadData();
            MedievalEngine engine = new MedievalEngine(data);
            MedievalState s = Reset(engine, 4242);
            s.W[4] = -600;
            s.W[7] = -400;
            MedievalTurnReport report = Turn(engine, s, "[階層:3]石畳を敷く");

            Assert.Contains(report.Causes, c => c.Kind == "network" && c.Axis == 4 && c.Outcome.IndexOf("blocked:", StringComparison.Ordinal) >= 0);
            MedievalCausalRecord road = report.Causes.Find(c => c.Kind == "network" && c.Axis == 4);
            Assert.NotNull(road);
            Assert.True(road.Cause.IndexOf("statute=", StringComparison.Ordinal) >= 0);
            Assert.True(road.Cause.IndexOf("石畳", StringComparison.Ordinal) >= 0);
            bool foundBlocked = false;
            for (int i = 0; i < s.Roads.Count; i++)
            {
                if (s.Roads[i].Blocked)
                {
                    foundBlocked = true;
                    Assert.True(road.Outcome.IndexOf(s.Roads[i].Id, StringComparison.Ordinal) >= 0);
                    break;
                }
            }
            Assert.True(foundBlocked, "expected one blocked road edge from the axis 4 weight");

            Assert.Contains(report.Causes, c => c.Kind == "network" && c.Axis == 7 && c.Outcome.IndexOf("polluted:", StringComparison.Ordinal) >= 0);
            bool foundPolluted = false;
            for (int i = 0; i < s.WaterNodes.Count; i++)
            {
                if (string.Equals(s.WaterNodes[i].Kind, "channel", StringComparison.Ordinal) && s.WaterNodes[i].PollutionSource > 0)
                {
                    foundPolluted = true;
                    break;
                }
            }
            Assert.True(foundPolluted, "expected one polluted channel from the axis 7 weight");
            Assert.Contains(report.Causes, c => c.Kind == "development" && c.Outcome.StartsWith("constructed:", StringComparison.Ordinal));
            Assert.Equal(report.Causes.Count, s.Causality.Count);
            for (int i = 0; i < report.Causes.Count; i++)
            {
                Assert.Equal(report.Causes[i].Kind, s.Causality[i].Kind);
                Assert.Equal(report.Causes[i].Outcome, s.Causality[i].Outcome);
            }

            // The same seed and statute sequence produces the same causal ledger.
            MedievalState s2 = Reset(engine, 4242);
            s2.W[4] = -600;
            s2.W[7] = -400;
            MedievalTurnReport r2 = Turn(engine, s2, "[階層:3]石畳を敷く");
            Assert.Equal(report.Causes.Count, r2.Causes.Count);
            Assert.Equal(MedievalStateSerializer.ToCanonicalJson(s), MedievalStateSerializer.ToCanonicalJson(s2));
        }
    }
}
