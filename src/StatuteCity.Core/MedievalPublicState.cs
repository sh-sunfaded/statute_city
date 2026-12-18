using System.Collections.Generic;

namespace StatuteCity.Core
{
    /// <summary>
    /// The only allowlisted projection of a medieval state that may leave the deterministic core toward the bridge,
    /// newspaper, SLM, map and labels. Raw W, internal statute interpretation, Treasury, Seed, PRNG state, future
    /// disasters, internal Risk/Roll and uninspected Condition are never copied here.
    /// </summary>
    public static class MedievalPublicState
    {
        public const string LegacyRulesetId = "legacy-3zone-v1";
        public const int LegacyStateVersion = 1;

        public static JsonValue ToJsonValue(MedievalState s)
        {
            var districts = new List<JsonValue>(s.Districts.Count);
            for (int i = 0; i < s.Districts.Count; i++)
            {
                MedievalDistrict d = s.Districts[i];
                MedievalDistrictNetworkState n = s.Network == null ? null : s.Network.Find(d.Id);
                districts.Add(new JsonObjectBuilder()
                    .Add("id", d.Id)
                    .Add("name", d.Name)
                    .Add("initialRole", d.InitialRole)
                    .Add("role", d.Role)
                    .Add("axis", d.Axis)
                    .Add("population", d.Population)
                    .Add("landValue", d.LandValue)
                    .Add("taxRate", d.TaxRate)
                    .Add("taxRevenue", d.TaxRevenue)
                    .Add("upkeepCost", d.UpkeepCost)
                    .Add("roadConnected", n != null && n.RoadConnected)
                    .Add("roadDistance", n == null ? 0 : n.RoadDistance)
                    .Add("roadCapacity", n == null ? 0 : n.RoadCapacity)
                    .Add("waterSupply", n == null ? 0 : n.WaterSupply)
                    .Add("waterDemand", n == null ? 0 : n.WaterDemand)
                    .Add("waterShortage", n == null ? 0 : n.WaterShortage)
                    .Add("waterPollution", n == null ? 0 : n.WaterPollution)
                    .Add("waterQuality", n == null ? 0 : n.WaterQuality)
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
                bool inspected = b.InspectedTurn > 0 && b.InspectedTurn <= s.Turn;
                var o = new JsonObjectBuilder()
                    .Add("id", b.Id)
                    .Add("districtId", b.DistrictId)
                    .Add("parcelId", b.ParcelId)
                    .Add("type", b.Type)
                    .Add("material", b.Material)
                    .Add("use", b.Use)
                    .Add("inspected", inspected);
                if (inspected) o.Add("observedCondition", b.Condition);
                else o.Add("observedCondition", JsonValue.Null);
                buildings.Add(o.Build());
            }

            var roads = new List<JsonValue>(s.Roads.Count);
            for (int i = 0; i < s.Roads.Count; i++)
            {
                MedievalRoadEdge e = s.Roads[i];
                roads.Add(new JsonObjectBuilder()
                    .Add("id", e.Id)
                    .Add("from", e.From)
                    .Add("to", e.To)
                    .Add("isBridge", e.IsBridge)
                    .Add("bridgeIntact", e.BridgeIntact)
                    .Add("blocked", e.Blocked)
                    .Build());
            }

            var waterNodes = new List<JsonValue>(s.WaterNodes.Count);
            for (int i = 0; i < s.WaterNodes.Count; i++)
            {
                MedievalWaterNode n = s.WaterNodes[i];
                waterNodes.Add(new JsonObjectBuilder()
                    .Add("id", n.Id)
                    .Add("districtId", n.DistrictId)
                    .Add("kind", n.Kind)
                    .Add("supply", n.Supply)
                    .Add("waterAmount", n.WaterAmount)
                    .Add("pollution", n.Pollution)
                    .Add("quality", n.Quality)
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
                    .Add("buildingId", d.BuildingId)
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

            var statutes = new List<JsonValue>(s.Statutes.Count);
            for (int i = 0; i < s.Statutes.Count; i++)
            {
                Statute t = s.Statutes[i];
                statutes.Add(new JsonObjectBuilder()
                    .Add("id", t.Id)
                    .Add("text", t.RawText)
                    .Add("createdTurn", t.CreatedTurn)
                    .Add("expiresTurn", t.ExpiresTurn)
                    .Add("isValid", t.IsValid)
                    .Add("invalidReason", t.InvalidReason)
                    .Add("invalidatedTurn", t.InvalidatedTurn)
                    .Build());
            }

            return new JsonObjectBuilder()
                .Add("rulesetId", s.RulesetId)
                .Add("stateVersion", s.StateVersion)
                .Add("turn", s.Turn)
                .Add("runEnded", s.RunEnded)
                .AddNullable("endingId", s.EndingId)
                .Add("loopholeCount", s.LoopholeCount)
                .Add("validCount", s.ValidStatuteCount())
                .Add("districts", JsonValue.Arr(districts))
                .Add("parcels", JsonValue.Arr(parcels))
                .Add("buildings", JsonValue.Arr(buildings))
                .Add("roads", JsonValue.Arr(roads))
                .Add("waterNodes", JsonValue.Arr(waterNodes))
                .Add("disasters", JsonValue.Arr(disasters))
                .Add("repairs", JsonValue.Arr(repairs))
                .Add("statutes", JsonValue.Arr(statutes))
                .Build();
        }

        public static string ToCanonicalJson(MedievalState s)
        {
            return CanonicalJson.Write(ToJsonValue(s));
        }

        public static JsonValue ReportJson(MedievalTurnReport r)
        {
            var loopholes = new List<JsonValue>();
            if (r != null)
            {
                for (int i = 0; i < r.Loopholes.Count; i++)
                {
                    MedievalLoopholeEvent e = r.Loopholes[i];
                    loopholes.Add(new JsonObjectBuilder()
                        .Add("ordinal", e.Ordinal)
                        .Add("validCount", e.ValidCount)
                        .Add("excess", e.Excess)
                        .Build());
                }
            }
            var constructed = new List<JsonValue>();
            var converted = new List<JsonValue>();
            if (r != null)
            {
                for (int i = 0; i < r.ConstructedBuildingIds.Count; i++) constructed.Add(JsonValue.Str(r.ConstructedBuildingIds[i]));
                for (int i = 0; i < r.ConvertedBuildingIds.Count; i++) converted.Add(JsonValue.Str(r.ConvertedBuildingIds[i]));
            }
            return new JsonObjectBuilder()
                .Add("turn", r == null ? 0 : r.Turn)
                .Add("runEnded", r != null && r.RunEnded)
                .AddNullable("endingId", r == null ? null : r.EndingId)
                .Add("loopholes", JsonValue.Arr(loopholes))
                .Add("constructedBuildingIds", JsonValue.Arr(constructed))
                .Add("convertedBuildingIds", JsonValue.Arr(converted))
                .Build();
        }
    }
}
