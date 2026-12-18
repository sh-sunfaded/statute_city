using System.Collections.Generic;

namespace StatuteCity.Core
{
    /// <summary>
    /// District rules and development for the medieval-city core (plan A, task A7; design section 5 steps 3 and 5).
    /// All arithmetic is integer or FixedPoint and every scan/tie-break uses ordinal order or a stable hash.
    /// </summary>
    public static class MedievalDevelopmentSimulation
    {
        public static void ApplyDistrictRules(MedievalState state, MedievalBalance bal, MedievalTurnReport report)
        {
            if (state == null || bal == null) return;
            int n = state.Districts.Count;
            if (report.TaxRates.Length != n) report.TaxRates = new int[n];
            if (report.TaxRevenues.Length != n) report.TaxRevenues = new int[n];
            if (report.UpkeepCosts.Length != n) report.UpkeepCosts = new int[n];
            if (report.InspectionRequired.Length != n) report.InspectionRequired = new bool[n];

            for (int i = 0; i < n; i++)
            {
                MedievalDistrict d = state.Districts[i];
                int taxRate = FixedPoint.Clamp(
                    d.BaseTax + FixedPoint.Mul(state.W[bal.FiscalAxis], bal.TaxWeight),
                    0,
                    bal.TaxRateMax);
                int revenue = FixedPoint.Mul(d.LandValue, taxRate);
                int count = CountBuildings(state, d.Id);
                int upkeep = d.BaseUpkeep + count * bal.UpkeepPerBuilding
                    - FixedPoint.Mul(state.W[3], bal.UpkeepWeight);
                if (upkeep < 0) upkeep = 0;
                bool inspection = state.W[3] >= bal.InspectionRequiredThreshold;

                d.TaxRate = taxRate;
                d.TaxRevenue = revenue;
                d.UpkeepCost = upkeep;
                d.InspectionRequired = inspection;
                state.Treasury += (long)revenue - upkeep;

                report.TaxRates[i] = taxRate;
                report.TaxRevenues[i] = revenue;
                report.UpkeepCosts[i] = upkeep;
                report.InspectionRequired[i] = inspection;
            }
        }

        /// <summary>
        /// Land value from road access, water coverage/quality, land use, pollution and appeal (integer score 0..1000 terms).
        /// The value is read from state.Network and the district's current use mix, so it is valid at any point in step 5.
        /// </summary>
        public static int ComputeLandValue(MedievalState state, MedievalDistrict district, MedievalBalance bal)
        {
            if (state == null || district == null || bal == null) return 0;
            MedievalDistrictNetworkState net = state.Network == null ? null : state.Network.Find(district.Id);
            int access = ComputeAccessScore(net, bal);
            int water = ComputeWaterScore(net);
            int pollution = ComputePollution(net, district);
            int useScore = ComputeUseScore(state, district);
            int appeal = ComputeAppeal(district, water, pollution, useScore, bal);
            int value = district.BaseLandValue
                + FixedPoint.Mul(access, bal.LandValueAccessWeight)
                + FixedPoint.Mul(water, bal.LandValueWaterWeight)
                + FixedPoint.Mul(useScore, bal.LandValueUseWeight)
                - FixedPoint.Mul(pollution, bal.LandValuePollutionWeight)
                + FixedPoint.Mul(appeal, bal.LandValueAppealWeight);
            return FixedPoint.Clamp(value, bal.LandValueMin, bal.LandValueMax);
        }

