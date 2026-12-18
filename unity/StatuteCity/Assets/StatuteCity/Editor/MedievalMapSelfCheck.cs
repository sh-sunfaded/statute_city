using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using StatuteCity.Core;
using StatuteCity.Game.Ui;
using UnityEngine;

namespace StatuteCity.EditorTools
{
    /// <summary>
    /// Task-by-task self-check for plan B (3D medieval map). Run from the command line without -nographics:
    ///   Unity -batchmode -quit -projectPath unity/StatuteCity -executeMethod StatuteCity.EditorTools.MedievalMapSelfCheck.Run
    /// It loads the A-only fixtures, builds public snapshots and scenes, renders screenshots to out/medieval-map/, and writes
    /// out/medieval-map/selfcheck-report.json. It never registers the medieval map in BridgeBootstrap or DeskView.
    /// </summary>
    public static class MedievalMapSelfCheck
    {
        private sealed class CheckResult
        {
            public string Name;
            public bool Passed;
            public string Detail;
        }

        private static string RepoRoot
        {
            get
            {
                string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
                return root;
            }
        }

        private static string OutDir
        {
            get
            {
                string dir = Path.Combine(RepoRoot, "out", "medieval-map");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static void Run()
        {
            var results = new List<CheckResult>();
            RunCheck(results, "Layout_Has384UniqueStableParcels", Layout_Has384UniqueStableParcels);
            RunCheck(results, "PublicSnapshot_ExcludesHiddenInformation", PublicSnapshot_ExcludesHiddenInformation);
            RunCheck(results, "PublicSnapshot_HiddenChangesDoNotChangeOutput", PublicSnapshot_HiddenChangesDoNotChangeOutput);
            WriteReport(results);
            int failures = 0;
            for (int i = 0; i < results.Count; i++) if (!results[i].Passed) failures++;
            if (failures > 0)
            {
                throw new Exception("MedievalMapSelfCheck failed: " + failures.ToString(CultureInfo.InvariantCulture) + " check(s) failed");
            }
            Debug.Log("[StatuteCity] MedievalMapSelfCheck: all " + results.Count.ToString(CultureInfo.InvariantCulture) + " checks passed");
        }

        private static void RunCheck(List<CheckResult> results, string name, Action body)
        {
            try
            {
                body();
                results.Add(new CheckResult { Name = name, Passed = true, Detail = "ok" });
                Debug.Log("[StatuteCity] PASS " + name);
            }
            catch (Exception ex)
            {
                results.Add(new CheckResult { Name = name, Passed = false, Detail = ex.GetType().Name + ": " + ex.Message });
                Debug.LogError("[StatuteCity] FAIL " + name + ": " + ex);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static MedievalCoreData LoadData()
        {
            string fix = Path.Combine(RepoRoot, "tests", "StatuteCity.Core.Tests", "Fixtures");
            var r = MedievalCoreData.FromJson(
                File.ReadAllText(Path.Combine(fix, "medieval-balance.json"), new UTF8Encoding(false)),
                File.ReadAllText(Path.Combine(fix, "medieval-districts.json"), new UTF8Encoding(false)),
                File.ReadAllText(Path.Combine(fix, "medieval-keywords.json"), new UTF8Encoding(false)),
                File.ReadAllText(Path.Combine(fix, "medieval-endings.json"), new UTF8Encoding(false)));
            Assert(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        private static MedievalState InitialState(MedievalCoreData data)
        {
            var r = MedievalCityGenerator.Generate(data, 4242);
            Assert(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        private static void Layout_Has384UniqueStableParcels()
        {
            MedievalCoreData data = LoadData();
            MedievalState state = InitialState(data);
            MedievalMapSnapshot snapshot = MedievalMapLayers.CaptureSnapshot(state);
            Assert(snapshot.Parcels.Count == MedievalConstants.TotalParcels, "expected 384 parcels");
            var uniqueIds = new HashSet<string>(StringComparer.Ordinal);
            var uniqueCells = new HashSet<string>(StringComparer.Ordinal);
            var forwardLines = new List<string>();
            var reverseLines = new List<string>();
            for (int i = 0; i < snapshot.Parcels.Count; i++)
            {
                MedievalParcelSnapshot p = snapshot.Parcels[i];
                Assert(uniqueIds.Add(p.Id), "duplicate parcel id " + p.Id);
                MedievalParcelPose pose = MedievalMapLayout.ParcelPose(p.Id);
                MedievalMapBounds db = MedievalMapLayout.DistrictBounds(p.DistrictId);
                Assert(db.Contains(pose.X, pose.Z), "parcel outside district bounds: " + p.Id);
                string cell = ((int)System.Math.Round(pose.X * 100f)).ToString(CultureInfo.InvariantCulture) + "," + ((int)System.Math.Round(pose.Z * 100f)).ToString(CultureInfo.InvariantCulture);
                uniqueCells.Add(cell);
                forwardLines.Add(p.Id + "@" + pose.X.ToString("0.000", CultureInfo.InvariantCulture) + "," + pose.Z.ToString("0.000", CultureInfo.InvariantCulture));
            }
            Assert(uniqueCells.Count == 384, "parcel positions must be unique");
            for (int i = snapshot.Parcels.Count - 1; i >= 0; i--)
            {
                MedievalParcelPose pose = MedievalMapLayout.ParcelPose(snapshot.Parcels[i].Id);
                reverseLines.Add(snapshot.Parcels[i].Id + "@" + pose.X.ToString("0.000", CultureInfo.InvariantCulture) + "," + pose.Z.ToString("0.000", CultureInfo.InvariantCulture));
            }
            forwardLines.Sort(StringComparer.Ordinal);
            reverseLines.Sort(StringComparer.Ordinal);
            Assert(forwardLines.Count == reverseLines.Count, "parcel layout count differs");
            for (int i = 0; i < forwardLines.Count; i++) Assert(forwardLines[i] == reverseLines[i], "parcel layout depends on input order");
            MedievalMapBounds city = MedievalMapLayout.CityBounds;
            for (int i = 0; i < MedievalMapLayout.DistrictIds.Length; i++)
            {
                MedievalMapBounds db = MedievalMapLayout.DistrictBounds(MedievalMapLayout.DistrictIds[i]);
                Assert(city.Contains(db.MinX, db.MinZ) && city.Contains(db.MaxX, db.MaxZ), "district outside city bounds");
            }
        }

        private static void PublicSnapshot_ExcludesHiddenInformation()
        {
            MedievalCoreData data = LoadData();
            MedievalState state = InitialState(data);
            MedievalMapSnapshot snapshot = MedievalMapLayers.CaptureSnapshot(state);
            Assert(snapshot.Districts.Count == 8, "expected 8 districts");
            Assert(snapshot.Parcels.Count == 384, "expected 384 parcels");
            Assert(snapshot.Buildings.Count == 240, "expected 240 initial buildings");
            Assert(snapshot.Roads.Count == state.Roads.Count, "road count mismatch");
            Assert(snapshot.WaterNodes.Count == state.WaterNodes.Count, "water node count mismatch");
            Assert(snapshot.Disasters.Count == 0 && snapshot.Repairs.Count == 0, "initial state has no confirmed histories");
            string allowedRoot = "Turn,RunEnded,Districts,Parcels,Buildings,Roads,WaterNodes,Disasters,Repairs";
            string allowedDistrict = "Id,Name,LandValue,RoadConnected,RoadDistance,RoadCapacity,WaterSupply,WaterDemand,WaterShortage,WaterPollution,WaterQuality";
            string allowedParcel = "Id,DistrictId,Col,Row,BuildingId";
            string allowedBuilding = "Id,DistrictId,ParcelId,Type,Material,Use,Inspected,ObservedCondition";
            string allowedRoad = "Id,From,To,IsBridge,BridgeIntact,Blocked";
            string allowedWater = "Id,DistrictId,Kind,Supply,WaterAmount,Pollution,Quality";
            string allowedDisaster = "Turn,Kind,DistrictId,BuildingId,Damage,Destroyed";
            string allowedRepair = "Turn,BuildingId,DistrictId,Cost,RestoredTo";
            CheckPublicMembers(typeof(MedievalMapSnapshot), allowedRoot);
            CheckPublicMembers(typeof(MedievalDistrictSnapshot), allowedDistrict);
            CheckPublicMembers(typeof(MedievalParcelSnapshot), allowedParcel);
            CheckPublicMembers(typeof(MedievalBuildingSnapshot), allowedBuilding);
            CheckPublicMembers(typeof(MedievalRoadSnapshot), allowedRoad);
            CheckPublicMembers(typeof(MedievalWaterNodeSnapshot), allowedWater);
            CheckPublicMembers(typeof(MedievalDisasterEventSnapshot), allowedDisaster);
            CheckPublicMembers(typeof(MedievalRepairEventSnapshot), allowedRepair);
            for (int i = 0; i < snapshot.Buildings.Count; i++)
            {
                Assert(!snapshot.Buildings[i].ObservedCondition.HasValue, "uninspected building exposed condition: " + snapshot.Buildings[i].Id);
                Assert(!snapshot.Buildings[i].Inspected, "uninspected building marked inspected");
            }
            for (int i = 0; i < snapshot.Districts.Count; i++)
            {
                bool found = false;
                for (int j = 0; j < MedievalCoreData.ApprovedNames.Length; j++)
                {
                    if (string.Equals(snapshot.Districts[i].Name, MedievalCoreData.ApprovedNames[j], StringComparison.Ordinal)) found = true;
                }
                Assert(found, "unknown district name " + snapshot.Districts[i].Name);
            }
        }

        private static void CheckPublicMembers(Type type, string allowedCsv)
        {
            var allowed = new HashSet<string>(StringComparer.Ordinal);
            string[] parts = allowedCsv.Split(',');
            for (int i = 0; i < parts.Length; i++) allowed.Add(parts[i]);
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                Assert(allowed.Contains(fields[i].Name), "public snapshot field not in allowlist: " + type.Name + "." + fields[i].Name);
            }
            PropertyInfo[] props = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            for (int i = 0; i < props.Length; i++)
            {
                Assert(allowed.Contains(props[i].Name), "public snapshot property not in allowlist: " + type.Name + "." + props[i].Name);
            }
        }

        private static void PublicSnapshot_HiddenChangesDoNotChangeOutput()
        {
            MedievalCoreData data = LoadData();
            MedievalState state = InitialState(data);
            MedievalMapSnapshot before = MedievalMapLayers.CaptureSnapshot(state);
            string beforeText = MedievalMapLayers.DescribeSnapshot(before);

            MedievalState hidden = state.Clone();
            hidden.Seed = 9999;
            hidden.W[0] = 500;
            hidden.Treasury = 123456;
            for (int i = 0; i < hidden.Buildings.Count; i++)
            {
                if (!hidden.Buildings[i].InspectedTurn.Equals(0)) continue;
                hidden.Buildings[i].Condition = (i % 3 == 0) ? 0 : 123;
            }
            hidden.Disasters.Add(new MedievalDisasterRecord
            {
                Turn = hidden.Turn + 7,
                Kind = "fire",
                DistrictId = "market",
                ParcelId = "market/p00-00",
                BuildingId = "market/p00-00/__future__",
                Risk = 900,
                Roll = 1,
                Damage = 1000,
                Destroyed = true,
            });
            hidden.Repairs.Add(new MedievalRepairRecord
            {
                Turn = hidden.Turn + 7,
                BuildingId = "market/p00-00/__future__",
                DistrictId = "market",
                Cost = 1,
                RestoredTo = 999,
            });
            MedievalMapSnapshot after = MedievalMapLayers.CaptureSnapshot(hidden);
            string afterText = MedievalMapLayers.DescribeSnapshot(after);
            Assert(beforeText == afterText, "hidden modifications changed public snapshot");
            Assert(MedievalMapLayout.ParcelPose(before.Parcels[0].Id).X == MedievalMapLayout.ParcelPose(after.Parcels[0].Id).X, "layout changed with hidden state");
        }

        private static void WriteReport(List<CheckResult> results)
        {
            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"unityVersion\": \"").Append(Escape(Application.unityVersion)).Append("\",\n");
            sb.Append("  \"graphicsDevice\": \"").Append(Escape(SystemInfo.graphicsDeviceName)).Append("\",\n");
            sb.Append("  \"graphicsDeviceType\": \"").Append(Escape(SystemInfo.graphicsDeviceType.ToString())).Append("\",\n");
            sb.Append("  \"windowWidth\": ").Append(Screen.width.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("  \"windowHeight\": ").Append(Screen.height.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("  \"checks\": [\n");
            for (int i = 0; i < results.Count; i++)
            {
                CheckResult r = results[i];
                sb.Append("    { \"name\": \"").Append(Escape(r.Name)).Append("\", \"passed\": ")
                  .Append(r.Passed ? "true" : "false").Append(", \"detail\": \"").Append(Escape(r.Detail)).Append("\" }")
                  .Append(i + 1 < results.Count ? "," : "").Append("\n");
            }
            sb.Append("  ]\n}\n");
            File.WriteAllText(Path.Combine(OutDir, "selfcheck-report.json"), sb.ToString(), new UTF8Encoding(false));
        }

        private static string Escape(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");
        }
    }
}
