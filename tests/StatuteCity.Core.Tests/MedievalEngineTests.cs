using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using StatuteCity.Core;
using Xunit;

namespace StatuteCity.Core.Tests
{
    public class MedievalEngineTests
    {
        private static string Hash(MedievalState s)
        {
            return StateSerializer.Sha256Hex(MedievalStateSerializer.ToCanonicalJson(s));
        }

        private static JsonValue ReadGolden(string name)
        {
            var p = JsonParser.Parse(TestSupport.MedievalGolden(name));
            Assert.True(p.IsOk, p.IsOk ? "" : p.Error.ToString());
            return p.Value;
        }

        private static int Int(JsonValue o, string key)
        {
            return (int)o.Get(key).IntValue;
        }

        private static string Str(JsonValue o, string key)
        {
            return o.Get(key).StringValue;
        }

        private static bool Bool(JsonValue o, string key)
        {
            return o.Get(key).BoolValue;
        }

        private static List<string> StringList(JsonValue arr)
        {
            var list = new List<string>();
            for (int i = 0; i < arr.Items.Count; i++) list.Add(arr.Items[i].StringValue);
            return list;
        }

        [Fact]
        public void TwentyTurns_MatchFixedTestGolden()
        {
            MedievalCoreData data = TestSupport.LoadMedievalData();
            JsonValue summary = ReadGolden("medieval-20turn-summary.json");
            Assert.Equal(1, Int(summary, "version"));
            Assert.Equal(4242, Int(summary, "seed"));
            Assert.Equal(20, summary.Get("turns").Items.Count);
            const string ExpectedFinalHash = "fbd3fc37ac9a382ee98b5ee433bf78e9383592d37c432ff0eb0a1e32b51f3b1e";
            string finalGolden = TestSupport.MedievalGolden("medieval-20turn-final.json");
            string finalHash = StateSerializer.Sha256Hex(finalGolden);
            Assert.Equal(ExpectedFinalHash, finalHash);

            MedievalEngine engine = new MedievalEngine(data);
            var reset = engine.Reset(4242);
            Assert.True(reset.IsOk);
            MedievalState state = reset.Value;
            string initialHash = Hash(state);
            Assert.Equal(Str(summary, "initialHash"), initialHash);
            // The initial board is the A4 canonical golden state.
            string seedGolden = TestSupport.MedievalGolden("medieval-city-seed4242.json");
            var seedParsed = MedievalStateSerializer.FromJson(seedGolden);
            Assert.True(seedParsed.IsOk);
            Assert.Equal(initialHash, Hash(seedParsed.Value));

            string[] texts = TestSupport.MedievalScenarioTexts();
            Assert.Equal(20, texts.Length);
            JsonValue scenario = summary.Get("scenario");
            Assert.Equal(20, scenario.Items.Count);
            for (int i = 0; i < texts.Length; i++) Assert.Equal(texts[i], scenario.Items[i].StringValue);

            bool sawRoadBlockade = false;
            bool sawWaterPollution = false;
            bool sawFire = false;
            bool sawFlood = false;
            bool sawConstruction = false;
            bool sawRepair = false;

            for (int t = 0; t < 20; t++)
            {
                var result = engine.SubmitTurn(state, new[] { texts[t] });
                Assert.True(result.IsOk, result.IsOk ? "" : result.Error.ToString());
                MedievalTurnReport report = result.Value;
                JsonValue expected = summary.Get("turns").Items[t];

                Assert.Equal(t + 1, Int(expected, "turn"));
                Assert.Equal(t + 1, report.Turn);
                Assert.Equal(Str(expected, "stateHash"), Hash(state));
                JsonValue ew = expected.Get("w");
                Assert.Equal(16, ew.Items.Count);
                for (int a = 0; a < 16; a++) Assert.Equal(ew.Items[a].IntValue, state.W[a]);

                JsonValue ed = expected.Get("districts");
                Assert.Equal(state.Districts.Count, ed.Items.Count);
                for (int i = 0; i < state.Districts.Count; i++)
                {
                    MedievalDistrict d = state.Districts[i];
                    JsonValue j = ed.Items[i];
                    Assert.Equal(d.Id, Str(j, "id"));
                    Assert.Equal(d.Role, Str(j, "role"));
                    Assert.Equal(d.Population, Int(j, "population"));
                    Assert.Equal(d.LandValue, Int(j, "landValue"));
                    Assert.Equal(d.ConstructionDemand, Int(j, "constructionDemand"));
                    Assert.Equal(d.Appeal, Int(j, "appeal"));
                    Assert.Equal(d.TaxRate, Int(j, "taxRate"));
                    Assert.Equal(d.TaxRevenue, Int(j, "taxRevenue"));
                    Assert.Equal(d.UpkeepCost, Int(j, "upkeepCost"));
                    Assert.Equal(d.InspectionRequired, Bool(j, "inspectionRequired"));
                }

                JsonValue eb = expected.Get("buildings");
                Assert.Equal(state.Buildings.Count, Int(eb, "count"));
                long totalCondition = 0;
                int minCondition = state.Buildings.Count == 0 ? 0 : int.MaxValue;
                for (int i = 0; i < state.Buildings.Count; i++)
                {
                    MedievalBuilding b = state.Buildings[i];
                    totalCondition += b.Condition;
                    if (b.Condition < minCondition) minCondition = b.Condition;
                }
                int avgCondition = state.Buildings.Count == 0 ? 0 : (int)(totalCondition / state.Buildings.Count);
                Assert.Equal(totalCondition, eb.Get("totalCondition").IntValue);
                Assert.Equal(minCondition, Int(eb, "minCondition"));
                Assert.Equal(avgCondition, Int(eb, "avgCondition"));
                Assert.Equal(report.ConstructedBuildingIds, StringList(eb.Get("constructed")));
                Assert.Equal(report.ConvertedBuildingIds, StringList(eb.Get("converted")));
                var repairedIds = new List<string>();
                for (int i = 0; i < report.Repairs.Count; i++) repairedIds.Add(report.Repairs[i].BuildingId);
                Assert.Equal(repairedIds, StringList(eb.Get("repaired")));

                JsonValue en = expected.Get("network");
                Assert.Equal(state.Network.TotalRoadCapacity, Int(en, "totalRoadCapacity"));
                Assert.Equal(state.Network.TotalWaterSupply, Int(en, "totalWaterSupply"));
                Assert.Equal(state.Network.TotalWaterPollution, Int(en, "totalWaterPollution"));
                JsonValue end = en.Get("districts");
                Assert.Equal(state.Network.Districts.Count, end.Items.Count);
                for (int i = 0; i < state.Network.Districts.Count; i++)
                {
                    MedievalDistrictNetworkState n = state.Network.Districts[i];
                    JsonValue j = end.Items[i];
                    Assert.Equal(n.DistrictId, Str(j, "id"));
                    Assert.Equal(n.RoadConnected, Bool(j, "roadConnected"));
                    Assert.Equal(n.RoadDistance, Int(j, "roadDistance"));
                    Assert.Equal(n.RoadCapacity, Int(j, "roadCapacity"));
                    Assert.Equal(n.WaterSupply, Int(j, "waterSupply"));
                    Assert.Equal(n.WaterDemand, Int(j, "waterDemand"));
                    Assert.Equal(n.WaterShortage, Int(j, "waterShortage"));
                    Assert.Equal(n.WaterPollution, Int(j, "waterPollution"));
                    Assert.Equal(n.WaterQuality, Int(j, "waterQuality"));
                }

                JsonValue es = expected.Get("state");
                var blocked = new List<string>();
                var collapsed = new List<string>();
                for (int i = 0; i < state.Roads.Count; i++)
                {
                    if (state.Roads[i].Blocked) blocked.Add(state.Roads[i].Id);
                    if (state.Roads[i].IsBridge && !state.Roads[i].BridgeIntact) collapsed.Add(state.Roads[i].Id);
                }
                blocked.Sort(StringComparer.Ordinal);
                collapsed.Sort(StringComparer.Ordinal);
                Assert.Equal(blocked, StringList(es.Get("blockedRoads")));
                Assert.Equal(collapsed, StringList(es.Get("collapsedBridges")));
                if (blocked.Count > 0) sawRoadBlockade = true;

                var polluted = new List<string>();
                var nodeIds = new List<string>();
                for (int i = 0; i < state.WaterNodes.Count; i++)
                {
                    MedievalWaterNode n = state.WaterNodes[i];
                    nodeIds.Add(n.Id);
                    if (n.Pollution > 0) polluted.Add(n.Id);
                }
                polluted.Sort(StringComparer.Ordinal);
                nodeIds.Sort(StringComparer.Ordinal);
                Assert.Equal(polluted, StringList(es.Get("pollutedWaterNodes")));
                if (polluted.Count > 0) sawWaterPollution = true;
                JsonValue enodes = es.Get("waterNodes");
                Assert.Equal(nodeIds.Count, enodes.Items.Count);
                for (int i = 0; i < nodeIds.Count; i++)
                {
                    MedievalWaterNode n = state.FindWaterNode(nodeIds[i]);
                    JsonValue j = enodes.Items[i];
                    Assert.Equal(n.Id, Str(j, "id"));
                    Assert.Equal(n.Kind, Str(j, "kind"));
                    Assert.Equal(n.Supply, Int(j, "supply"));
                    Assert.Equal(n.WaterAmount, Int(j, "waterAmount"));
                    Assert.Equal(n.PollutionSource, Int(j, "pollutionSource"));
                    Assert.Equal(n.Pollution, Int(j, "pollution"));
                    Assert.Equal(n.Quality, Int(j, "quality"));
                }

                JsonValue ecauses = es.Get("causes");
                Assert.Equal(report.Causes.Count, ecauses.Items.Count);
                for (int i = 0; i < report.Causes.Count; i++)
                {
                    MedievalCausalRecord c = report.Causes[i];
                    JsonValue j = ecauses.Items[i];
                    Assert.Equal(c.Kind, Str(j, "kind"));
                    Assert.Equal(c.Cause, Str(j, "cause"));
                    Assert.Equal(c.Outcome, Str(j, "outcome"));
                    Assert.Equal(c.Axis, Int(j, "axis"));
                    Assert.Equal(c.Value, Int(j, "value"));
                }

                JsonValue edis = es.Get("disasters");
                Assert.Equal(report.Disasters.Count, edis.Items.Count);
                for (int i = 0; i < report.Disasters.Count; i++)
                {
                    MedievalDisasterRecord d = report.Disasters[i];
                    JsonValue j = edis.Items[i];
                    Assert.Equal(d.Kind, Str(j, "kind"));
                    Assert.Equal(d.DistrictId, Str(j, "districtId"));
                    Assert.Equal(d.BuildingId, Str(j, "buildingId"));
                    Assert.Equal(d.Risk, Int(j, "risk"));
                    Assert.Equal(d.Roll, Int(j, "roll"));
                    Assert.Equal(d.Damage, Int(j, "damage"));
                    Assert.Equal(d.Destroyed, Bool(j, "destroyed"));
                    if (d.Kind == "fire") sawFire = true;
                    if (d.Kind == "flood") sawFlood = true;
                }

                JsonValue erep = es.Get("repairs");
                Assert.Equal(report.Repairs.Count, erep.Items.Count);
                for (int i = 0; i < report.Repairs.Count; i++)
                {
                    MedievalRepairRecord r = report.Repairs[i];
                    JsonValue j = erep.Items[i];
                    Assert.Equal(r.BuildingId, Str(j, "buildingId"));
                    Assert.Equal(r.DistrictId, Str(j, "districtId"));
                    Assert.Equal(r.Cost, Int(j, "cost"));
                    Assert.Equal(r.RestoredTo, Int(j, "restoredTo"));
                    sawRepair = true;
                }

                JsonValue eloop = es.Get("loopholes");
                Assert.Equal(report.Loopholes.Count, eloop.Items.Count);
                for (int i = 0; i < report.Loopholes.Count; i++)
                {
                    MedievalLoopholeEvent l = report.Loopholes[i];
                    JsonValue j = eloop.Items[i];
                    Assert.Equal(l.Ordinal, Int(j, "ordinal"));
                    Assert.Equal(l.ValidCount, Int(j, "validCount"));
                    Assert.Equal(l.Excess, Int(j, "excess"));
                    Assert.Equal(l.RepresentativeAxis, Int(j, "representativeAxis"));
                    Assert.Equal(l.PenaltyRate, Int(j, "penaltyRate"));
                }

                Assert.Equal(state.RunEnded, Bool(expected, "ended"));
                Assert.Equal(report.RunEnded, Bool(expected, "ended"));
                JsonValue ending = expected.Get("endingId");
                if (state.EndingId.HasValue)
                {
                    Assert.Equal(JsonKind.Integer, ending.Kind);
                    Assert.Equal(state.EndingId.Value, ending.IntValue);
                    Assert.Equal(report.EndingId, state.EndingId);
                }
                else
                {
                    Assert.Equal(JsonKind.Null, ending.Kind);
                }
                if (report.ConstructedBuildingIds.Count > 0) sawConstruction = true;
            }

            Assert.True(sawRoadBlockade, "20-turn scenario must include a road blockade");
            Assert.True(sawWaterPollution, "20-turn scenario must include water pollution");
            Assert.True(sawFire, "20-turn scenario must include a fire");
            Assert.True(sawFlood, "20-turn scenario must include a flood");
            Assert.True(sawConstruction, "20-turn scenario must include new construction");
            Assert.True(sawRepair, "20-turn scenario must include a repair");
            Assert.True(state.RunEnded);
            Assert.Equal(20, state.Turn);
            Assert.True(state.EndingId.HasValue);
            Assert.Equal(Int(summary, "endingId"), state.EndingId.Value);
            Assert.Equal(Str(summary, "finalHash"), Hash(state));
            Assert.Equal(finalHash, Str(summary, "finalHash"));
            Assert.Equal(ExpectedFinalHash, Hash(state));
            Assert.Equal(MedievalStateSerializer.ToCanonicalJson(state), finalGolden);
        }

