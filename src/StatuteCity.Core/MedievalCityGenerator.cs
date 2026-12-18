using System.Collections.Generic;
using System.Globalization;

namespace StatuteCity.Core
{
    /// <summary>
    /// Deterministic initial city generation from the district templates and the seed (plan A, task A3).
    /// No floating point; all ordering is fixed and independent of the input district order.
    /// </summary>
    public static class MedievalCityGenerator
    {
        public static string LocalParcelId(int col, int row)
        {
            return "p" + col.ToString("00", CultureInfo.InvariantCulture) + "-" + row.ToString("00", CultureInfo.InvariantCulture);
        }

        public static string ParcelId(string districtId, int col, int row)
        {
            return districtId + "/" + LocalParcelId(col, row);
        }

        public static string BuildingId(string districtId, int col, int row, string type)
        {
            return districtId + "/" + LocalParcelId(col, row) + "/" + type;
        }

        public static Result<MedievalState> Generate(MedievalCoreData data, int seed)
        {
            if (data == null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "core data is null");
            if (data.Balance == null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "core data has no balance");
            if (data.DistrictConfigs == null || data.DistrictConfigs.Length != MedievalConstants.DistrictCount)
            {
                return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "core data must have " + MedievalConstants.DistrictCount + " districts");
            }

            var state = new MedievalState
            {
                RulesetId = MedievalConstants.RulesetId,
                StateVersion = MedievalConstants.StateVersion,
                Seed = seed,
                Turn = MedievalConstants.FirstTurn,
                W = new int[MedievalConstants.AxisCount],
                Treasury = data.Balance.InitialTreasury,
            };

            var configs = new List<MedievalDistrictConfig>(data.DistrictConfigs);
            configs.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            for (int c = 0; c < configs.Count; c++)
            {
                MedievalDistrictConfig cfg = configs[c];
                if (cfg == null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "null district config");
                state.Districts.Add(ToDistrict(cfg, data.Balance));
                GenerateDistrictContents(state, cfg, data.Balance, seed);
            }

            RouteRoads(state, data.Balance, seed);
            GenerateWaterNetwork(state, configs, data.Balance);

            state.Districts.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            state.Parcels.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            state.Buildings.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            state.Roads.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            state.WaterNodes.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            for (int i = 0; i < state.Districts.Count; i++)
            {
                state.Network.Districts.Add(new MedievalDistrictNetworkState { DistrictId = state.Districts[i].Id });
            }
            return Result<MedievalState>.Ok(state);
        }

        private static MedievalDistrict ToDistrict(MedievalDistrictConfig cfg, MedievalBalance bal)
        {
            var d = new MedievalDistrict
            {
                Id = cfg.Id,
                Name = cfg.Name,
                InitialRole = cfg.InitialRole,
                Role = cfg.InitialRole,
                Axis = cfg.Axis,
                ParcelCount = cfg.ParcelCount,
                BasePopulation = cfg.BasePopulation,
                Population = cfg.BasePopulation,
                BaseLandValue = cfg.BaseLandValue,
                LandValue = cfg.BaseLandValue,
                BaseTax = cfg.BaseTax,
                TaxRate = cfg.BaseTax,
                TaxRevenue = 0,
                BaseUpkeep = cfg.BaseUpkeep,
                UpkeepCost = cfg.BaseUpkeep,
                GrowthBias = cfg.GrowthBias,
                RoadWeight = cfg.RoadWeight,
                WaterWeight = cfg.WaterWeight,
                PollutionBias = cfg.PollutionBias,
                Appeal = bal.AppealBase,
                ConstructionDemand = 0,
                InspectionRequired = false,
                PreferredUse = cfg.PreferredUse,
            };
            for (int i = 0; i < cfg.BuildingTemplates.Count; i++) d.BuildingTemplates.Add(cfg.BuildingTemplates[i].Clone());
            return d;
        }

        private static void GenerateDistrictContents(MedievalState state, MedievalDistrictConfig cfg, MedievalBalance bal, int seed)
        {
            const int total = MedievalConstants.ParcelsPerDistrict;
            const int occupiedCount = MedievalConstants.InitialBuildingCount / MedievalConstants.DistrictCount;   // 30
            var order = new int[total - 1];
            for (int i = 0; i < order.Length; i++) order[i] = i + 1;
            SplitMix64 rng = RngFor(seed, "district-layout:" + cfg.Id);
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = (int)rng.NextBelow(i + 1);
                int tmp = order[i];
                order[i] = order[j];
                order[j] = tmp;
            }
            var occupied = new bool[total];
            occupied[0] = true;   // the fixed p00-00 parcel carries the district landmark
            for (int i = 0; i < occupiedCount - 1; i++) occupied[order[i]] = true;
            int landmarkIndex = 0;

