using System;
using System.Collections.Generic;

namespace StatuteCity.Core
{
    /// <summary>
    /// Canonical JSON, SHA-256 state hash, save and restore for the medieval-city state (plan A, task A4).
    /// The canonical writer sorts object keys by ordinal; every collection is written in its fixed state order.
    /// Ruleset and stateVersion mismatches are rejected explicitly and never converted.
    /// </summary>
    public static class MedievalStateSerializer
    {
        public static JsonValue ToJsonValue(MedievalState s)
        {
            var w = new List<JsonValue>(s.W.Length);
            for (int i = 0; i < s.W.Length; i++) w.Add(JsonValue.Int(s.W[i]));

            var statutes = new List<JsonValue>(s.Statutes.Count);
            for (int i = 0; i < s.Statutes.Count; i++)
            {
                Statute t = s.Statutes[i];
                statutes.Add(new JsonObjectBuilder()
                    .Add("id", t.Id)
                    .Add("rawText", t.RawText)
                    .AddNullable("sunsetTurns", t.SunsetTurns)
                    .Add("hierarchy", t.Hierarchy)
                    .Add("ambiguity", t.Ambiguity)
                    .Add("nudge", t.Nudge)
                    .Add("isValid", t.IsValid)
                    .Add("createdTurn", t.CreatedTurn)
                    .Add("expiresTurn", t.ExpiresTurn)
                    .Add("axis", t.Axis)
                    .Add("delta", t.Delta)
                    .Add("keyword", t.Keyword)
                    .Add("invalidReason", t.InvalidReason)
                    .Add("invalidatedTurn", t.InvalidatedTurn)
                    .Build());
            }

            var districts = new List<JsonValue>(s.Districts.Count);
            for (int i = 0; i < s.Districts.Count; i++)
            {
                MedievalDistrict d = s.Districts[i];
                var templates = new List<JsonValue>(d.BuildingTemplates.Count);
                for (int t = 0; t < d.BuildingTemplates.Count; t++)
                {
                    MedievalBuildingTemplate b = d.BuildingTemplates[t];
                    templates.Add(new JsonObjectBuilder()
                        .Add("type", b.Type)
                        .Add("material", b.Material)
                        .Add("use", b.Use)
                        .Build());
                }
                districts.Add(new JsonObjectBuilder()
                    .Add("id", d.Id)
                    .Add("name", d.Name)
                    .Add("initialRole", d.InitialRole)
                    .Add("role", d.Role)
                    .Add("axis", d.Axis)
                    .Add("parcelCount", d.ParcelCount)
                    .Add("basePopulation", d.BasePopulation)
                    .Add("population", d.Population)
                    .Add("baseLandValue", d.BaseLandValue)
                    .Add("landValue", d.LandValue)
                    .Add("baseTax", d.BaseTax)
                    .Add("taxRate", d.TaxRate)
                    .Add("taxRevenue", d.TaxRevenue)
                    .Add("baseUpkeep", d.BaseUpkeep)
                    .Add("upkeepCost", d.UpkeepCost)
                    .Add("growthBias", d.GrowthBias)
                    .Add("roadWeight", d.RoadWeight)
                    .Add("waterWeight", d.WaterWeight)
                    .Add("pollutionBias", d.PollutionBias)
                    .Add("appeal", d.Appeal)
                    .Add("constructionDemand", d.ConstructionDemand)
                    .Add("inspectionRequired", d.InspectionRequired)
                    .Add("preferredUse", d.PreferredUse)
                    .Add("buildingTemplates", JsonValue.Arr(templates))
                    .Build());
            }

            var parcels = new List<JsonValue>(s.Parcels.Count);
            for (int i = 0; i < s.Parcels.Count; i++)
            {
                MedievalParcel p = s.Parcels[i];
                parcels.Add(new JsonObjectBuilder()
                    .Add("id", p.Id)
                    .Add("districtId", p.DistrictId)
                    .Add("col", p.Col)
                    .Add("row", p.Row)
                    .Add("buildingId", p.BuildingId)
                    .Build());
            }

            var buildings = new List<JsonValue>(s.Buildings.Count);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                MedievalBuilding b = s.Buildings[i];
                buildings.Add(new JsonObjectBuilder()
                    .Add("id", b.Id)
                    .Add("districtId", b.DistrictId)
                    .Add("parcelId", b.ParcelId)
                    .Add("type", b.Type)
                    .Add("material", b.Material)
                    .Add("use", b.Use)
                    .Add("builtTurn", b.BuiltTurn)
                    .Add("condition", b.Condition)
                    .Add("inspectedTurn", b.InspectedTurn)
                    .Add("lastRepairTurn", b.LastRepairTurn)
                    .Add("repairCount", b.RepairCount)
                    .Build());
            }

