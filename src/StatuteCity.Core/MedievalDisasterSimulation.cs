using System.Collections.Generic;

namespace StatuteCity.Core
{
    /// <summary>
    /// Aging, inspection, repair, fire and flood for the medieval-city core (plan A, task A8; design section 5 step 6).
    /// Risks and actual occurrences are kept separate; the seeded SplitMix64 stream is consumed in building-ID order.
    /// </summary>
    public static class MedievalDisasterSimulation
    {
        public static ulong TurnSeed(int seed, int turn)
        {
            unchecked
            {
                return ((ulong)(uint)seed * 0x9E3779B97F4A7C15UL) ^ ((ulong)(uint)turn * 0xBF58476D1CE4E5B9UL);
            }
        }

        public static int FireRisk(MedievalBuilding b, MedievalBalance bal)
        {
            if (b == null || bal == null) return 0;
            int degradation = MedievalConstants.ConditionMax - b.Condition;
            if (degradation < 0) degradation = 0;
            if (degradation > MedievalConstants.ConditionMax) degradation = MedievalConstants.ConditionMax;
            int materialRisk = MaterialFireRisk(b.Material, bal);
            int risk = bal.FireBaseRisk
                + FixedPoint.Mul(materialRisk, degradation)
                + FixedPoint.Mul(bal.FireConditionRisk, degradation);
            return FixedPoint.Clamp(risk, 0, bal.DisasterChanceScale);
        }

        public static int FloodRisk(MedievalBuilding b, MedievalState state, MedievalBalance bal)
        {
            if (b == null || state == null || bal == null) return 0;
            MedievalDistrict d = state.FindDistrict(b.DistrictId);
            MedievalDistrictNetworkState net = state.Network == null ? null : state.Network.Find(b.DistrictId);
            int lowland = d == null ? 0 : FixedPoint.Clamp(d.WaterWeight, 0, MedievalConstants.ConditionMax);
            int pollution = net == null ? 0 : FixedPoint.Clamp(net.WaterPollution, 0, MedievalConstants.ConditionMax);
            int risk = bal.FloodBaseRisk
                + FixedPoint.Mul(bal.FloodWaterRisk, pollution)
                + FixedPoint.Mul(bal.FloodLowlandRisk, lowland);
            return FixedPoint.Clamp(risk, 0, bal.DisasterChanceScale);
        }

        public static void ApplyAgingAndRepair(MedievalState state, MedievalBalance bal, int turn, MedievalTurnReport report)
        {
            if (state == null || bal == null) return;
            List<MedievalBuilding> sorted = SortedBuildings(state.Buildings);
            for (int i = 0; i < sorted.Count; i++)
            {
                MedievalBuilding b = sorted[i];
                MedievalDistrict d = state.FindDistrict(b.DistrictId);
                int aging = FixedPoint.Mul(bal.AgingPerTurn, MaterialAgingMul(b.Material, bal));
                if (d != null && d.InspectionRequired)
                {
                    aging = FixedPoint.Mul(aging, bal.InspectionAgingMul);
                    b.InspectedTurn = turn;
                }
                b.Condition = FixedPoint.Clamp(b.Condition - aging, 0, MedievalConstants.ConditionMax);
            }

            for (int i = 0; i < sorted.Count; i++)
            {
                MedievalBuilding b = sorted[i];
                if (b.Condition > bal.RepairThreshold) continue;
                if (state.Treasury < bal.RepairCost) break;
                int before = b.Condition;
                b.Condition = FixedPoint.Clamp(b.Condition + bal.RepairRestore, 0, MedievalConstants.ConditionMax);
                state.Treasury -= bal.RepairCost;
                b.LastRepairTurn = turn;
                b.RepairCount++;
                var rec = new MedievalRepairRecord
                {
                    Turn = turn,
                    BuildingId = b.Id,
                    DistrictId = b.DistrictId,
                    Cost = bal.RepairCost,
                    RestoredTo = b.Condition,
                };
                state.Repairs.Add(rec);
                if (report != null)
                {
                    report.Repairs.Add(rec.Clone());
                    MedievalDevelopmentSimulation.AddCausal(state, report, new MedievalCausalRecord
                    {
                        Turn = turn,
                        Kind = "disaster",
                        Cause = "condition=" + before.ToString(System.Globalization.CultureInfo.InvariantCulture)
                            + ";threshold=" + bal.RepairThreshold.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        Outcome = "repaired:" + b.Id,
                        Axis = 15,
                        Value = bal.RepairCost,
                    });
                }
            }
        }