        public static void ApplyDevelopment(MedievalState state, MedievalBalance bal, int turn, MedievalTurnReport report)
        {
            if (state == null || bal == null) return;
            int n = state.Districts.Count;
            if (report.LandValues.Length != n) report.LandValues = new int[n];
            if (report.Populations.Length != n) report.Populations = new int[n];
            if (report.Demands.Length != n) report.Demands = new int[n];

            // Update land value, appeal, population and construction demand district by district in state order.
            for (int i = 0; i < n; i++)
            {
                MedievalDistrict d = state.Districts[i];
                MedievalDistrictNetworkState net = state.Network == null ? null : state.Network.Find(d.Id);
                int access = ComputeAccessScore(net, bal);
                int water = ComputeWaterScore(net);
                int pollution = ComputePollution(net, d);
                int useScore = ComputeUseScore(state, d);
                int appeal = ComputeAppeal(d, water, pollution, useScore, bal);
                int landValue = FixedPoint.Clamp(
                    d.BaseLandValue
                    + FixedPoint.Mul(access, bal.LandValueAccessWeight)
                    + FixedPoint.Mul(water, bal.LandValueWaterWeight)
                    + FixedPoint.Mul(useScore, bal.LandValueUseWeight)
                    - FixedPoint.Mul(pollution, bal.LandValuePollutionWeight)
                    + FixedPoint.Mul(appeal, bal.LandValueAppealWeight),
                    bal.LandValueMin,
                    bal.LandValueMax);

                int growth = bal.PopulationGrowthRate + FixedPoint.Mul(appeal - 500, bal.PopulationAppealWeight);
                long grown = (long)d.Population * growth / MedievalConstants.Scale;
                int population = (int)FixedPoint.Clamp((long)d.Population + grown, bal.PopulationMin, bal.PopulationMax);
                int demand = FixedPoint.Clamp(
                    bal.DemandBase
                    + FixedPoint.Mul(landValue, bal.DemandLandValueWeight)
                    + FixedPoint.Mul(population, bal.DemandPopulationWeight)
                    - FixedPoint.Mul(pollution, bal.DemandPollutionWeight),
                    bal.DemandMin,
                    bal.DemandMax);

                d.Appeal = appeal;
                d.LandValue = landValue;
                d.Population = population;
                d.ConstructionDemand = demand;

                report.LandValues[i] = landValue;
                report.Populations[i] = population;
                report.Demands[i] = demand;
            }

            Construct(state, bal, turn, report);
            Convert(state, bal, turn, report);
        }

        private static void Construct(MedievalState state, MedievalBalance bal, int turn, MedievalTurnReport report)
        {
            if (bal.ConstructionPerTurn <= 0) return;
            var candidates = new List<MedievalParcel>();
            for (int i = 0; i < state.Parcels.Count; i++)
            {
                MedievalParcel p = state.Parcels[i];
                if (!string.IsNullOrEmpty(p.BuildingId)) continue;
                MedievalDistrict d = state.FindDistrict(p.DistrictId);
                if (d == null) continue;
                if (d.ConstructionDemand < bal.ConstructionDemandThreshold) continue;
                if (d.LandValue < bal.ConstructionLandValueThreshold) continue;
                candidates.Add(p);
            }
            candidates.Sort((a, b) =>
            {
                MedievalDistrict da = state.FindDistrict(a.DistrictId);
                MedievalDistrict db = state.FindDistrict(b.DistrictId);
                int c = db.LandValue.CompareTo(da.LandValue);
                if (c != 0) return c;
                c = db.ConstructionDemand.CompareTo(da.ConstructionDemand);
                if (c != 0) return c;
                c = string.CompareOrdinal(a.DistrictId, b.DistrictId);
                if (c != 0) return c;
                return string.CompareOrdinal(a.Id, b.Id);
            });

            int built = 0;
            for (int i = 0; i < candidates.Count && built < bal.ConstructionPerTurn; i++)
            {
                if (state.Buildings.Count >= MedievalConstants.MaxBuildingCount) break;
                if (state.Treasury < bal.BuildingCost) break;
                MedievalParcel parcel = candidates[i];
                if (!string.IsNullOrEmpty(parcel.BuildingId)) continue;
                MedievalDistrict district = state.FindDistrict(parcel.DistrictId);
                List<MedievalBuildingTemplate> choices = TemplateChoices(district, district.PreferredUse);
                int pick = (int)(StableHash(state.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":construct:" + turn.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + parcel.Id) % (ulong)choices.Count);
                MedievalBuildingTemplate t = choices[pick];
                string id = MedievalCityGenerator.BuildingId(district.Id, parcel.Col, parcel.Row, t.Type);
                var building = new MedievalBuilding
                {
                    Id = id,
                    DistrictId = district.Id,
                    ParcelId = parcel.Id,
                    Type = t.Type,
                    Material = t.Material,
                    Use = t.Use,
                    BuiltTurn = turn,
                    Condition = MedievalConstants.ConditionMax,
                    InspectedTurn = 0,
                    LastRepairTurn = 0,
                    RepairCount = 0,
                };
                state.Buildings.Add(building);
                parcel.BuildingId = id;
                state.Treasury -= bal.BuildingCost;
                report.ConstructedBuildingIds.Add(id);
                AddCausal(state, report, new MedievalCausalRecord
                {
                    Turn = turn,
                    Kind = "development",
                    Cause = "district=" + district.Id
                        + ";landValue=" + district.LandValue.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        + ";demand=" + district.ConstructionDemand.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Outcome = "constructed:" + id,
                    Axis = district.Axis,
                    Value = district.ConstructionDemand,
                });
                built++;
            }
            if (built > 0) state.Buildings.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        }