            var roads = new List<JsonValue>(s.Roads.Count);
            for (int i = 0; i < s.Roads.Count; i++)
            {
                MedievalRoadEdge e = s.Roads[i];
                roads.Add(new JsonObjectBuilder()
                    .Add("id", e.Id)
                    .Add("from", e.From)
                    .Add("to", e.To)
                    .Add("distance", e.Distance)
                    .Add("capacity", e.Capacity)
                    .Add("toll", e.Toll)
                    .Add("isBridge", e.IsBridge)
                    .Add("bridgeIntact", e.BridgeIntact)
                    .Add("blocked", e.Blocked)
                    .Build());
            }

            var waterNodes = new List<JsonValue>(s.WaterNodes.Count);
            for (int i = 0; i < s.WaterNodes.Count; i++)
            {
                MedievalWaterNode n = s.WaterNodes[i];
                var upstream = new List<JsonValue>(n.Upstream.Count);
                for (int u = 0; u < n.Upstream.Count; u++) upstream.Add(JsonValue.Str(n.Upstream[u]));
                waterNodes.Add(new JsonObjectBuilder()
                    .Add("id", n.Id)
                    .Add("districtId", n.DistrictId)
                    .Add("kind", n.Kind)
                    .Add("supply", n.Supply)
                    .Add("waterAmount", n.WaterAmount)
                    .Add("pollutionSource", n.PollutionSource)
                    .Add("pollution", n.Pollution)
                    .Add("quality", n.Quality)
                    .Add("drainage", n.Drainage)
                    .Add("upstream", JsonValue.Arr(upstream))
                    .Build());
            }

            var networkDistricts = new List<JsonValue>(s.Network.Districts.Count);
            for (int i = 0; i < s.Network.Districts.Count; i++)
            {
                MedievalDistrictNetworkState d = s.Network.Districts[i];
                networkDistricts.Add(new JsonObjectBuilder()
                    .Add("districtId", d.DistrictId)
                    .Add("roadConnected", d.RoadConnected)
                    .Add("roadDistance", d.RoadDistance)
                    .Add("roadCapacity", d.RoadCapacity)
                    .Add("waterSupply", d.WaterSupply)
                    .Add("waterDemand", d.WaterDemand)
                    .Add("waterShortage", d.WaterShortage)
                    .Add("waterPollution", d.WaterPollution)
                    .Add("waterQuality", d.WaterQuality)
                    .Build());
            }

            var disasters = new List<JsonValue>(s.Disasters.Count);
            for (int i = 0; i < s.Disasters.Count; i++)
            {
                MedievalDisasterRecord d = s.Disasters[i];
                disasters.Add(new JsonObjectBuilder()
                    .Add("turn", d.Turn)
                    .Add("kind", d.Kind)
                    .Add("districtId", d.DistrictId)
                    .Add("parcelId", d.ParcelId)
                    .Add("buildingId", d.BuildingId)
                    .Add("risk", d.Risk)
                    .Add("roll", d.Roll)
                    .Add("damage", d.Damage)
                    .Add("destroyed", d.Destroyed)
                    .Build());
            }

            var repairs = new List<JsonValue>(s.Repairs.Count);
            for (int i = 0; i < s.Repairs.Count; i++)
            {
                MedievalRepairRecord r = s.Repairs[i];
                repairs.Add(new JsonObjectBuilder()
                    .Add("turn", r.Turn)
                    .Add("buildingId", r.BuildingId)
                    .Add("districtId", r.DistrictId)
                    .Add("cost", r.Cost)
                    .Add("restoredTo", r.RestoredTo)
                    .Build());
            }

            var causality = new List<JsonValue>(s.Causality.Count);
            for (int i = 0; i < s.Causality.Count; i++)
            {
                MedievalCausalRecord c = s.Causality[i];
                causality.Add(new JsonObjectBuilder()
                    .Add("turn", c.Turn)
                    .Add("kind", c.Kind)
                    .Add("cause", c.Cause)
                    .Add("outcome", c.Outcome)
                    .Add("axis", c.Axis)
                    .Add("value", c.Value)
                    .Build());
            }

