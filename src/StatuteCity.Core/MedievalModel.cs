using System.Collections.Generic;

namespace StatuteCity.Core
{
    public sealed class MedievalBuildingTemplate
    {
        public string Type;
        public string Material;
        public string Use;

        public MedievalBuildingTemplate Clone()
        {
            return new MedievalBuildingTemplate { Type = Type, Material = Material, Use = Use };
        }
    }

    /// <summary>Production building catalog entry. Optional in A-only fixtures; required by C1 production data.</summary>
    public sealed class MedievalBuildingSpec
    {
        public string Type;
        public string Material;
        public string Use;
        public int Cost;
        public int Upkeep;
        public int InitialAge;
        public string[] Conditions = new string[0];
    }

    public sealed class MedievalDistrict
    {
        public string Id;
        public string Name;
        public string InitialRole;
        public string Role;
        public int Axis;
        public int ParcelCount;
        public int BasePopulation;
        public int Population;
        public int BaseLandValue;
        public int LandValue;
        public int BaseTax;
        public int TaxRate;
        public int TaxRevenue;
        public int BaseUpkeep;
        public int UpkeepCost;
        public int GrowthBias;
        public int RoadWeight;
        public int WaterWeight;
        public int PollutionBias;
        public int Appeal;
        public int ConstructionDemand;
        public bool InspectionRequired;
        public string PreferredUse;
        public List<MedievalBuildingTemplate> BuildingTemplates = new List<MedievalBuildingTemplate>();

        public MedievalDistrict Clone()
        {
            var c = new MedievalDistrict
            {
                Id = Id,
                Name = Name,
                InitialRole = InitialRole,
                Role = Role,
                Axis = Axis,
                ParcelCount = ParcelCount,
                BasePopulation = BasePopulation,
                Population = Population,
                BaseLandValue = BaseLandValue,
                LandValue = LandValue,
                BaseTax = BaseTax,
                TaxRate = TaxRate,
                TaxRevenue = TaxRevenue,
                BaseUpkeep = BaseUpkeep,
                UpkeepCost = UpkeepCost,
                GrowthBias = GrowthBias,
                RoadWeight = RoadWeight,
                WaterWeight = WaterWeight,
                PollutionBias = PollutionBias,
                Appeal = Appeal,
                ConstructionDemand = ConstructionDemand,
                InspectionRequired = InspectionRequired,
                PreferredUse = PreferredUse,
                BuildingTemplates = new List<MedievalBuildingTemplate>(BuildingTemplates.Count),
            };
            for (int i = 0; i < BuildingTemplates.Count; i++) c.BuildingTemplates.Add(BuildingTemplates[i].Clone());
            return c;
        }
    }

    public sealed class MedievalParcel
    {
        public string Id;
        public string DistrictId;
        public int Col;
        public int Row;
        public string BuildingId;

        public MedievalParcel Clone()
        {
            return new MedievalParcel { Id = Id, DistrictId = DistrictId, Col = Col, Row = Row, BuildingId = BuildingId };
        }
    }

    public sealed class MedievalBuilding
    {
        public string Id;
        public string DistrictId;
        public string ParcelId;
        public string Type;
        public string Material;
        public string Use;
        public int BuiltTurn;
        public int Condition;
        public int InspectedTurn;
        public int LastRepairTurn;
        public int RepairCount;

        public MedievalBuilding Clone()
        {
            return new MedievalBuilding
            {
                Id = Id,
                DistrictId = DistrictId,
                ParcelId = ParcelId,
                Type = Type,
                Material = Material,
                Use = Use,
                BuiltTurn = BuiltTurn,
                Condition = Condition,
                InspectedTurn = InspectedTurn,
                LastRepairTurn = LastRepairTurn,
                RepairCount = RepairCount,
            };
        }
    }

    public sealed class MedievalRoadEdge
    {
        public string Id;
        public string From;
        public string To;
        public int Distance;
        public int Capacity;
        public int Toll;
        public bool IsBridge;
        public bool BridgeIntact = true;
        public bool Blocked;

        public MedievalRoadEdge Clone()
        {
            return new MedievalRoadEdge
            {
                Id = Id,
                From = From,
                To = To,
                Distance = Distance,
                Capacity = Capacity,
                Toll = Toll,
                IsBridge = IsBridge,
                BridgeIntact = BridgeIntact,
                Blocked = Blocked,
            };
        }
    }

    public sealed class MedievalWaterNode
    {
        public string Id;
        public string DistrictId;
        public string Kind;   // "well" or "channel"
        public int Supply;
        public int WaterAmount;
        public int PollutionSource;
        public int Pollution;
        public int Quality;
        public int Drainage;
        public List<string> Upstream = new List<string>();

        public MedievalWaterNode Clone()
        {
            return new MedievalWaterNode
            {
                Id = Id,
                DistrictId = DistrictId,
                Kind = Kind,
                Supply = Supply,
                WaterAmount = WaterAmount,
                PollutionSource = PollutionSource,
                Pollution = Pollution,
                Quality = Quality,
                Drainage = Drainage,
                Upstream = new List<string>(Upstream),
            };
        }
    }