            for (int idx = 0; idx < total; idx++)
            {
                int col = idx % MedievalConstants.ParcelCols;
                int row = idx / MedievalConstants.ParcelCols;
                var parcel = new MedievalParcel
                {
                    Id = ParcelId(cfg.Id, col, row),
                    DistrictId = cfg.Id,
                    Col = col,
                    Row = row,
                };
                if (occupied[idx])
                {
                    int templateIndex;
                    if (idx == landmarkIndex)
                    {
                        templateIndex = 0;
                    }
                    else
                    {
                        uint h = Fnv("building-type:" + seed.ToString(CultureInfo.InvariantCulture) + ":" + cfg.Id + ":" + parcel.Id);
                        templateIndex = (int)(h % (uint)cfg.BuildingTemplates.Count);
                    }
                    MedievalBuildingTemplate tpl = cfg.BuildingTemplates[templateIndex];
                    var b = new MedievalBuilding
                    {
                        Id = BuildingId(cfg.Id, col, row, tpl.Type),
                        DistrictId = cfg.Id,
                        ParcelId = parcel.Id,
                        Type = tpl.Type,
                        Material = tpl.Material,
                        Use = tpl.Use,
                        BuiltTurn = MedievalConstants.FirstTurn,
                        Condition = MedievalConstants.ConditionMax,
                        InspectedTurn = 0,
                        LastRepairTurn = 0,
                        RepairCount = 0,
                    };
                    parcel.BuildingId = b.Id;
                    state.Buildings.Add(b);
                }
                state.Parcels.Add(parcel);
            }
        }

        private static void RouteRoads(MedievalState state, MedievalBalance bal, int seed)
        {
            var edges = new List<MedievalRoadEdge>();
            for (int row = 0; row < MedievalConstants.DistrictRows; row++)
            {
                for (int col = 0; col < MedievalConstants.DistrictCols; col++)
                {
                    string here = ApprovedAt(col, row);
                    if (col + 1 < MedievalConstants.DistrictCols) edges.Add(NewEdge(here, ApprovedAt(col + 1, row)));
                    if (row + 1 < MedievalConstants.DistrictRows) edges.Add(NewEdge(here, ApprovedAt(col, row + 1)));
                }
            }
            // Deterministic diagonal shortcuts (existing districts, additional cycle).
            edges.Add(NewEdge("castle", "temple"));
            edges.Add(NewEdge("artisan", "outer"));
            edges.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            SplitMix64 rng = RngFor(seed, "road-layout");
            for (int i = 0; i < edges.Count; i++)
            {
                MedievalRoadEdge e = edges[i];
                e.Distance = 100 + (int)rng.NextBelow(40);
                e.Capacity = bal.RoadCapacityBase + (int)rng.NextBelow(20);
                e.Toll = bal.RoadTollBase;
                bool touchesRiverside = string.Equals(e.From, "riverside", System.StringComparison.Ordinal)
                    || string.Equals(e.To, "riverside", System.StringComparison.Ordinal);
                e.IsBridge = touchesRiverside;
                e.BridgeIntact = true;
                e.Blocked = false;
                state.Roads.Add(e);
            }
        }

        private static MedievalRoadEdge NewEdge(string a, string b)
        {
            string first = a, second = b;
            if (string.CompareOrdinal(first, second) > 0)
            {
                first = b;
                second = a;
            }
            return new MedievalRoadEdge
            {
                Id = "road/" + first + "/" + second,
                From = first,
                To = second,
            };
        }

        private static void GenerateWaterNetwork(MedievalState state, List<MedievalDistrictConfig> configs, MedievalBalance bal)
        {
            var channelIds = new List<string>();
            for (int c = 0; c < configs.Count; c++)
            {
                MedievalDistrictConfig cfg = configs[c];
                for (int w = 0; w < cfg.WellCount; w++)
                {
                    string id = "water/" + cfg.Id + "/well-" + w.ToString(CultureInfo.InvariantCulture);
                    state.WaterNodes.Add(new MedievalWaterNode
                    {
                        Id = id,
                        DistrictId = cfg.Id,
                        Kind = "well",
                        Supply = cfg.WellSupply,
                        WaterAmount = cfg.WellSupply,
                        PollutionSource = 0,
                        Pollution = 0,
                        Quality = bal.WaterQualityMax,
                        Drainage = 0,
                    });
                }
            }
            for (int c = 0; c < configs.Count; c++)
            {
                MedievalDistrictConfig cfg = configs[c];
                string id = "water/" + cfg.Id + "/channel";
                var node = new MedievalWaterNode
                {
                    Id = id,
                    DistrictId = cfg.Id,
                    Kind = "channel",
                    Supply = cfg.ChannelSupply,
                    WaterAmount = cfg.ChannelSupply,
                    PollutionSource = 0,
                    Pollution = 0,
                    Quality = bal.WaterQualityMax,
                    Drainage = cfg.WaterWeight,
                };
                if (channelIds.Count > 0) node.Upstream.Add(channelIds[channelIds.Count - 1]);
                channelIds.Add(id);
                state.WaterNodes.Add(node);
            }
        }

        private static string ApprovedAt(int col, int row)
        {
            return MedievalCoreData.ApprovedIds[row * MedievalConstants.DistrictCols + col];
        }

        private static uint Fnv(string text)
        {
            uint hash = 0x811c9dc5u;
            for (int i = 0; i < text.Length; i++)
            {
                hash ^= text[i];
                hash = unchecked(hash * 0x01000193u);
            }
            return hash;
        }

        private static SplitMix64 RngFor(int seed, string salt)
        {
            uint h = Fnv(salt);
            ulong mixed = unchecked(((ulong)(uint)seed << 32) ^ (ulong)h * 0x9E3779B97F4A7C15UL);
            return new SplitMix64(mixed);
        }
    }
}