        private static void Convert(MedievalState state, MedievalBalance bal, int turn, MedievalTurnReport report)
        {
            if (bal.ConversionsPerTurn <= 0) return;
            var candidates = new List<MedievalBuilding>();
            for (int i = 0; i < state.Buildings.Count; i++)
            {
                MedievalBuilding b = state.Buildings[i];
                MedievalDistrict d = state.FindDistrict(b.DistrictId);
                if (d == null) continue;
                if (d.ConstructionDemand < bal.ConversionDemandThreshold) continue;
                if (d.LandValue < bal.ConversionLandValueThreshold) continue;
                if (string.Equals(b.Use, d.PreferredUse, System.StringComparison.Ordinal)) continue;
                if (PreferredTemplates(d, d.PreferredUse).Count == 0) continue;
                candidates.Add(b);
            }
            candidates.Sort((a, b) =>
            {
                MedievalDistrict da = state.FindDistrict(a.DistrictId);
                MedievalDistrict db = state.FindDistrict(b.DistrictId);
                int c = db.LandValue.CompareTo(da.LandValue);
                if (c != 0) return c;
                c = db.ConstructionDemand.CompareTo(da.ConstructionDemand);
                if (c != 0) return c;
                c = string.CompareOrdinal(a.DistrictId, b.DistrictId);
                if (c != 0) return c;
                return string.CompareOrdinal(a.Id, b.Id);
            });

            int converted = 0;
            var changed = false;
            for (int i = 0; i < candidates.Count && converted < bal.ConversionsPerTurn; i++)
            {
                MedievalBuilding b = candidates[i];
                if (state.FindBuilding(b.Id) == null) continue;
                MedievalDistrict d = state.FindDistrict(b.DistrictId);
                MedievalParcel parcel = state.FindParcel(b.ParcelId);
                if (d == null || parcel == null) continue;
                List<MedievalBuildingTemplate> choices = PreferredTemplates(d, d.PreferredUse);
                if (choices.Count == 0) continue;
                int pick = (int)(StableHash(state.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":convert:" + turn.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + b.Id) % (ulong)choices.Count);
                MedievalBuildingTemplate t = choices[pick];
                string newId = MedievalCityGenerator.BuildingId(d.Id, parcel.Col, parcel.Row, t.Type);
                if (string.Equals(newId, b.Id, System.StringComparison.Ordinal)) continue;
                string oldId = b.Id;
                b.Id = newId;
                b.Type = t.Type;
                b.Material = t.Material;
                b.Use = t.Use;
                b.BuiltTurn = turn;
                b.Condition = MedievalConstants.ConditionMax;
                b.InspectedTurn = 0;
                b.LastRepairTurn = 0;
                b.RepairCount = 0;
                parcel.BuildingId = newId;
                report.ConvertedBuildingIds.Add(newId);
                AddCausal(state, report, new MedievalCausalRecord
                {
                    Turn = turn,
                    Kind = "development",
                    Cause = "district=" + d.Id
                        + ";old=" + oldId
                        + ";landValue=" + d.LandValue.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        + ";demand=" + d.ConstructionDemand.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Outcome = "converted:" + newId,
                    Axis = d.Axis,
                    Value = d.ConstructionDemand,
                });
                converted++;
                changed = true;
            }
            if (changed) state.Buildings.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        }

        private static List<MedievalBuildingTemplate> TemplateChoices(MedievalDistrict d, string preferredUse)
        {
            var matches = PreferredTemplates(d, preferredUse);
            if (matches.Count > 0) return matches;
            var all = new List<MedievalBuildingTemplate>();
            for (int i = 0; i < d.BuildingTemplates.Count; i++)
            {
                if (d.BuildingTemplates[i] != null) all.Add(d.BuildingTemplates[i]);
            }
            return all;
        }