            return new JsonObjectBuilder()
                .Add("rulesetId", s.RulesetId)
                .Add("stateVersion", s.StateVersion)
                .Add("seed", s.Seed)
                .Add("turn", s.Turn)
                .Add("w", JsonValue.Arr(w))
                .Add("statutes", JsonValue.Arr(statutes))
                .Add("districts", JsonValue.Arr(districts))
                .Add("parcels", JsonValue.Arr(parcels))
                .Add("buildings", JsonValue.Arr(buildings))
                .Add("roads", JsonValue.Arr(roads))
                .Add("waterNodes", JsonValue.Arr(waterNodes))
                .Add("network", new JsonObjectBuilder()
                    .Add("districts", JsonValue.Arr(networkDistricts))
                    .Add("totalRoadCapacity", s.Network.TotalRoadCapacity)
                    .Add("totalWaterSupply", s.Network.TotalWaterSupply)
                    .Add("totalWaterPollution", s.Network.TotalWaterPollution)
                    .Build())
                .Add("disasters", JsonValue.Arr(disasters))
                .Add("repairs", JsonValue.Arr(repairs))
                .Add("causality", JsonValue.Arr(causality))
                .Add("runEnded", s.RunEnded)
                .AddNullable("endingId", s.EndingId)
                .Add("loopholeCount", s.LoopholeCount)
                .Add("treasury", s.Treasury)
                .Build();
        }

        public static string ToCanonicalJson(MedievalState s)
        {
            return CanonicalJson.Write(ToJsonValue(s));
        }

        public static string Hash(MedievalState s)
        {
            return StateSerializer.Sha256Hex(ToCanonicalJson(s));
        }

        public static Result<MedievalState> FromJson(string json)
        {
            var parsed = JsonParser.Parse(json);
            if (!parsed.IsOk) return Result<MedievalState>.Fail(parsed.Error);
            JsonValue root = parsed.Value;
            if (root == null || root.Kind != JsonKind.Object) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state must be an object");
            var r = new FieldReader();

            string ruleset = r.Str(root, "rulesetId");
            if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
            if (!string.Equals(ruleset, MedievalConstants.RulesetId, StringComparison.Ordinal))
            {
                return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state ruleset mismatch: expected " + MedievalConstants.RulesetId + ", got " + ruleset);
            }
            int version = (int)r.Long(root, "stateVersion", int.MinValue, int.MaxValue);
            if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
            if (version != MedievalConstants.StateVersion)
            {
                return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "stateVersion mismatch: expected " + MedievalConstants.StateVersion + ", got " + version);
            }