        public static void ApplyDisasters(MedievalState state, MedievalBalance bal, int turn, MedievalTurnReport report)
        {
            if (state == null || bal == null) return;
            List<MedievalBuilding> sorted = SortedBuildings(state.Buildings);
            var rng = new SplitMix64(TurnSeed(state.Seed, turn));
            for (int i = 0; i < sorted.Count; i++)
            {
                MedievalBuilding b = sorted[i];
                int fireRoll = (int)rng.NextBelow(bal.DisasterChanceScale);
                int floodRoll = (int)rng.NextBelow(bal.DisasterChanceScale);

                MedievalBuilding live = state.FindBuilding(b.Id);
                if (live == null) continue;
                int fireRisk = FireRisk(live, bal);
                if (fireRoll < fireRisk)
                {
                    ApplyDamage(state, bal, turn, report, live, "fire", fireRisk, fireRoll, bal.FireDamage);
                }

                live = state.FindBuilding(b.Id);
                if (live == null) continue;
                int floodRisk = FloodRisk(live, state, bal);
                if (floodRoll < floodRisk)
                {
                    ApplyDamage(state, bal, turn, report, live, "flood", floodRisk, floodRoll, bal.FloodDamage);
                }
            }
        }

        private static void ApplyDamage(
            MedievalState state,
            MedievalBalance bal,
            int turn,
            MedievalTurnReport report,
            MedievalBuilding b,
            string kind,
            int risk,
            int roll,
            int damage)
        {
            b.Condition = FixedPoint.Clamp(b.Condition - damage, 0, MedievalConstants.ConditionMax);
            bool destroyed = b.Condition <= 0;
            if (destroyed)
            {
                for (int i = 0; i < state.Buildings.Count; i++)
                {
                    if (string.Equals(state.Buildings[i].Id, b.Id, System.StringComparison.Ordinal))
                    {
                        state.Buildings.RemoveAt(i);
                        break;
                    }
                }
                MedievalParcel parcel = state.FindParcel(b.ParcelId);
                if (parcel != null && string.Equals(parcel.BuildingId, b.Id, System.StringComparison.Ordinal))
                {
                    parcel.BuildingId = null;
                }
            }
            var rec = new MedievalDisasterRecord
            {
                Turn = turn,
                Kind = kind,
                DistrictId = b.DistrictId,
                ParcelId = b.ParcelId,
                BuildingId = b.Id,
                Risk = risk,
                Roll = roll,
                Damage = damage,
                Destroyed = destroyed,
            };
            state.Disasters.Add(rec);
            if (report != null)
            {
                report.Disasters.Add(rec.Clone());
                MedievalDevelopmentSimulation.AddCausal(state, report, new MedievalCausalRecord
                {
                    Turn = turn,
                    Kind = "disaster",
                    Cause = "risk=" + risk.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        + ";roll=" + roll.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        + ";material=" + b.Material,
                    Outcome = (destroyed ? "destroyed:" : "damaged:") + b.Id + ":" + kind,
                    Axis = 3,
                    Value = damage,
                });
            }
        }

        private static List<MedievalBuilding> SortedBuildings(List<MedievalBuilding> buildings)
        {
            var sorted = new List<MedievalBuilding>(buildings.Count);
            for (int i = 0; i < buildings.Count; i++) if (buildings[i] != null) sorted.Add(buildings[i]);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return sorted;
        }

        private static int MaterialAgingMul(string material, MedievalBalance bal)
        {
            if (string.Equals(material, "stone", System.StringComparison.Ordinal)) return bal.StoneAgingMul;
            if (string.Equals(material, "brick", System.StringComparison.Ordinal)) return bal.BrickAgingMul;
            return bal.WoodAgingMul;
        }

        private static int MaterialFireRisk(string material, MedievalBalance bal)
        {
            if (string.Equals(material, "stone", System.StringComparison.Ordinal)) return bal.StoneFireRisk;
            if (string.Equals(material, "brick", System.StringComparison.Ordinal)) return bal.BrickFireRisk;
            return bal.WoodFireRisk;
        }
    }
}