        [Fact]
        public void LegacySuiteAndLegacyBatchHashes_RemainGreen()
        {
            Assert.Equal("f380450263c5e2950d61fd4e7f62f251bd5934aa7250eaea595e665dd0540e53", StateSerializer.Sha256Hex(TestSupport.ReadData("keywords.json")));
            Assert.Equal("39b30c1dbaa1aee128dbf9402c971012d1ae25285f85cf9d6af6e490b1c78052", StateSerializer.Sha256Hex(TestSupport.ReadData("endings.json")));
            Assert.Equal("f9fdbca065e1980a71d09d4541c0c61ff99c723a389511984cc15e7c566060c9", StateSerializer.Sha256Hex(TestSupport.ReadData("balance.json")));

            var expected = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "01-normal.json", "4b81fdab7b77a2488aad876bf62886204001b3191d5383f57d53051f88a8b4f2" },
                { "02-loophole.json", "439080a2d3e8d147591af4a13c94ce131d0a9bac2a408b20e7592e6abf622e42" },
                { "03-hierarchy.json", "ff3b6013d6cd22b7323dedbc0c6b42e929ecbb1f6c7c6a20e98f8b1c8c830d6f" },
                { "04-sunset.json", "1d3c2d9baa9467798ecdb85c56e0c8925c54c9611a3d73a316fa4269016666b7" },
                { "05-ending.json", "cfddf2e18d1a574bd6be045b15efcc5cef926f9b63952c69130b61ac0b0b5050" },
                { "06-reproducible.json", "10fbd22f885c84918b49fb82bf30a1e062a2600cab76cdbd65a843ab522c8f61" },
                { "07-rule-distortion.json", "88c843b20333323c2aaf0ed62c3b81adc70f74e34de84fe575e0414f91b4a0c7" },
                { "08-economic-distortion.json", "11730130792006a9800750108801e96965a257d61fbd6de40bed4cfc90418772" },
            };
            string batchDir = Path.Combine(TestSupport.RepoRoot, "tests", "batch");
            var files = new List<string>();
            string[] all = Directory.GetFiles(batchDir, "*.json");
            for (int i = 0; i < all.Length; i++) files.Add(Path.GetFileName(all[i]));
            files.Sort(StringComparer.Ordinal);
            Assert.Equal(8, files.Count);
            for (int i = 0; i < files.Count; i++)
            {
                Assert.True(expected.ContainsKey(files[i]), "unexpected batch file " + files[i]);
                string text = File.ReadAllText(Path.Combine(batchDir, files[i]), new UTF8Encoding(false));
                var p = JsonParser.Parse(text);
                Assert.True(p.IsOk);
                JsonValue expect = p.Value.Get("expect");
                Assert.Equal(expected[files[i]], Str(expect, "stateHash"));
            }
            // C5 adds medieval scenarios in a separate subdirectory; the legacy top-level eight remain unchanged.
            Assert.True(Directory.Exists(Path.Combine(batchDir, "medieval")), "tests/batch/medieval is added by C5");
            Assert.Equal(8, Directory.GetFiles(batchDir, "*.json").Length);
        }
    }
}