        private static List<MedievalBuildingTemplate> PreferredTemplates(MedievalDistrict d, string preferredUse)
        {
            var matches = new List<MedievalBuildingTemplate>();
            for (int i = 0; i < d.BuildingTemplates.Count; i++)
            {
                MedievalBuildingTemplate t = d.BuildingTemplates[i];
                if (t == null) continue;
                if (string.Equals(t.Use, preferredUse, System.StringComparison.Ordinal)) matches.Add(t);
            }
            return matches;
        }

        private static bool UseMatches(MedievalDistrict d, string use)
        {
            if (string.Equals(use, d.PreferredUse, System.StringComparison.Ordinal)) return true;
            bool anyPreferredTemplate = false;
            for (int i = 0; i < d.BuildingTemplates.Count; i++)
            {
                if (string.Equals(d.BuildingTemplates[i].Use, d.PreferredUse, System.StringComparison.Ordinal))
                {
                    anyPreferredTemplate = true;
                    break;
                }
            }
            if (anyPreferredTemplate) return false;
            for (int i = 0; i < d.BuildingTemplates.Count; i++)
            {
                if (string.Equals(d.BuildingTemplates[i].Use, use, System.StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static int ComputeUseScore(MedievalState state, MedievalDistrict d)
        {
            int total = 0;
            int match = 0;
            for (int i = 0; i < state.Buildings.Count; i++)
            {
                MedievalBuilding b = state.Buildings[i];
                if (!string.Equals(b.DistrictId, d.Id, System.StringComparison.Ordinal)) continue;
                total++;
                if (UseMatches(d, b.Use)) match++;
            }
            if (total == 0) return 500;
            return (int)FixedPoint.Clamp((long)match * 1000 / total, 0, 1000);
        }

        private static int ComputeAccessScore(MedievalDistrictNetworkState net, MedievalBalance bal)
        {
            if (net == null || !net.RoadConnected) return 0;
            int adjusted = net.RoadCapacity - FixedPoint.Mul(net.RoadDistance, bal.RoadDistancePenalty);
            return FixedPoint.Clamp(adjusted, 0, 1000);
        }

        private static int ComputeWaterScore(MedievalDistrictNetworkState net)
        {
            if (net == null) return 0;
            int coverage;
            if (net.WaterDemand <= 0)
            {
                coverage = 1000;
            }
            else
            {
                long raw = (long)net.WaterSupply * 1000 / net.WaterDemand;
                coverage = (int)FixedPoint.Clamp(raw, 0, 1000);
            }
            int quality = FixedPoint.Clamp(net.WaterQuality, 0, 1000);
            return FixedPoint.Mul(coverage, quality);
        }

        private static int ComputePollution(MedievalDistrictNetworkState net, MedievalDistrict d)
        {
            int pollution = d.PollutionBias;
            if (net != null) pollution += net.WaterPollution;
            return FixedPoint.Clamp(pollution, 0, 1000);
        }

        private static int ComputeAppeal(MedievalDistrict d, int waterScore, int pollution, int useScore, MedievalBalance bal)
        {
            return FixedPoint.Clamp(
                bal.AppealBase
                + FixedPoint.Mul(waterScore, bal.AppealWaterWeight)
                + FixedPoint.Mul(useScore, bal.AppealLandValueWeight)
                - FixedPoint.Mul(pollution, bal.AppealPollutionWeight)
                + d.GrowthBias,
                0,
                1000);
        }

        private static int CountBuildings(MedievalState state, string districtId)
        {
            int count = 0;
            for (int i = 0; i < state.Buildings.Count; i++)
            {
                if (string.Equals(state.Buildings[i].DistrictId, districtId, System.StringComparison.Ordinal)) count++;
            }
            return count;
        }

        internal static void AddCausal(MedievalState state, MedievalTurnReport report, MedievalCausalRecord record)
        {
            if (state == null || record == null) return;
            state.Causality.Add(record);
            if (report != null) report.Causes.Add(record.Clone());
        }

        /// <summary>Stable FNV-1a hash of a string, independent of runtime hash codes.</summary>
        internal static ulong StableHash(string text)
        {
            ulong h = 14695981039346656037UL;
            if (text != null)
            {
                for (int i = 0; i < text.Length; i++)
                {
                    h ^= (byte)(text[i] & 0xFF);
                    h *= 1099511628211UL;
                    h ^= (byte)((text[i] >> 8) & 0xFF);
                    h *= 1099511628211UL;
                }
            }
            return h;
        }
    }
}