            var s = new MedievalState
            {
                RulesetId = ruleset,
                StateVersion = version,
                Seed = (int)r.Long(root, "seed", int.MinValue, int.MaxValue),
                Turn = (int)r.Long(root, "turn", 0, int.MaxValue),
                RunEnded = r.Bool(root, "runEnded"),
                EndingId = r.NullableInt(root, "endingId"),
                LoopholeCount = (int)r.Long(root, "loopholeCount", 0, int.MaxValue),
                Treasury = r.Long(root, "treasury", long.MinValue, long.MaxValue),
            };
            if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);

            JsonValue w = r.Array(root, "w");
            s.W = new int[MedievalConstants.AxisCount];
            if (w != null)
            {
                if (w.Items.Count != MedievalConstants.AxisCount) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: w must have 16 values");
                for (int i = 0; i < w.Items.Count; i++)
                {
                    JsonValue v = w.Items[i];
                    if (v.Kind != JsonKind.Integer || v.IntValue < MedievalConstants.WeightMin || v.IntValue > MedievalConstants.WeightMax)
                        return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: w value out of range");
                    s.W[i] = (int)v.IntValue;
                }
            }

            JsonValue statutes = r.Array(root, "statutes");
            if (statutes != null)
            {
                for (int i = 0; i < statutes.Items.Count; i++)
                {
                    JsonValue t = statutes.Items[i];
                    var st = new Statute
                    {
                        Id = r.Str(t, "id"),
                        RawText = r.Str(t, "rawText"),
                        SunsetTurns = r.NullableInt(t, "sunsetTurns"),
                        Hierarchy = (int)r.Long(t, "hierarchy", MedievalConstants.HierarchyMin, MedievalConstants.HierarchyMax),
                        Ambiguity = (int)r.Long(t, "ambiguity", MedievalConstants.AmbiguityMin, MedievalConstants.AmbiguityMax),
                        Nudge = (int)r.Long(t, "nudge", NudgeKinds.None, NudgeKinds.NudgePlusExplanation),
                        IsValid = r.Bool(t, "isValid"),
                        CreatedTurn = (int)r.Long(t, "createdTurn", 0, int.MaxValue),
                        ExpiresTurn = (int)r.Long(t, "expiresTurn", 0, int.MaxValue),
                        Axis = (int)r.Long(t, "axis", MedievalConstants.NoAxis, MedievalConstants.AxisCount - 1),
                        Delta = (int)r.Long(t, "delta", int.MinValue, int.MaxValue),
                        Keyword = r.NullableStr(t, "keyword"),
                        InvalidReason = (int)r.Long(t, "invalidReason", InvalidReasons.None, InvalidReasons.Preempted),
                        InvalidatedTurn = (int)r.Long(t, "invalidatedTurn", 0, int.MaxValue),
                    };
                    if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
                    if (string.IsNullOrEmpty(st.Id)) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: statute id is empty");
                    for (int j = 0; j < s.Statutes.Count; j++) if (string.Equals(s.Statutes[j].Id, st.Id, StringComparison.Ordinal)) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: duplicate statute id " + st.Id);
                    s.Statutes.Add(st);
                }
            }

            JsonValue districts = r.Array(root, "districts");
            if (districts != null)
            {
                if (districts.Items.Count != MedievalConstants.DistrictCount) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: districts must have 8 entries");
                for (int i = 0; i < districts.Items.Count; i++)
                {
                    JsonValue o = districts.Items[i];
                    var d = new MedievalDistrict
                    {
                        Id = r.Str(o, "id"),
                        Name = r.Str(o, "name"),
                        InitialRole = r.Str(o, "initialRole"),
                        Role = r.Str(o, "role"),
                        Axis = (int)r.Long(o, "axis", 0, MedievalConstants.AxisCount - 1),
                        ParcelCount = (int)r.Long(o, "parcelCount", 0, int.MaxValue),
                        BasePopulation = (int)r.Long(o, "basePopulation", 0, int.MaxValue),
                        Population = (int)r.Long(o, "population", 0, int.MaxValue),
                        BaseLandValue = (int)r.Long(o, "baseLandValue", 0, int.MaxValue),
                        LandValue = (int)r.Long(o, "landValue", 0, int.MaxValue),
                        BaseTax = (int)r.Long(o, "baseTax", 0, 1000),
                        TaxRate = (int)r.Long(o, "taxRate", 0, 1000),
                        TaxRevenue = (int)r.Long(o, "taxRevenue", 0, int.MaxValue),
                        BaseUpkeep = (int)r.Long(o, "baseUpkeep", 0, int.MaxValue),
                        UpkeepCost = (int)r.Long(o, "upkeepCost", 0, int.MaxValue),
                        GrowthBias = (int)r.Long(o, "growthBias", 0, int.MaxValue),
                        RoadWeight = (int)r.Long(o, "roadWeight", 0, 1000),
                        WaterWeight = (int)r.Long(o, "waterWeight", 0, 1000),
                        PollutionBias = (int)r.Long(o, "pollutionBias", 0, 1000),
                        Appeal = (int)r.Long(o, "appeal", 0, 1000),
                        ConstructionDemand = (int)r.Long(o, "constructionDemand", 0, 1000),
                        InspectionRequired = r.Bool(o, "inspectionRequired"),
                        PreferredUse = r.Str(o, "preferredUse"),
                    };
                    if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
                    if (string.IsNullOrEmpty(d.Id) || string.IsNullOrEmpty(d.Name) || string.IsNullOrEmpty(d.PreferredUse))
                        return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: district field is empty");
                    if (d.ParcelCount != MedievalConstants.ParcelsPerDistrict) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: district parcelCount mismatch");
                    for (int j = 0; j < s.Districts.Count; j++) if (string.Equals(s.Districts[j].Id, d.Id, StringComparison.Ordinal)) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: duplicate district id " + d.Id);
                    JsonValue templates = r.Array(o, "buildingTemplates");
                    if (templates != null)
                    {
                        for (int t = 0; t < templates.Items.Count; t++)
                        {
                            JsonValue to = templates.Items[t];
                            var tpl = new MedievalBuildingTemplate { Type = r.Str(to, "type"), Material = r.Str(to, "material"), Use = r.Str(to, "use") };
                            if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
                            if (string.IsNullOrEmpty(tpl.Type) || string.IsNullOrEmpty(tpl.Material) || string.IsNullOrEmpty(tpl.Use))
                                return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: building template field is empty");
                            d.BuildingTemplates.Add(tpl);
                        }
                    }
                    s.Districts.Add(d);
                }
            }

            JsonValue parcels = r.Array(root, "parcels");
            if (parcels != null)
            {
                if (parcels.Items.Count != MedievalConstants.TotalParcels) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: parcels must have 384 entries");
                var perDistrict = new int[MedievalConstants.DistrictCount];
                for (int i = 0; i < parcels.Items.Count; i++)
                {
                    JsonValue o = parcels.Items[i];
                    var p = new MedievalParcel
                    {
                        Id = r.Str(o, "id"),
                        DistrictId = r.Str(o, "districtId"),
                        Col = (int)r.Long(o, "col", 0, MedievalConstants.ParcelCols - 1),
                        Row = (int)r.Long(o, "row", 0, MedievalConstants.ParcelRows - 1),
                        BuildingId = r.NullableStr(o, "buildingId"),
                    };
                    if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
                    if (string.IsNullOrEmpty(p.Id)) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: parcel id is empty");
                    for (int j = 0; j < s.Parcels.Count; j++) if (string.Equals(s.Parcels[j].Id, p.Id, StringComparison.Ordinal)) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: duplicate parcel id " + p.Id);
                    int di = DistrictIndex(s, p.DistrictId);
                    if (di < 0) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: parcel references unknown district " + p.DistrictId);
                    perDistrict[di]++;
                    s.Parcels.Add(p);
                }
                for (int d = 0; d < perDistrict.Length; d++)
                {
                    if (perDistrict[d] != MedievalConstants.ParcelsPerDistrict) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: district parcel count mismatch");
                }
            }

            JsonValue buildings = r.Array(root, "buildings");
            if (buildings != null)
            {
                if (buildings.Items.Count > MedievalConstants.MaxBuildingCount) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: too many buildings");
                for (int i = 0; i < buildings.Items.Count; i++)
                {
                    JsonValue o = buildings.Items[i];
                    var b = new MedievalBuilding
                    {
                        Id = r.Str(o, "id"),
                        DistrictId = r.Str(o, "districtId"),
                        ParcelId = r.Str(o, "parcelId"),
                        Type = r.Str(o, "type"),
                        Material = r.Str(o, "material"),
                        Use = r.Str(o, "use"),
                        BuiltTurn = (int)r.Long(o, "builtTurn", 0, int.MaxValue),
                        Condition = (int)r.Long(o, "condition", 0, MedievalConstants.ConditionMax),
                        InspectedTurn = (int)r.Long(o, "inspectedTurn", 0, int.MaxValue),
                        LastRepairTurn = (int)r.Long(o, "lastRepairTurn", 0, int.MaxValue),
                        RepairCount = (int)r.Long(o, "repairCount", 0, int.MaxValue),
                    };
                    if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
                    if (string.IsNullOrEmpty(b.Id) || string.IsNullOrEmpty(b.Type) || string.IsNullOrEmpty(b.Material) || string.IsNullOrEmpty(b.Use))
                        return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: building field is empty");
                    for (int j = 0; j < s.Buildings.Count; j++) if (string.Equals(s.Buildings[j].Id, b.Id, StringComparison.Ordinal)) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: duplicate building id " + b.Id);
                    if (DistrictIndex(s, b.DistrictId) < 0) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: building references unknown district " + b.DistrictId);
                    MedievalParcel parcel = FindParcel(s, b.ParcelId);
                    if (parcel == null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: building references unknown parcel " + b.ParcelId);
                    if (!string.Equals(parcel.BuildingId, b.Id, StringComparison.Ordinal)) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: parcel/building reference mismatch for " + b.Id);
                    if (!string.Equals(parcel.DistrictId, b.DistrictId, StringComparison.Ordinal)) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: building district mismatch for " + b.Id);
                    s.Buildings.Add(b);
                }
                int seated = 0;
                for (int i = 0; i < s.Parcels.Count; i++) if (!string.IsNullOrEmpty(s.Parcels[i].BuildingId)) seated++;
                if (seated != s.Buildings.Count) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: building and parcel counts differ");
            }

            JsonValue roads = r.Array(root, "roads");
            if (roads != null)
            {
                for (int i = 0; i < roads.Items.Count; i++)
                {
                    JsonValue o = roads.Items[i];
                    var e = new MedievalRoadEdge
                    {
                        Id = r.Str(o, "id"),
                        From = r.Str(o, "from"),
                        To = r.Str(o, "to"),
                        Distance = (int)r.Long(o, "distance", 0, int.MaxValue),
                        Capacity = (int)r.Long(o, "capacity", 0, int.MaxValue),
                        Toll = (int)r.Long(o, "toll", 0, int.MaxValue),
                        IsBridge = r.Bool(o, "isBridge"),
                        BridgeIntact = r.Bool(o, "bridgeIntact"),
                        Blocked = r.Bool(o, "blocked"),
                    };
                    if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
                    if (string.IsNullOrEmpty(e.Id) || string.IsNullOrEmpty(e.From) || string.IsNullOrEmpty(e.To))
                        return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: road field is empty");
                    for (int j = 0; j < s.Roads.Count; j++) if (string.Equals(s.Roads[j].Id, e.Id, StringComparison.Ordinal)) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: duplicate road id " + e.Id);
                    s.Roads.Add(e);
                }
            }

            JsonValue waterNodes = r.Array(root, "waterNodes");
            if (waterNodes != null)
            {
                for (int i = 0; i < waterNodes.Items.Count; i++)
                {
                    JsonValue o = waterNodes.Items[i];
                    var n = new MedievalWaterNode
                    {
                        Id = r.Str(o, "id"),
                        DistrictId = r.Str(o, "districtId"),
                        Kind = r.Str(o, "kind"),
                        Supply = (int)r.Long(o, "supply", 0, int.MaxValue),
                        WaterAmount = (int)r.Long(o, "waterAmount", 0, int.MaxValue),
                        PollutionSource = (int)r.Long(o, "pollutionSource", 0, MedievalConstants.QualityMax),
                        Pollution = (int)r.Long(o, "pollution", 0, MedievalConstants.QualityMax),
                        Quality = (int)r.Long(o, "quality", 0, MedievalConstants.QualityMax),
                        Drainage = (int)r.Long(o, "drainage", 0, int.MaxValue),
                    };
                    if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
                    if (string.IsNullOrEmpty(n.Id) || string.IsNullOrEmpty(n.DistrictId) || string.IsNullOrEmpty(n.Kind))
                        return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: water node field is empty");
                    if (!string.Equals(n.Kind, "well", StringComparison.Ordinal) && !string.Equals(n.Kind, "channel", StringComparison.Ordinal))
                        return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: unknown water node kind " + n.Kind);
                    if (DistrictIndex(s, n.DistrictId) < 0) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: water node references unknown district " + n.DistrictId);
                    JsonValue up = r.Array(o, "upstream");
                    if (up != null)
                    {
                        for (int u = 0; u < up.Items.Count; u++)
                        {
                            if (up.Items[u].Kind != JsonKind.String) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: upstream must contain strings");
                            n.Upstream.Add(up.Items[u].StringValue);
                        }
                    }
                    for (int j = 0; j < s.WaterNodes.Count; j++) if (string.Equals(s.WaterNodes[j].Id, n.Id, StringComparison.Ordinal)) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: duplicate water node id " + n.Id);
                    s.WaterNodes.Add(n);
                }
                for (int i = 0; i < s.WaterNodes.Count; i++)
                {
                    for (int u = 0; u < s.WaterNodes[i].Upstream.Count; u++)
                    {
                        if (FindWaterNode(s, s.WaterNodes[i].Upstream[u]) == null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: unknown upstream water node " + s.WaterNodes[i].Upstream[u]);
                    }
                }
            }

            JsonValue network = r.Obj(root, "network");
            if (network != null)
            {
                JsonValue nds = r.Array(network, "districts");
                if (nds != null)
                {
                    if (nds.Items.Count != MedievalConstants.DistrictCount) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: network districts must have 8 entries");
                    for (int i = 0; i < nds.Items.Count; i++)
                    {
                        JsonValue o = nds.Items[i];
                        var d = new MedievalDistrictNetworkState
                        {
                            DistrictId = r.Str(o, "districtId"),
                            RoadConnected = r.Bool(o, "roadConnected"),
                            RoadDistance = (int)r.Long(o, "roadDistance", 0, int.MaxValue),
                            RoadCapacity = (int)r.Long(o, "roadCapacity", 0, int.MaxValue),
                            WaterSupply = (int)r.Long(o, "waterSupply", 0, int.MaxValue),
                            WaterDemand = (int)r.Long(o, "waterDemand", 0, int.MaxValue),
                            WaterShortage = (int)r.Long(o, "waterShortage", 0, int.MaxValue),
                            WaterPollution = (int)r.Long(o, "waterPollution", 0, int.MaxValue),
                            WaterQuality = (int)r.Long(o, "waterQuality", 0, MedievalConstants.QualityMax),
                        };
                        if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
                        if (DistrictIndex(s, d.DistrictId) < 0) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: network references unknown district " + d.DistrictId);
                        for (int j = 0; j < s.Network.Districts.Count; j++) if (string.Equals(s.Network.Districts[j].DistrictId, d.DistrictId, StringComparison.Ordinal)) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: duplicate network district " + d.DistrictId);
                        s.Network.Districts.Add(d);
                    }
                }
                s.Network.TotalRoadCapacity = (int)r.Long(network, "totalRoadCapacity", 0, int.MaxValue);
                s.Network.TotalWaterSupply = (int)r.Long(network, "totalWaterSupply", 0, int.MaxValue);
                s.Network.TotalWaterPollution = (int)r.Long(network, "totalWaterPollution", 0, int.MaxValue);
                if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
            }

            JsonValue disasters = r.Array(root, "disasters");
            if (disasters != null)
            {
                for (int i = 0; i < disasters.Items.Count; i++)
                {
                    JsonValue o = disasters.Items[i];
                    var d = new MedievalDisasterRecord
                    {
                        Turn = (int)r.Long(o, "turn", 0, int.MaxValue),
                        Kind = r.Str(o, "kind"),
                        DistrictId = r.Str(o, "districtId"),
                        ParcelId = r.Str(o, "parcelId"),
                        BuildingId = r.Str(o, "buildingId"),
                        Risk = (int)r.Long(o, "risk", 0, int.MaxValue),
                        Roll = (int)r.Long(o, "roll", 0, int.MaxValue),
                        Damage = (int)r.Long(o, "damage", 0, int.MaxValue),
                        Destroyed = r.Bool(o, "destroyed"),
                    };
                    if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
                    if (string.IsNullOrEmpty(d.Kind) || string.IsNullOrEmpty(d.DistrictId) || string.IsNullOrEmpty(d.ParcelId) || string.IsNullOrEmpty(d.BuildingId))
                        return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: disaster field is empty");
                    s.Disasters.Add(d);
                }
            }

            JsonValue repairs = r.Array(root, "repairs");
            if (repairs != null)
            {
                for (int i = 0; i < repairs.Items.Count; i++)
                {
                    JsonValue o = repairs.Items[i];
                    var rec = new MedievalRepairRecord
                    {
                        Turn = (int)r.Long(o, "turn", 0, int.MaxValue),
                        BuildingId = r.Str(o, "buildingId"),
                        DistrictId = r.Str(o, "districtId"),
                        Cost = (int)r.Long(o, "cost", 0, int.MaxValue),
                        RestoredTo = (int)r.Long(o, "restoredTo", 0, MedievalConstants.ConditionMax),
                    };
                    if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
                    if (string.IsNullOrEmpty(rec.BuildingId) || string.IsNullOrEmpty(rec.DistrictId)) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: repair field is empty");
                    s.Repairs.Add(rec);
                }
            }

            JsonValue causality = r.Array(root, "causality");
            if (causality != null)
            {
                for (int i = 0; i < causality.Items.Count; i++)
                {
                    JsonValue o = causality.Items[i];
                    var rec = new MedievalCausalRecord
                    {
                        Turn = (int)r.Long(o, "turn", 0, int.MaxValue),
                        Kind = r.Str(o, "kind"),
                        Cause = r.Str(o, "cause"),
                        Outcome = r.Str(o, "outcome"),
                        Axis = (int)r.Long(o, "axis", MedievalConstants.NoAxis, MedievalConstants.AxisCount - 1),
                        Value = (int)r.Long(o, "value", int.MinValue, int.MaxValue),
                    };
                    if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
                    if (string.IsNullOrEmpty(rec.Kind) || string.IsNullOrEmpty(rec.Cause) || string.IsNullOrEmpty(rec.Outcome))
                        return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: causal record field is empty");
                    s.Causality.Add(rec);
                }
            }

            if (r.Error != null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: " + r.Error);
            if (s.RunEnded && !s.EndingId.HasValue) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "state: runEnded without endingId");
            return Result<MedievalState>.Ok(s);
        }

        private static int DistrictIndex(MedievalState s, string id)
        {
            for (int i = 0; i < s.Districts.Count; i++)
            {
                if (string.Equals(s.Districts[i].Id, id, StringComparison.Ordinal)) return i;
            }
            return -1;
        }

        private static MedievalParcel FindParcel(MedievalState s, string id)
        {
            for (int i = 0; i < s.Parcels.Count; i++)
            {
                if (string.Equals(s.Parcels[i].Id, id, StringComparison.Ordinal)) return s.Parcels[i];
            }
            return null;
        }

        private static MedievalWaterNode FindWaterNode(MedievalState s, string id)
        {
            for (int i = 0; i < s.WaterNodes.Count; i++)
            {
                if (string.Equals(s.WaterNodes[i].Id, id, StringComparison.Ordinal)) return s.WaterNodes[i];
            }
            return null;
        }

        private sealed class FieldReader
        {
            public string Error;

            public void Fail(string m)
            {
                if (Error == null) Error = m;
            }

            private JsonValue Field(JsonValue o, string key)
            {
                JsonValue v = o == null ? null : o.Get(key);
                if (v == null) Fail("missing field '" + key + "'");
                return v;
            }

            public long Long(JsonValue o, string key, long min, long max)
            {
                JsonValue v = Field(o, key);
                if (v == null) return 0;
                if (v.Kind != JsonKind.Integer || v.IntValue < min || v.IntValue > max)
                {
                    Fail("field '" + key + "' is not an integer in range");
                    return 0;
                }
                return v.IntValue;
            }

            public int? NullableInt(JsonValue o, string key)
            {
                JsonValue v = Field(o, key);
                if (v == null || v.Kind == JsonKind.Null) return null;
                if (v.Kind != JsonKind.Integer || v.IntValue < int.MinValue || v.IntValue > int.MaxValue)
                {
                    Fail("field '" + key + "' is not an integer");
                    return null;
                }
                return (int)v.IntValue;
            }

            public bool Bool(JsonValue o, string key)
            {
                JsonValue v = Field(o, key);
                if (v == null) return false;
                if (v.Kind != JsonKind.Bool)
                {
                    Fail("field '" + key + "' is not a boolean");
                    return false;
                }
                return v.BoolValue;
            }

            public string Str(JsonValue o, string key)
            {
                JsonValue v = Field(o, key);
                if (v == null) return null;
                if (v.Kind != JsonKind.String)
                {
                    Fail("field '" + key + "' is not a string");
                    return null;
                }
                return v.StringValue;
            }

            public string NullableStr(JsonValue o, string key)
            {
                JsonValue v = Field(o, key);
                if (v == null || v.Kind == JsonKind.Null) return null;
                if (v.Kind != JsonKind.String)
                {
                    Fail("field '" + key + "' is not a string");
                    return null;
                }
                return v.StringValue;
            }

            public JsonValue Array(JsonValue o, string key)
            {
                JsonValue v = Field(o, key);
                if (v == null) return null;
                if (v.Kind != JsonKind.Array)
                {
                    Fail("field '" + key + "' is not an array");
                    return null;
                }
                return v;
            }

            public JsonValue Obj(JsonValue o, string key)
            {
                JsonValue v = Field(o, key);
                if (v == null) return null;
                if (v.Kind != JsonKind.Object)
                {
                    Fail("field '" + key + "' is not an object");
                    return null;
                }
                return v;
            }
        }
    }
}