    public sealed class MedievalDistrictNetworkState
    {
        public string DistrictId;
        public bool RoadConnected;
        public int RoadDistance;
        public int RoadCapacity;
        public int WaterSupply;
        public int WaterDemand;
        public int WaterShortage;
        public int WaterPollution;
        public int WaterQuality;

        public MedievalDistrictNetworkState Clone()
        {
            return new MedievalDistrictNetworkState
            {
                DistrictId = DistrictId,
                RoadConnected = RoadConnected,
                RoadDistance = RoadDistance,
                RoadCapacity = RoadCapacity,
                WaterSupply = WaterSupply,
                WaterDemand = WaterDemand,
                WaterShortage = WaterShortage,
                WaterPollution = WaterPollution,
                WaterQuality = WaterQuality,
            };
        }
    }

    public sealed class MedievalNetworkState
    {
        public List<MedievalDistrictNetworkState> Districts = new List<MedievalDistrictNetworkState>();
        public int TotalRoadCapacity;
        public int TotalWaterSupply;
        public int TotalWaterPollution;

        public MedievalDistrictNetworkState Find(string districtId)
        {
            for (int i = 0; i < Districts.Count; i++)
            {
                if (string.Equals(Districts[i].DistrictId, districtId, System.StringComparison.Ordinal)) return Districts[i];
            }
            return null;
        }

        public MedievalNetworkState Clone()
        {
            var c = new MedievalNetworkState
            {
                Districts = new List<MedievalDistrictNetworkState>(Districts.Count),
                TotalRoadCapacity = TotalRoadCapacity,
                TotalWaterSupply = TotalWaterSupply,
                TotalWaterPollution = TotalWaterPollution,
            };
            for (int i = 0; i < Districts.Count; i++) c.Districts.Add(Districts[i].Clone());
            return c;
        }
    }

    public sealed class MedievalDisasterRecord
    {
        public int Turn;
        public string Kind;      // "fire" or "flood"
        public string DistrictId;
        public string ParcelId;
        public string BuildingId;
        public int Risk;
        public int Roll;
        public int Damage;
        public bool Destroyed;

        public MedievalDisasterRecord Clone()
        {
            return new MedievalDisasterRecord
            {
                Turn = Turn,
                Kind = Kind,
                DistrictId = DistrictId,
                ParcelId = ParcelId,
                BuildingId = BuildingId,
                Risk = Risk,
                Roll = Roll,
                Damage = Damage,
                Destroyed = Destroyed,
            };
        }
    }

    public sealed class MedievalRepairRecord
    {
        public int Turn;
        public string BuildingId;
        public string DistrictId;
        public int Cost;
        public int RestoredTo;

        public MedievalRepairRecord Clone()
        {
            return new MedievalRepairRecord
            {
                Turn = Turn,
                BuildingId = BuildingId,
                DistrictId = DistrictId,
                Cost = Cost,
                RestoredTo = RestoredTo,
            };
        }
    }

    public sealed class MedievalCausalRecord
    {
        public int Turn;
        public string Kind;      // network, development, disaster, loophole, ending
        public string Cause;
        public string Outcome;
        public int Axis = MedievalConstants.NoAxis;
        public int Value;

        public MedievalCausalRecord Clone()
        {
            return new MedievalCausalRecord
            {
                Turn = Turn,
                Kind = Kind,
                Cause = Cause,
                Outcome = Outcome,
                Axis = Axis,
                Value = Value,
            };
        }
    }

    public sealed class MedievalLoopholeEvent
    {
        public int Ordinal;
        public int ValidCount;
        public int Excess;
        public int RepresentativeAxis;
        public int PenaltyRate;

        public MedievalLoopholeEvent Clone()
        {
            return new MedievalLoopholeEvent
            {
                Ordinal = Ordinal,
                ValidCount = ValidCount,
                Excess = Excess,
                RepresentativeAxis = RepresentativeAxis,
                PenaltyRate = PenaltyRate,
            };
        }
    }

    public sealed class MedievalTurnReport
    {
        public int Turn;
        public List<Rule> Rules = new List<Rule>();
        public int[] DeltaAxis = new int[MedievalConstants.AxisCount];
        public int[] TaxRates = new int[0];
        public int[] TaxRevenues = new int[0];
        public int[] UpkeepCosts = new int[0];
        public bool[] InspectionRequired = new bool[0];
        public int[] LandValues = new int[0];
        public int[] Populations = new int[0];
        public int[] Demands = new int[0];
        public List<string> ConstructedBuildingIds = new List<string>();
        public List<string> ConvertedBuildingIds = new List<string>();
        public List<MedievalDisasterRecord> Disasters = new List<MedievalDisasterRecord>();
        public List<MedievalRepairRecord> Repairs = new List<MedievalRepairRecord>();
        public List<MedievalLoopholeEvent> Loopholes = new List<MedievalLoopholeEvent>();
        public List<MedievalCausalRecord> Causes = new List<MedievalCausalRecord>();
        public bool RunEnded;
        public int? EndingId;
    }

