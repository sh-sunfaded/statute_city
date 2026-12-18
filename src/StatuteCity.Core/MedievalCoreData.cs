using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace StatuteCity.Core
{
    /// <summary>
    /// A-only test balance values for the medieval-city core (plan A). Never load these as production values;
    /// production data is decided in C1. All values are integers.
    /// </summary>
    public sealed class MedievalBalance
    {
        public int Version;
        public int Gamma;
        public int DeltaClip;
        public int EndThreshold;
        public int TurnLimit;
        public int LawLimit;
        public int LawRearm;
        public int ZoneRateLimit;
        public int InitialTreasury;
        public int FiscalAxis;
        public int TaxWeight;
        public int TaxRateMax;
        public int UpkeepBase;
        public int UpkeepPerBuilding;
        public int UpkeepWeight;
        public int InspectionRequiredThreshold;
        public int InspectionAgingMul;
        public int LandValueAccessWeight;
        public int LandValueWaterWeight;
        public int LandValueUseWeight;
        public int LandValuePollutionWeight;
        public int LandValueAppealWeight;
        public int LandValueMin;
        public int LandValueMax;
        public int PopulationGrowthRate;
        public int PopulationAppealWeight;
        public int PopulationMin;
        public int PopulationMax;
        public int DemandBase;
        public int DemandLandValueWeight;
        public int DemandPopulationWeight;
        public int DemandPollutionWeight;
        public int DemandMin;
        public int DemandMax;
        public int ConstructionDemandThreshold;
        public int ConstructionLandValueThreshold;
        public int ConstructionPerTurn;
        public int ConversionDemandThreshold;
        public int ConversionLandValueThreshold;
        public int ConversionsPerTurn;
        public int BuildingCost;
        public int RoadCapacityBase;
        public int RoadCapacityLandWeight;
        public int RoadTollBase;
        public int RoadBlockThreshold;
        public int RoadRepairThreshold;
        public int BridgeCollapseThreshold;
        public int RoadDistancePenalty;
        public int WaterDemandPerBuilding;
        public int PopulationPerWaterUnit;
        public int WellDepletionPerTurn;
        public int WellRestorePerTurn;
        public int WaterNeglectThreshold;
        public int WaterRestoreThreshold;
        public int PollutionThreshold;
        public int PollutionPerTurn;
        public int PollutionCleanupPerTurn;
        public int WaterQualityAttenuation;
        public int WaterQualityMax;
        public int AgingPerTurn;
        public int WoodAgingMul;
        public int StoneAgingMul;
        public int BrickAgingMul;
        public int RepairCost;
        public int RepairThreshold;
        public int RepairRestore;
        public int FireBaseRisk;
        public int FireConditionRisk;
        public int WoodFireRisk;
        public int StoneFireRisk;
        public int BrickFireRisk;
        public int FloodBaseRisk;
        public int FloodWaterRisk;
        public int FloodLowlandRisk;
        public int FireDamage;
        public int FloodDamage;
        public int DisasterChanceScale;
        public int AppealBase;
        public int AppealWaterWeight;
        public int AppealPollutionWeight;
        public int AppealLandValueWeight;
        public int LoopholePenaltyPerExcess;
        public int LoopholePenaltyMax;
    }

    public sealed class MedievalDistrictConfig
    {
        public string Id;
        public string Name;
        public string InitialRole;
        public string PreferredUse;
        public int Axis;
        public int ParcelCount;
        public int BasePopulation;
        public int BaseLandValue;
        public int BaseTax;
        public int BaseUpkeep;
        public int GrowthBias;
        public int RoadWeight;
        public int WaterWeight;
        public int PollutionBias;
        public int WellCount;
        public int WellSupply;
        public int ChannelSupply;
        public int FloodBias;
        public List<MedievalBuildingTemplate> BuildingTemplates = new List<MedievalBuildingTemplate>();
    }

    public sealed class MedievalKeyword
    {
        public string Keyword;
        public int Axis;
        public int Delta;
        public int Priority;
    }

    /// <summary>
    /// Core data of the medieval-city ruleset. Test fixtures contain A-only values; production values are loaded from
    /// embedded resources by LoadEmbedded after C1 decisions.
    /// </summary>
    public sealed class MedievalCoreData
    {
        public const string BalanceResource = "StatuteCity.Data.medieval-balance.json";
        public const string DistrictsResource = "StatuteCity.Data.medieval-districts.json";
        public const string KeywordsResource = "StatuteCity.Data.medieval-keywords.json";
        public const string EndingsResource = "StatuteCity.Data.medieval-endings.json";

        public MedievalBalance Balance;
        public MedievalDistrictConfig[] DistrictConfigs = new MedievalDistrictConfig[0];
        public MedievalKeyword[] Keywords = new MedievalKeyword[0];
        public MedievalEndingTable Endings;
        public MedievalBuildingSpec[] BuildingSpecs = new MedievalBuildingSpec[0];

        public static Result<MedievalCoreData> LoadEmbedded()
        {
            var b = ReadResource(BalanceResource);
            if (!b.IsOk) return Result<MedievalCoreData>.Fail(b.Error);
            var d = ReadResource(DistrictsResource);
            if (!d.IsOk) return Result<MedievalCoreData>.Fail(d.Error);
            var k = ReadResource(KeywordsResource);
            if (!k.IsOk) return Result<MedievalCoreData>.Fail(k.Error);
            var e = ReadResource(EndingsResource);
            if (!e.IsOk) return Result<MedievalCoreData>.Fail(e.Error);
            return FromJson(b.Value, d.Value, k.Value, e.Value);
        }

        public static Result<string> ReadResource(string name)
        {
            try
            {
                Assembly asm = typeof(MedievalCoreData).Assembly;
                using (Stream s = asm.GetManifestResourceStream(name))
                {
                    if (s == null) return Result<string>.Fail(ErrorCodes.InvalidData, "missing embedded resource " + name);
                    using (var r = new StreamReader(s, new UTF8Encoding(false), true))
                    {
                        return Result<string>.Ok(r.ReadToEnd());
                    }
                }
            }
            catch (Exception ex)
            {
                return Result<string>.Fail(ErrorCodes.Internal, "failed to read resource " + name + ": " + ex.Message);
            }
        }

        public MedievalBuildingSpec FindBuildingSpec(string type)
        {
            if (string.IsNullOrEmpty(type) || BuildingSpecs == null) return null;
            for (int i = 0; i < BuildingSpecs.Length; i++)
            {
                if (string.Equals(BuildingSpecs[i].Type, type, StringComparison.Ordinal)) return BuildingSpecs[i];
            }
            return null;
        }

        public static readonly string[] ApprovedNames = { "城下", "市場", "職人町", "住宅町", "河岸", "寺町", "農地", "外町" };
        public static readonly string[] ApprovedIds = { "castle", "market", "artisan", "residential", "riverside", "temple", "farm", "outer" };

        public static Result<MedievalCoreData> FromJson(string balanceJson, string districtsJson)
        {
            var b = ParseBalance(balanceJson);
            if (!b.IsOk) return Result<MedievalCoreData>.Fail(b.Error);
            var d = ParseDistricts(districtsJson);
            if (!d.IsOk) return Result<MedievalCoreData>.Fail(d.Error);
            var specs = ParseBuildingCatalog(districtsJson);
            if (!specs.IsOk) return Result<MedievalCoreData>.Fail(specs.Error);
            return Result<MedievalCoreData>.Ok(new MedievalCoreData { Balance = b.Value, DistrictConfigs = d.Value, BuildingSpecs = specs.Value });
        }

        public static Result<MedievalCoreData> FromJson(string balanceJson, string districtsJson, string keywordsJson)
        {
            var b = ParseBalance(balanceJson);
            if (!b.IsOk) return Result<MedievalCoreData>.Fail(b.Error);
            var d = ParseDistricts(districtsJson);
            if (!d.IsOk) return Result<MedievalCoreData>.Fail(d.Error);
            var k = ParseKeywords(keywordsJson);
            if (!k.IsOk) return Result<MedievalCoreData>.Fail(k.Error);
            var specs = ParseBuildingCatalog(districtsJson);
            if (!specs.IsOk) return Result<MedievalCoreData>.Fail(specs.Error);
            return Result<MedievalCoreData>.Ok(new MedievalCoreData { Balance = b.Value, DistrictConfigs = d.Value, Keywords = k.Value, BuildingSpecs = specs.Value });
        }

        public static Result<MedievalCoreData> FromJson(string balanceJson, string districtsJson, string keywordsJson, string endingsJson)
        {
            var b = ParseBalance(balanceJson);
            if (!b.IsOk) return Result<MedievalCoreData>.Fail(b.Error);
            var d = ParseDistricts(districtsJson);
            if (!d.IsOk) return Result<MedievalCoreData>.Fail(d.Error);
            var k = ParseKeywords(keywordsJson);
            if (!k.IsOk) return Result<MedievalCoreData>.Fail(k.Error);
            var e = ParseEndings(endingsJson, b.Value);
            if (!e.IsOk) return Result<MedievalCoreData>.Fail(e.Error);
            var specs = ParseBuildingCatalog(districtsJson);
            if (!specs.IsOk) return Result<MedievalCoreData>.Fail(specs.Error);
            return Result<MedievalCoreData>.Ok(new MedievalCoreData
            {
                Balance = b.Value,
                DistrictConfigs = d.Value,
                Keywords = k.Value,
                Endings = e.Value,
                BuildingSpecs = specs.Value,
            });
        }

        public static Result<MedievalBuildingSpec[]> ParseBuildingCatalog(string districtsJson)
        {
            var p = JsonParser.Parse(districtsJson);
            if (!p.IsOk) return Result<MedievalBuildingSpec[]>.Fail(ErrorCodes.InvalidData, "medieval-districts.json: " + p.Error.Message);
            JsonValue arr = p.Value.Get("buildings");
            if (arr == null) return Result<MedievalBuildingSpec[]>.Ok(new MedievalBuildingSpec[0]);
            if (arr.Kind != JsonKind.Array) return Result<MedievalBuildingSpec[]>.Fail(ErrorCodes.InvalidData, "medieval-districts.json: buildings must be an array");
            var r = new Reader("medieval-districts.json");
            var list = new List<MedievalBuildingSpec>();
            for (int i = 0; i < arr.Items.Count; i++)
            {
                JsonValue o = arr.Items[i];
                var spec = new MedievalBuildingSpec
                {
                    Type = r.Str(o, "type"),
                    Material = r.Str(o, "material"),
                    Use = r.Str(o, "use"),
                    Cost = r.Int(o, "cost", 0, int.MaxValue),
                    Upkeep = r.Int(o, "upkeep", 0, int.MaxValue),
                    InitialAge = r.Int(o, "initialAge", 0, 1000),
                };
                if (r.Error != null) return Result<MedievalBuildingSpec[]>.Fail(ErrorCodes.InvalidData, r.Error);
                if (string.IsNullOrEmpty(spec.Type) || string.IsNullOrEmpty(spec.Material) || string.IsNullOrEmpty(spec.Use))
                    return Result<MedievalBuildingSpec[]>.Fail(ErrorCodes.InvalidData, "medieval-districts.json: building spec fields must not be empty");
                JsonValue conds = r.Arr(o, "conditions");
                if (r.Error != null) return Result<MedievalBuildingSpec[]>.Fail(ErrorCodes.InvalidData, r.Error);
                spec.Conditions = new string[conds.Items.Count];
                for (int c = 0; c < conds.Items.Count; c++)
                {
                    JsonValue cv = conds.Items[c];
                    if (cv.Kind != JsonKind.String || cv.StringValue.Length == 0)
                        return Result<MedievalBuildingSpec[]>.Fail(ErrorCodes.InvalidData, "medieval-districts.json: building condition must be a non-empty string");
                    spec.Conditions[c] = cv.StringValue;
                }
                for (int j = 0; j < list.Count; j++)
                {
                    if (string.Equals(list[j].Type, spec.Type, StringComparison.Ordinal))
                        return Result<MedievalBuildingSpec[]>.Fail(ErrorCodes.InvalidData, "medieval-districts.json: duplicate building type '" + spec.Type + "'");
                }
                list.Add(spec);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Type, b.Type));
            return Result<MedievalBuildingSpec[]>.Ok(list.ToArray());
        }

        public static Result<MedievalEndingTable> ParseEndings(string json, MedievalBalance balance)
        {
            if (balance == null) return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, "medieval-endings.json: balance is null");
            var p = JsonParser.Parse(json);
            if (!p.IsOk) return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, "medieval-endings.json: " + p.Error.Message);
            var r = new Reader("medieval-endings.json");
            r.Int(p.Value, "version", 1, 1);
            if (r.Error != null) return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, r.Error);
            JsonValue refs = r.Arr(p.Value, "references");
            if (r.Error != null) return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, r.Error);
            if (refs.Items.Count == 0) return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, "medieval-endings.json: references is empty");
            var refList = new List<MedievalEndingReference>();
            for (int i = 0; i < refs.Items.Count; i++)
            {
                JsonValue o = refs.Items[i];
                var e = new MedievalEndingReference
                {
                    Id = r.Int(o, "id", 0, int.MaxValue),
                    Name = r.Str(o, "name"),
                };
                JsonValue pt = r.Arr(o, "point");
                if (r.Error != null) return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, r.Error);
                if (pt.Items.Count != MedievalConstants.AxisCount)
                    return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, "medieval-endings.json: point must have 16 coordinates");
                e.Point = new int[MedievalConstants.AxisCount];
                for (int a = 0; a < MedievalConstants.AxisCount; a++)
                {
                    JsonValue v = pt.Items[a];
                    if (v.Kind != JsonKind.Integer || v.IntValue < MedievalConstants.WeightMin || v.IntValue > MedievalConstants.WeightMax)
                        return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, "medieval-endings.json: point of id " + e.Id + " is out of range");
                    e.Point[a] = (int)v.IntValue;
                }
                refList.Add(e);
            }

            JsonValue hidden = r.Arr(p.Value, "hidden");
            if (r.Error != null) return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, r.Error);
            var hidList = new List<MedievalHiddenEnding>();
            for (int i = 0; i < hidden.Items.Count; i++)
            {
                JsonValue o = hidden.Items[i];
                var h = new MedievalHiddenEnding
                {
                    Id = r.Int(o, "id", 0, int.MaxValue),
                    Name = r.Str(o, "name"),
                };
                JsonValue all = r.Arr(o, "all");
                if (r.Error != null) return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, r.Error);
                if (all.Items.Count == 0)
                    return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, "medieval-endings.json: hidden ending " + h.Id + " has no conditions");
                h.All = new MedievalEndingCondition[all.Items.Count];
                for (int c = 0; c < all.Items.Count; c++)
                {
                    JsonValue co = all.Items[c];
                    var cond = new MedievalEndingCondition
                    {
                        Metric = r.Str(co, "metric"),
                        Op = r.Str(co, "op"),
                        Value = r.Long(co, "value", long.MinValue + 1, long.MaxValue),
                        Axis = -1,
                    };
                    if (r.Error != null) return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, r.Error);
                    if (!MedievalEndingMetrics.IsKnown(cond.Metric))
                        return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, "medieval-endings.json: unknown metric '" + cond.Metric + "'");
                    if (!string.Equals(cond.Op, ">=", StringComparison.Ordinal) && !string.Equals(cond.Op, "<=", StringComparison.Ordinal))
                        return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, "medieval-endings.json: op must be '>=' or '<='");
                    if (string.Equals(cond.Metric, MedievalEndingMetrics.W, StringComparison.Ordinal))
                    {
                        cond.Axis = r.Int(co, "axis", 0, MedievalConstants.AxisCount - 1);
                        if (r.Error != null) return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, r.Error);
                        long absValue = cond.Value < 0 ? -cond.Value : cond.Value;
                        if (absValue >= balance.EndThreshold)
                            return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, "medieval-endings.json: hidden ending " + h.Id + " has a weight threshold >= endThreshold");
                    }
                    h.All[c] = cond;
                }
                hidList.Add(h);
            }

            var ids = new List<int>();
            for (int i = 0; i < refList.Count; i++) ids.Add(refList[i].Id);
            for (int i = 0; i < hidList.Count; i++) ids.Add(hidList[i].Id);
            ids.Sort();
            for (int i = 1; i < ids.Count; i++)
            {
                if (ids[i - 1] == ids[i]) return Result<MedievalEndingTable>.Fail(ErrorCodes.InvalidData, "medieval-endings.json: duplicate id " + ids[i]);
            }
            refList.Sort((a, b) => a.Id.CompareTo(b.Id));
            hidList.Sort((a, b) => a.Id.CompareTo(b.Id));
            return Result<MedievalEndingTable>.Ok(new MedievalEndingTable { References = refList.ToArray(), Hidden = hidList.ToArray() });
        }

        public static Result<MedievalKeyword[]> ParseKeywords(string json)
        {
            var p = JsonParser.Parse(json);
            if (!p.IsOk) return Result<MedievalKeyword[]>.Fail(ErrorCodes.InvalidData, "medieval-keywords.json: " + p.Error.Message);
            var r = new Reader("medieval-keywords.json");
            r.Int(p.Value, "version", 1, 1);
            if (r.Error != null) return Result<MedievalKeyword[]>.Fail(ErrorCodes.InvalidData, r.Error);
            JsonValue arr = r.Arr(p.Value, "keywords");
            if (r.Error != null) return Result<MedievalKeyword[]>.Fail(ErrorCodes.InvalidData, r.Error);
            var list = new List<MedievalKeyword>(arr.Items.Count);
            for (int i = 0; i < arr.Items.Count; i++)
            {
                JsonValue o = arr.Items[i];
                string kw = r.Str(o, "keyword");
                int axis = r.Int(o, "axis", 0, MedievalConstants.AxisCount - 1);
                int delta = r.Int(o, "delta", -1000000, 1000000);
                int prio = r.Int(o, "priority", -1000000, 1000000);
                if (r.Error != null) return Result<MedievalKeyword[]>.Fail(ErrorCodes.InvalidData, r.Error);
                var n = TextNormalizer.Nfkc(kw);
                if (!n.IsOk) return Result<MedievalKeyword[]>.Fail(n.Error);
                if (n.Value.Length == 0) return Result<MedievalKeyword[]>.Fail(ErrorCodes.InvalidData, "medieval-keywords.json: empty keyword at index " + i);
                list.Add(new MedievalKeyword { Keyword = n.Value, Axis = axis, Delta = delta, Priority = prio });
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Keyword, b.Keyword));
            for (int i = 1; i < list.Count; i++)
            {
                if (string.Equals(list[i - 1].Keyword, list[i].Keyword, StringComparison.Ordinal))
                    return Result<MedievalKeyword[]>.Fail(ErrorCodes.InvalidData, "medieval-keywords.json: duplicate keyword '" + list[i].Keyword + "' (after NFKC)");
            }
            return Result<MedievalKeyword[]>.Ok(list.ToArray());
        }

        private static Result<MedievalBalance> ParseBalance(string json)
        {
            var p = JsonParser.Parse(json);
            if (!p.IsOk) return Result<MedievalBalance>.Fail(ErrorCodes.InvalidData, "medieval-balance.json: " + p.Error.Message);
            JsonValue o = p.Value;
            var r = new Reader("medieval-balance.json");
            var b = new MedievalBalance
            {
                Version = r.Int(o, "version", 0, 1000),
                Gamma = r.Int(o, "gamma", 0, 1000),
                DeltaClip = r.Int(o, "deltaClip", 0, 1000),
                EndThreshold = r.Int(o, "endThreshold", 1, MedievalConstants.WeightMax),
                TurnLimit = r.Int(o, "turnLimit", 1, 100),
                LawLimit = r.Int(o, "lawLimit", 0, 100000),
                LawRearm = r.Int(o, "lawRearm", 1, 100000),
                ZoneRateLimit = r.Int(o, "zoneRateLimit", 0, 1000),
                InitialTreasury = r.Int(o, "initialTreasury", 0, int.MaxValue),
                FiscalAxis = r.Int(o, "fiscalAxis", 0, MedievalConstants.AxisCount - 1),
                TaxWeight = r.Int(o, "taxWeight", 0, 100000),
                TaxRateMax = r.Int(o, "taxRateMax", 0, 1000),
                UpkeepBase = r.Int(o, "upkeepBase", 0, 100000000),
                UpkeepPerBuilding = r.Int(o, "upkeepPerBuilding", 0, 100000000),
                UpkeepWeight = r.Int(o, "upkeepWeight", 0, 100000),
                InspectionRequiredThreshold = r.Int(o, "inspectionRequiredThreshold", -1000, 1000),
                InspectionAgingMul = r.Int(o, "inspectionAgingMul", 0, 1000),
                LandValueAccessWeight = r.Int(o, "landValueAccessWeight", 0, 100000),
                LandValueWaterWeight = r.Int(o, "landValueWaterWeight", 0, 100000),
                LandValueUseWeight = r.Int(o, "landValueUseWeight", 0, 100000),
                LandValuePollutionWeight = r.Int(o, "landValuePollutionWeight", 0, 100000),
                LandValueAppealWeight = r.Int(o, "landValueAppealWeight", 0, 100000),
                LandValueMin = r.Int(o, "landValueMin", 0, int.MaxValue),
                LandValueMax = r.Int(o, "landValueMax", 0, int.MaxValue),
                PopulationGrowthRate = r.Int(o, "populationGrowthRate", -1000, 1000),
                PopulationAppealWeight = r.Int(o, "populationAppealWeight", 0, 100000),
                PopulationMin = r.Int(o, "populationMin", 0, int.MaxValue),
                PopulationMax = r.Int(o, "populationMax", 0, int.MaxValue),
                DemandBase = r.Int(o, "demandBase", 0, 1000),
                DemandLandValueWeight = r.Int(o, "demandLandValueWeight", 0, 100000),
                DemandPopulationWeight = r.Int(o, "demandPopulationWeight", 0, 100000),
                DemandPollutionWeight = r.Int(o, "demandPollutionWeight", 0, 100000),
                DemandMin = r.Int(o, "demandMin", 0, 1000),
                DemandMax = r.Int(o, "demandMax", 0, 1000),
                ConstructionDemandThreshold = r.Int(o, "constructionDemandThreshold", 0, 1000),
                ConstructionLandValueThreshold = r.Int(o, "constructionLandValueThreshold", 0, int.MaxValue),
                ConstructionPerTurn = r.Int(o, "constructionPerTurn", 0, 100000),
                ConversionDemandThreshold = r.Int(o, "conversionDemandThreshold", 0, 1000),
                ConversionLandValueThreshold = r.Int(o, "conversionLandValueThreshold", 0, int.MaxValue),
                ConversionsPerTurn = r.Int(o, "conversionsPerTurn", 0, 100000),
                BuildingCost = r.Int(o, "buildingCost", 0, int.MaxValue),
                RoadCapacityBase = r.Int(o, "roadCapacityBase", 0, 1000000000),
                RoadCapacityLandWeight = r.Int(o, "roadCapacityLandWeight", 0, 100000),
                RoadTollBase = r.Int(o, "roadTollBase", 0, 100000000),
                RoadBlockThreshold = r.Int(o, "roadBlockThreshold", 0, 1000),
                RoadRepairThreshold = r.Int(o, "roadRepairThreshold", 0, 1000),
                BridgeCollapseThreshold = r.Int(o, "bridgeCollapseThreshold", 0, 1000),
                RoadDistancePenalty = r.Int(o, "roadDistancePenalty", 0, 100000),
                WaterDemandPerBuilding = r.Int(o, "waterDemandPerBuilding", 0, 100000),
                PopulationPerWaterUnit = r.Int(o, "populationPerWaterUnit", 1, 1000000),
                WellDepletionPerTurn = r.Int(o, "wellDepletionPerTurn", 0, 100000),
                WellRestorePerTurn = r.Int(o, "wellRestorePerTurn", 0, 100000),
                WaterNeglectThreshold = r.Int(o, "waterNeglectThreshold", 0, 1000),
                WaterRestoreThreshold = r.Int(o, "waterRestoreThreshold", 0, 1000),
                PollutionThreshold = r.Int(o, "pollutionThreshold", 0, 1000),
                PollutionPerTurn = r.Int(o, "pollutionPerTurn", 0, 100000),
                PollutionCleanupPerTurn = r.Int(o, "pollutionCleanupPerTurn", 0, 100000),
                WaterQualityAttenuation = r.Int(o, "waterQualityAttenuation", 0, 1000),
                WaterQualityMax = r.Int(o, "waterQualityMax", 0, 100000),
                AgingPerTurn = r.Int(o, "agingPerTurn", 0, 100000),
                WoodAgingMul = r.Int(o, "woodAgingMul", 0, 100000),
                StoneAgingMul = r.Int(o, "stoneAgingMul", 0, 100000),
                BrickAgingMul = r.Int(o, "brickAgingMul", 0, 100000),
                RepairCost = r.Int(o, "repairCost", 0, int.MaxValue),
                RepairThreshold = r.Int(o, "repairThreshold", 0, 1000),
                RepairRestore = r.Int(o, "repairRestore", 0, 1000),
                FireBaseRisk = r.Int(o, "fireBaseRisk", 0, 1000),
                FireConditionRisk = r.Int(o, "fireConditionRisk", 0, 1000),
                WoodFireRisk = r.Int(o, "woodFireRisk", 0, 1000),
                StoneFireRisk = r.Int(o, "stoneFireRisk", 0, 1000),
                BrickFireRisk = r.Int(o, "brickFireRisk", 0, 1000),
                FloodBaseRisk = r.Int(o, "floodBaseRisk", 0, 1000),
                FloodWaterRisk = r.Int(o, "floodWaterRisk", 0, 1000),
                FloodLowlandRisk = r.Int(o, "floodLowlandRisk", 0, 1000),
                FireDamage = r.Int(o, "fireDamage", 0, 100000),
                FloodDamage = r.Int(o, "floodDamage", 0, 100000),
                DisasterChanceScale = r.Int(o, "disasterChanceScale", 1, 1000000),
                AppealBase = r.Int(o, "appealBase", 0, 1000),
                AppealWaterWeight = r.Int(o, "appealWaterWeight", 0, 100000),
                AppealPollutionWeight = r.Int(o, "appealPollutionWeight", 0, 100000),
                AppealLandValueWeight = r.Int(o, "appealLandValueWeight", 0, 100000),
                LoopholePenaltyPerExcess = r.Int(o, "loopholePenaltyPerExcess", 0, 100000),
                LoopholePenaltyMax = r.Int(o, "loopholePenaltyMax", 0, 1000),
            };
            if (r.Error != null) return Result<MedievalBalance>.Fail(ErrorCodes.InvalidData, r.Error);
            if (b.Version != 1) r.Fail("version must be 1");
            if (b.LandValueMin > b.LandValueMax) r.Fail("landValueMin must not exceed landValueMax");
            if (b.PopulationMin > b.PopulationMax) r.Fail("populationMin must not exceed populationMax");
            if (b.DemandMin > b.DemandMax) r.Fail("demandMin must not exceed demandMax");
            if (r.Error != null) return Result<MedievalBalance>.Fail(ErrorCodes.InvalidData, r.Error);
            return Result<MedievalBalance>.Ok(b);
        }

        private static Result<MedievalDistrictConfig[]> ParseDistricts(string json)
        {
            var p = JsonParser.Parse(json);
            if (!p.IsOk) return Result<MedievalDistrictConfig[]>.Fail(ErrorCodes.InvalidData, "medieval-districts.json: " + p.Error.Message);
            var r = new Reader("medieval-districts.json");
            r.Int(p.Value, "version", 1, 1);
            if (r.Error != null) return Result<MedievalDistrictConfig[]>.Fail(ErrorCodes.InvalidData, r.Error);
            JsonValue arr = r.Arr(p.Value, "districts");
            if (r.Error != null) return Result<MedievalDistrictConfig[]>.Fail(ErrorCodes.InvalidData, r.Error);
            if (arr.Items.Count != MedievalConstants.DistrictCount)
            {
                return Result<MedievalDistrictConfig[]>.Fail(ErrorCodes.InvalidData,
                    "medieval-districts.json: expected " + MedievalConstants.DistrictCount + " districts, got " + arr.Items.Count);
            }
            var list = new List<MedievalDistrictConfig>(arr.Items.Count);
            int totalParcels = 0;
            for (int i = 0; i < arr.Items.Count; i++)
            {
                JsonValue o = arr.Items[i];
                var d = new MedievalDistrictConfig
                {
                    Id = r.Str(o, "id"),
                    Name = r.Str(o, "name"),
                    InitialRole = r.Str(o, "initialRole"),
                    PreferredUse = r.Str(o, "preferredUse"),
                    Axis = r.Int(o, "axis", 0, MedievalConstants.AxisCount - 1),
                    ParcelCount = r.Int(o, "parcelCount", 1, MedievalConstants.TotalParcels),
                    BasePopulation = r.Int(o, "basePopulation", 0, int.MaxValue),
                    BaseLandValue = r.Int(o, "baseLandValue", 0, int.MaxValue),
                    BaseTax = r.Int(o, "baseTax", 0, 1000),
                    BaseUpkeep = r.Int(o, "baseUpkeep", 0, int.MaxValue),
                    GrowthBias = r.Int(o, "growthBias", 0, 100000),
                    RoadWeight = r.Int(o, "roadWeight", 0, 1000),
                    WaterWeight = r.Int(o, "waterWeight", 0, 1000),
                    PollutionBias = r.Int(o, "pollutionBias", 0, 1000),
                    WellCount = r.Int(o, "wellCount", 0, 100),
                    WellSupply = r.Int(o, "wellSupply", 0, 100000000),
                    ChannelSupply = r.Int(o, "channelSupply", 0, 100000000),
                    FloodBias = r.Int(o, "floodBias", 0, 1000),
                };
                if (r.Error != null) return Result<MedievalDistrictConfig[]>.Fail(ErrorCodes.InvalidData, r.Error);
                if (string.IsNullOrEmpty(d.Id)) r.Fail("district id must not be empty");
                if (string.IsNullOrEmpty(d.Name)) r.Fail("district name must not be empty");
                if (string.IsNullOrEmpty(d.InitialRole)) r.Fail("district initialRole must not be empty");
                if (string.IsNullOrEmpty(d.PreferredUse)) r.Fail("district preferredUse must not be empty");
                if (d.ParcelCount != MedievalConstants.ParcelsPerDistrict) r.Fail("district " + d.Id + " parcelCount must be " + MedievalConstants.ParcelsPerDistrict);
                totalParcels += d.ParcelCount;
                bool knownName = false;
                for (int a = 0; a < ApprovedNames.Length; a++)
                {
                    if (string.Equals(d.Name, ApprovedNames[a], StringComparison.Ordinal)) knownName = true;
                }
                if (!knownName) r.Fail("unknown district name '" + d.Name + "'");
                bool knownId = false;
                for (int a = 0; a < ApprovedIds.Length; a++)
                {
                    if (string.Equals(d.Id, ApprovedIds[a], StringComparison.Ordinal)) knownId = true;
                }
                if (!knownId) r.Fail("unknown district id '" + d.Id + "'");
                for (int j = 0; j < list.Count; j++)
                {
                    if (string.Equals(list[j].Id, d.Id, StringComparison.Ordinal)) r.Fail("duplicate district id '" + d.Id + "'");
                    if (string.Equals(list[j].Name, d.Name, StringComparison.Ordinal)) r.Fail("duplicate district name '" + d.Name + "'");
                }
                JsonValue templates = r.Arr(o, "buildingTemplates");
                if (templates != null)
                {
                    if (templates.Items.Count == 0) r.Fail("district " + d.Id + " has no buildingTemplates");
                    for (int t = 0; t < templates.Items.Count; t++)
                    {
                        JsonValue to = templates.Items[t];
                        var tpl = new MedievalBuildingTemplate
                        {
                            Type = r.Str(to, "type"),
                            Material = r.Str(to, "material"),
                            Use = r.Str(to, "use"),
                        };
                        if (r.Error != null) return Result<MedievalDistrictConfig[]>.Fail(ErrorCodes.InvalidData, r.Error);
                        if (string.IsNullOrEmpty(tpl.Type) || string.IsNullOrEmpty(tpl.Material) || string.IsNullOrEmpty(tpl.Use)) r.Fail("building template fields must not be empty");
                        for (int k = 0; k < d.BuildingTemplates.Count; k++)
                        {
                            if (string.Equals(d.BuildingTemplates[k].Type, tpl.Type, StringComparison.Ordinal)) r.Fail("duplicate building template type '" + tpl.Type + "' in " + d.Id);
                        }
                        d.BuildingTemplates.Add(tpl);
                    }
                }
                if (r.Error != null) return Result<MedievalDistrictConfig[]>.Fail(ErrorCodes.InvalidData, r.Error);
                list.Add(d);
            }
            if (totalParcels != MedievalConstants.TotalParcels) r.Fail("total parcelCount must be " + MedievalConstants.TotalParcels);
            for (int a = 0; a < ApprovedNames.Length; a++)
            {
                bool found = false;
                for (int i = 0; i < list.Count; i++)
                {
                    if (string.Equals(list[i].Name, ApprovedNames[a], StringComparison.Ordinal)) found = true;
                }
                if (!found) r.Fail("missing approved district '" + ApprovedNames[a] + "'");
            }
            if (r.Error != null) return Result<MedievalDistrictConfig[]>.Fail(ErrorCodes.InvalidData, r.Error);
            return Result<MedievalDistrictConfig[]>.Ok(list.ToArray());
        }

        private sealed class Reader
        {
            private readonly string _file;
            public string Error;

            public Reader(string file)
            {
                _file = file;
            }

            public void Fail(string message)
            {
                if (Error == null) Error = _file + ": " + message;
            }

            public long Long(JsonValue obj, string key, long min, long max)
            {
                if (Error != null) return 0;
                JsonValue v = obj == null ? null : obj.Get(key);
                if (v == null || v.Kind != JsonKind.Integer)
                {
                    Fail("missing or non-integer field '" + key + "'");
                    return 0;
                }
                if (v.IntValue < min || v.IntValue > max)
                {
                    Fail("field '" + key + "' out of range");
                    return 0;
                }
                return v.IntValue;
            }

            public int Int(JsonValue obj, string key, int min, int max)
            {
                return (int)Long(obj, key, min, max);
            }

            public string Str(JsonValue obj, string key)
            {
                if (Error != null) return null;
                JsonValue v = obj == null ? null : obj.Get(key);
                if (v == null || v.Kind != JsonKind.String)
                {
                    Fail("missing or non-string field '" + key + "'");
                    return null;
                }
                return v.StringValue;
            }

            public JsonValue Arr(JsonValue obj, string key)
            {
                if (Error != null) return null;
                JsonValue v = obj == null ? null : obj.Get(key);
                if (v == null || v.Kind != JsonKind.Array)
                {
                    Fail("missing or non-array field '" + key + "'");
                    return null;
                }
                return v;
            }
        }
    }
}