    public sealed class MedievalState
    {
        public string RulesetId = MedievalConstants.RulesetId;
        public int StateVersion = MedievalConstants.StateVersion;
        public int Seed;
        public int Turn = MedievalConstants.FirstTurn;
        public int[] W = new int[MedievalConstants.AxisCount];
        public List<Statute> Statutes = new List<Statute>();
        public List<MedievalDistrict> Districts = new List<MedievalDistrict>();
        public List<MedievalParcel> Parcels = new List<MedievalParcel>();
        public List<MedievalBuilding> Buildings = new List<MedievalBuilding>();
        public List<MedievalRoadEdge> Roads = new List<MedievalRoadEdge>();
        public List<MedievalWaterNode> WaterNodes = new List<MedievalWaterNode>();
        public MedievalNetworkState Network = new MedievalNetworkState();
        public List<MedievalDisasterRecord> Disasters = new List<MedievalDisasterRecord>();
        public List<MedievalRepairRecord> Repairs = new List<MedievalRepairRecord>();
        public List<MedievalCausalRecord> Causality = new List<MedievalCausalRecord>();
        public bool RunEnded;
        public int? EndingId;
        public int LoopholeCount;
        public long Treasury;

        public int ValidStatuteCount()
        {
            int n = 0;
            for (int i = 0; i < Statutes.Count; i++)
            {
                if (Statutes[i].IsValid) n++;
            }
            return n;
        }

        public MedievalDistrict FindDistrict(string id)
        {
            for (int i = 0; i < Districts.Count; i++)
            {
                if (string.Equals(Districts[i].Id, id, System.StringComparison.Ordinal)) return Districts[i];
            }
            return null;
        }

        public MedievalParcel FindParcel(string id)
        {
            for (int i = 0; i < Parcels.Count; i++)
            {
                if (string.Equals(Parcels[i].Id, id, System.StringComparison.Ordinal)) return Parcels[i];
            }
            return null;
        }

        public MedievalBuilding FindBuilding(string id)
        {
            for (int i = 0; i < Buildings.Count; i++)
            {
                if (string.Equals(Buildings[i].Id, id, System.StringComparison.Ordinal)) return Buildings[i];
            }
            return null;
        }

        public MedievalWaterNode FindWaterNode(string id)
        {
            for (int i = 0; i < WaterNodes.Count; i++)
            {
                if (string.Equals(WaterNodes[i].Id, id, System.StringComparison.Ordinal)) return WaterNodes[i];
            }
            return null;
        }

        public MedievalState Clone()
        {
            var c = new MedievalState
            {
                RulesetId = RulesetId,
                StateVersion = StateVersion,
                Seed = Seed,
                Turn = Turn,
                W = new int[W.Length],
                Statutes = new List<Statute>(Statutes.Count),
                Districts = new List<MedievalDistrict>(Districts.Count),
                Parcels = new List<MedievalParcel>(Parcels.Count),
                Buildings = new List<MedievalBuilding>(Buildings.Count),
                Roads = new List<MedievalRoadEdge>(Roads.Count),
                WaterNodes = new List<MedievalWaterNode>(WaterNodes.Count),
                Network = Network.Clone(),
                Disasters = new List<MedievalDisasterRecord>(Disasters.Count),
                Repairs = new List<MedievalRepairRecord>(Repairs.Count),
                Causality = new List<MedievalCausalRecord>(Causality.Count),
                RunEnded = RunEnded,
                EndingId = EndingId,
                LoopholeCount = LoopholeCount,
                Treasury = Treasury,
            };
            for (int i = 0; i < W.Length; i++) c.W[i] = W[i];
            for (int i = 0; i < Statutes.Count; i++) c.Statutes.Add(Statutes[i].Clone());
            for (int i = 0; i < Districts.Count; i++) c.Districts.Add(Districts[i].Clone());
            for (int i = 0; i < Parcels.Count; i++) c.Parcels.Add(Parcels[i].Clone());
            for (int i = 0; i < Buildings.Count; i++) c.Buildings.Add(Buildings[i].Clone());
            for (int i = 0; i < Roads.Count; i++) c.Roads.Add(Roads[i].Clone());
            for (int i = 0; i < WaterNodes.Count; i++) c.WaterNodes.Add(WaterNodes[i].Clone());
            for (int i = 0; i < Disasters.Count; i++) c.Disasters.Add(Disasters[i].Clone());
            for (int i = 0; i < Repairs.Count; i++) c.Repairs.Add(Repairs[i].Clone());
            for (int i = 0; i < Causality.Count; i++) c.Causality.Add(Causality[i].Clone());
            return c;
        }
    }
}
