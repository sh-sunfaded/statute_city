using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using StatuteCity.Core;
using StatuteCity.Game;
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
        private static readonly List<KeyValuePair<string, string>> Details = new List<KeyValuePair<string, string>>();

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
            string savedLocale = UiSettings.Locale;
            int savedScale = UiSettings.TextScaleIndex;
            bool savedReduce = UiSettings.ReduceMotion;
            try
            {
                RunCheck(results, "Layout_Has384UniqueStableParcels", Layout_Has384UniqueStableParcels);
                RunCheck(results, "PublicSnapshot_ExcludesHiddenInformation", PublicSnapshot_ExcludesHiddenInformation);
                RunCheck(results, "PublicSnapshot_HiddenChangesDoNotChangeOutput", PublicSnapshot_HiddenChangesDoNotChangeOutput);
                RunCheck(results, "MeshBuilder_CombinesByDistrictAndMaterial", MeshBuilder_CombinesByDistrictAndMaterial);
                RunCheck(results, "InitialAndMaximumMaps_ReportObjectCounts", InitialAndMaximumMaps_ReportObjectCounts);
                RunCheck(results, "CityScreenshot_ContainsApprovedBuildingTypes", CityScreenshot_ContainsApprovedBuildingTypes);
                RunCheck(results, "Camera_ClampsPanZoomAndRotation", Camera_ClampsPanZoomAndRotation);
                RunCheck(results, "DistrictSelection_DoesNotChangeStateHash", DistrictSelection_DoesNotChangeStateHash);
                RunCheck(results, "CityAndDistrictScreenshots_AreDistinct", CityAndDistrictScreenshots_AreDistinct);
                RunCheck(results, "Layers_ShowOnlySelectedInformation", Layers_ShowOnlySelectedInformation);
                RunCheck(results, "RiskLayer_ExcludesUninspectedValues", RiskLayer_ExcludesUninspectedValues);
                RunCheck(results, "HiddenDeteriorationAndFutureDisasters_AreNotVisible", HiddenDeteriorationAndFutureDisasters_AreNotVisible);
                RunCheck(results, "Metrics_ReportInitialAndMaximumScene", Metrics_ReportInitialAndMaximumScene);
                RunCheck(results, "PcScene_Meets60FpsTarget", PcScene_Meets60FpsTarget);
                RunCheck(results, "Strings_HaveMatchingJaAndEnKeys", Strings_HaveMatchingJaAndEnKeys);
                RunCheck(results, "Labels_FitAtAllApprovedTextScales", Labels_FitAtAllApprovedTextScales);
                RunCheck(results, "LegacyMap_RemainsUnchanged", LegacyMap_RemainsUnchanged);
            }
            finally
            {
                UiSettings.Locale = savedLocale;
                UiSettings.TextScaleIndex = savedScale;
                UiSettings.ReduceMotion = savedReduce;
            }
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

        private static void Note(string key, string value)
        {
            Details.Add(new KeyValuePair<string, string>(key, value));
        }

        private static MedievalMapView NewView()
        {
            UiMetrics.UseVirtualScreen(1280, 720, 1f);
            var go = new GameObject("MedievalMapSelfCheckView");
            var view = go.AddComponent<MedievalMapView>();
            view.Initialize();
            return view;
        }

        private static void DestroyView(MedievalMapView view)
        {
            if (view != null) UnityEngine.Object.DestroyImmediate(view.gameObject);
        }

        private static MedievalState BuildMaximumState(MedievalCoreData data, MedievalState initial)
        {
            MedievalState state = initial.Clone();
            for (int i = 0; i < state.Parcels.Count; i++)
            {
                MedievalParcel parcel = state.Parcels[i];
                if (!string.IsNullOrEmpty(parcel.BuildingId)) continue;
                MedievalDistrict district = state.FindDistrict(parcel.DistrictId);
                Assert(district != null && district.BuildingTemplates.Count > 0, "district templates missing for " + parcel.DistrictId);
                uint h = MedievalMapLayout.StableHash(parcel.Id);
                MedievalBuildingTemplate tpl = district.BuildingTemplates[(int)(h % (uint)district.BuildingTemplates.Count)];
                string id = MedievalCityGenerator.BuildingId(district.Id, parcel.Col, parcel.Row, tpl.Type);
                state.Buildings.Add(new MedievalBuilding
                {
                    Id = id,
                    DistrictId = district.Id,
                    ParcelId = parcel.Id,
                    Type = tpl.Type,
                    Material = tpl.Material,
                    Use = tpl.Use,
                    BuiltTurn = 1,
                    Condition = MedievalConstants.ConditionMax,
                    InspectedTurn = 0,
                    LastRepairTurn = 0,
                    RepairCount = 0,
                });
                parcel.BuildingId = id;
            }
            state.Buildings.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            Assert(state.Buildings.Count == MedievalConstants.MaxBuildingCount, "maximum scene must have 384 buildings");
            return state;
        }

        private static void CaptureView(MedievalMapView view, string path, int width, int height)
        {
            Assert(view != null && view.Cameras != null && view.Cameras.Length > 0, "view camera missing");
            Assert(SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null, "no graphics device");
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            var resolved = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            RenderTexture prevActive = RenderTexture.active;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var prevTargets = new RenderTexture[view.Cameras.Length];
            var prevRects = new Rect[view.Cameras.Length];
            try
            {
                for (int i = 0; i < view.Cameras.Length; i++)
                {
                    Camera cam = view.Cameras[i];
                    if (cam == null) continue;
                    prevTargets[i] = cam.targetTexture;
                    prevRects[i] = cam.rect;
                    cam.targetTexture = rt;
                    cam.rect = new Rect(0f, 0f, 1f, 1f);
                    cam.Render();
                }
                Graphics.Blit(rt, resolved);
                RenderTexture.active = resolved;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();
                File.WriteAllBytes(path, png);
            }
            finally
            {
                for (int i = 0; i < view.Cameras.Length; i++)
                {
                    Camera cam = view.Cameras[i];
                    if (cam == null) continue;
                    cam.targetTexture = prevTargets[i];
                    cam.rect = prevRects[i];
                }
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(resolved);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static void ReadPngSize(string path, out int width, out int height)
        {
            byte[] bytes = File.ReadAllBytes(path);
            Assert(bytes.Length > 24, "screenshot is empty: " + path);
            Assert(bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47, "not a PNG: " + path);
            width = (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19];
            height = (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23];
        }

        private static int DistinctColors(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                Assert(tex.LoadImage(bytes), "PNG could not be decoded: " + path);
                Color32[] px = tex.GetPixels32();
                var seen = new HashSet<uint>();
                for (int i = 0; i < px.Length; i += 23)
                {
                    uint key = ((uint)px[i].r << 16) | ((uint)px[i].g << 8) | px[i].b;
                    seen.Add(key);
                }
                return seen.Count;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static void MeshBuilder_CombinesByDistrictAndMaterial()
        {
            MedievalCoreData data = LoadData();
            MedievalState state = InitialState(data);
            MedievalMapSnapshot snapshot = MedievalMapLayers.CaptureSnapshot(state);
            MedievalMapMeshSet set = MedievalMapMeshBuilder.BuildScene(snapshot);
            Assert(set.Districts.Count == 8, "expected 8 district meshes");
            Assert(set.TotalBuildings == snapshot.Buildings.Count, "builder building count mismatch");
            int wallStone = 0, wallWood = 0, wallBrick = 0;
            foreach (MedievalBuildingSnapshot b in snapshot.Buildings)
            {
                if (b.Material == "stone") wallStone++;
                else if (b.Material == "brick") wallBrick++;
                else wallWood++;
            }
            Assert(wallStone > 0 && wallWood > 0 && wallBrick > 0, "fixture should use all three materials");
            for (int i = 0; i < set.Districts.Count; i++)
            {
                MedievalDistrictMesh dm = set.Districts[i];
                int expectedCount = 0;
                for (int j = 0; j < snapshot.Buildings.Count; j++) if (snapshot.Buildings[j].DistrictId == dm.DistrictId) expectedCount++;
                Assert(dm.BuildingCount == expectedCount, "district building count mismatch: " + dm.DistrictId);
                Assert(dm.NearMesh != null && dm.FarMesh != null, "near/far mesh missing: " + dm.DistrictId);
                Assert(dm.NearMesh.subMeshCount == dm.NearGroups.Count, "submesh count must equal material group count");
                Assert(dm.NearGroups.Count >= 2 && dm.NearGroups.Count <= MedievalMapMeshBuilder.MaterialCategoryCount, "unexpected material group count: " + dm.DistrictId);
                Assert(dm.NearTriangleCount > 0 && dm.FarTriangleCount > 0, "empty district mesh: " + dm.DistrictId);
                Assert(dm.FarTriangleCount < dm.NearTriangleCount, "far mesh must be simpler: " + dm.DistrictId);
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int g = 0; g < dm.NearGroups.Count; g++)
                {
                    MedievalMeshGroupInfo info = dm.NearGroups[g];
                    Assert(seen.Add(info.Material), "duplicate material group " + info.Material + " in " + dm.DistrictId);
                    Assert(info.TriangleCount > 0 && info.VertexCount > 0, "empty material group " + info.Material);
                }
                Assert(NearMaterialGroupsContainWall(dm.NearGroups, dm.DistrictId, snapshot), "wall material group missing");
            }
            MedievalMapMeshSet set2 = MedievalMapMeshBuilder.BuildScene(snapshot);
            Assert(set2.TotalNearTriangles == set.TotalNearTriangles && set2.TotalFarTriangles == set.TotalFarTriangles, "mesh builder not deterministic");
            Assert(set.WellCount == CountWells(snapshot), "well count mismatch");
            Assert(set.BridgeCount > 0, "expected at least one bridge");
            Assert(set.CartCount > 0, "expected at least one cart");
        }

        private static bool NearMaterialGroupsContainWall(List<MedievalMeshGroupInfo> groups, string districtId, MedievalMapSnapshot snapshot)
        {
            var expected = new HashSet<string>(StringComparer.Ordinal);
            expected.Add("roof");
            for (int i = 0; i < snapshot.Buildings.Count; i++)
            {
                MedievalBuildingSnapshot b = snapshot.Buildings[i];
                if (b.DistrictId != districtId) continue;
                expected.Add(b.Material == "stone" ? "stone" : b.Material == "brick" ? "brick" : "wood");
            }
            for (int i = 0; i < snapshot.WaterNodes.Count; i++)
            {
                if (snapshot.WaterNodes[i].DistrictId == districtId && snapshot.WaterNodes[i].Kind == "well")
                {
                    expected.Add("stone");
                    expected.Add("wood");
                }
            }
            for (int i = 0; i < groups.Count; i++) expected.Remove(groups[i].Material);
            return expected.Count == 0;
        }

        private static int CountWells(MedievalMapSnapshot snapshot)
        {
            int n = 0;
            for (int i = 0; i < snapshot.WaterNodes.Count; i++) if (snapshot.WaterNodes[i].Kind == "well") n++;
            return n;
        }

        private static void InitialAndMaximumMaps_ReportObjectCounts()
        {
            MedievalCoreData data = LoadData();
            MedievalState initial = InitialState(data);
            MedievalState maximum = BuildMaximumState(data, initial);
            MedievalMapSnapshot initialSnap = MedievalMapLayers.CaptureSnapshot(initial);
            MedievalMapSnapshot maxSnap = MedievalMapLayers.CaptureSnapshot(maximum);
            MedievalMapView view = NewView();
            try
            {
                view.ShowSnapshot(initialSnap);
                MedievalMapViewStats a = view.GetStats();
                Assert(a.BuildingGameObjects == 0, "initial scene must not create per-building GameObjects");
                Assert(a.NearDistrictMeshes == 8 && a.FarDistrictMeshes == 8, "expected 8 near and 8 far district meshes");
                Assert(a.BuildingCount == 240, "initial building count mismatch");
                Assert(a.NearTriangles > 0 && a.FarTriangles > 0 && a.FarTriangles < a.NearTriangles, "far simplification missing");
                Note("b2.initial", "gameObjects=" + a.TotalGameObjects + ";renderers=" + a.RendererCount + ";activeRenderers=" + a.ActiveRendererCount
                    + ";buildings=" + a.BuildingCount + ";buildingGameObjects=" + a.BuildingGameObjects + ";vertices=" + a.TotalVertices
                    + ";triangles=" + a.TotalTriangles + ";nearTriangles=" + a.NearTriangles + ";farTriangles=" + a.FarTriangles);

                view.ShowSnapshot(maxSnap);
                MedievalMapViewStats b = view.GetStats();
                Assert(b.BuildingGameObjects == 0, "maximum scene must not create per-building GameObjects");
                Assert(b.NearDistrictMeshes == 8 && b.FarDistrictMeshes == 8, "expected 8 near and 8 far district meshes");
                Assert(b.BuildingCount == 384, "maximum building count mismatch");
                Assert(b.TotalGameObjects == a.TotalGameObjects, "object count must not grow with building count");
                Assert(b.NearTriangles > a.NearTriangles, "maximum scene should have more near geometry");
                Note("b2.maximum", "gameObjects=" + b.TotalGameObjects + ";renderers=" + b.RendererCount + ";activeRenderers=" + b.ActiveRendererCount
                    + ";buildings=" + b.BuildingCount + ";buildingGameObjects=" + b.BuildingGameObjects + ";vertices=" + b.TotalVertices
                    + ";triangles=" + b.TotalTriangles + ";nearTriangles=" + b.NearTriangles + ";farTriangles=" + b.FarTriangles);
            }
            finally
            {
                DestroyView(view);
            }
        }

        private static void CityScreenshot_ContainsApprovedBuildingTypes()
        {
            List<MedievalMapTypeMapping> mappings = MedievalMapMeshBuilder.TypeMappings();
            Assert(mappings.Count == 30, "expected 30 approved building type mappings");
            var mapped = new HashSet<string>(StringComparer.Ordinal);
            var families = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < mappings.Count; i++)
            {
                Assert(mapped.Add(mappings[i].Type), "duplicate building type mapping " + mappings[i].Type);
                Assert(!string.IsNullOrEmpty(mappings[i].Family), "empty family for " + mappings[i].Type);
                families.Add(mappings[i].Family);
            }
            for (int i = 0; i < MedievalMapMeshBuilder.ApprovedTypes.Length; i++)
            {
                Assert(mapped.Contains(MedievalMapMeshBuilder.ApprovedTypes[i]), "missing approved building type " + MedievalMapMeshBuilder.ApprovedTypes[i]);
            }
            MedievalCoreData data = LoadData();
            MedievalState state = InitialState(data);
            MedievalMapSnapshot snapshot = MedievalMapLayers.CaptureSnapshot(state);
            var presentTypes = new HashSet<string>(StringComparer.Ordinal);
            var presentFamilies = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < snapshot.Buildings.Count; i++)
            {
                presentTypes.Add(snapshot.Buildings[i].Type);
                presentFamilies.Add(MedievalMapMeshBuilder.VisualFamilyOf(snapshot.Buildings[i].Type));
            }
            Assert(presentTypes.Count == 30, "initial city must contain all 30 approved types, found " + presentTypes.Count);
            Assert(families.Count == MedievalMapMeshBuilder.ApprovedFamilyNames.Length, "family count mismatch");
            for (int i = 0; i < MedievalMapMeshBuilder.ApprovedFamilyNames.Length; i++)
            {
                Assert(presentFamilies.Contains(MedievalMapMeshBuilder.ApprovedFamilyNames[i]), "family not present in city: " + MedievalMapMeshBuilder.ApprovedFamilyNames[i]);
            }
            MedievalMapView view = NewView();
            try
            {
                view.ShowSnapshot(snapshot);
                string path = Path.Combine(OutDir, "city_initial_ja.png");
                CaptureView(view, path, 1280, 720);
                int width, height;
                ReadPngSize(path, out width, out height);
                Assert(width == 1280 && height == 720, "city screenshot size mismatch");
                long bytes = new FileInfo(path).Length;
                Assert(bytes > 10000, "city screenshot looks empty: " + bytes);
                int colors = DistinctColors(path);
                Assert(colors >= 12, "city screenshot has too few colours: " + colors);
                Note("b2.screenshot", path + ";bytes=" + bytes + ";coloursSampled=" + colors);
                var sb = new StringBuilder();
                sb.Append("{\n  \"types\": [\n");
                for (int i = 0; i < mappings.Count; i++)
                {
                    sb.Append("    { \"type\": \"").Append(mappings[i].Type).Append("\", \"family\": \"").Append(mappings[i].Family)
                      .Append("\", \"note\": \"").Append(Escape(MedievalMapMeshBuilder.VisualNoteOf(mappings[i].Type))).Append("\" }")
                      .Append(i + 1 < mappings.Count ? "," : "").Append("\n");
                }
                sb.Append("  ]\n}\n");
                File.WriteAllText(Path.Combine(OutDir, "building-types.json"), sb.ToString(), new UTF8Encoding(false));
            }
            finally
            {
                DestroyView(view);
            }
        }

        private static void Camera_ClampsPanZoomAndRotation()
        {
            MedievalCoreData data = LoadData();
            MedievalState state = InitialState(data);
            MedievalMapSnapshot snapshot = MedievalMapLayers.CaptureSnapshot(state);
            MedievalMapView view = NewView();
            try
            {
                view.ShowSnapshot(snapshot);
                view.ShowCity();
                MedievalMapCamera cam = view.MapCamera;
                Assert(!cam.IsDistrictView, "expected city view");
                Assert(cam.OrthographicSize == MedievalMapLayout.CityOrthoSize, "city ortho size mismatch");
                Assert(cam.YawDeg == MedievalMapLayout.CityYawDeg && cam.PitchDeg == MedievalMapLayout.CityPitchDeg, "city rotation mismatch");
                Assert(view.Camera.orthographic && view.Camera.orthographicSize == cam.OrthographicSize, "camera not synced");

                view.Pan(100000f, -100000f);
                MedievalMapBounds cb = MedievalMapLayout.CityBounds;
                Assert(cam.FocusX >= cb.MinX && cam.FocusX <= cb.MaxX && cam.FocusZ >= cb.MinZ && cam.FocusZ <= cb.MaxZ, "pan escaped city bounds");
                view.Pan(-200000f, 200000f);
                Assert(cam.FocusX >= cb.MinX && cam.FocusX <= cb.MaxX && cam.FocusZ >= cb.MinZ && cam.FocusZ <= cb.MaxZ, "pan escaped city bounds (negative)");
                view.Zoom(-100000f);
                Assert(cam.OrthographicSize == MedievalMapCamera.MinOrthoSize && view.Camera.orthographicSize == MedievalMapCamera.MinOrthoSize, "zoom in clamp failed");
                view.Zoom(100000f);
                Assert(cam.OrthographicSize == MedievalMapCamera.MaxOrthoSize, "zoom out clamp failed");
                view.Rotate(10000f, 10000f);
                Assert(cam.YawDeg == MedievalMapCamera.MaxYawDeg && cam.PitchDeg == MedievalMapCamera.MaxPitchDeg, "rotation max clamp failed");
                view.Rotate(-20000f, -20000f);
                Assert(cam.YawDeg == MedievalMapCamera.MinYawDeg && cam.PitchDeg == MedievalMapCamera.MinPitchDeg, "rotation min clamp failed");

                Assert(view.SelectDistrict("market"), "select district failed");
                Assert(cam.IsDistrictView && cam.SelectedDistrictId == "market", "district mode not set");
                MedievalMapBounds db = MedievalMapLayout.DistrictBounds("market");
                Assert(cam.FocusX >= db.MinX && cam.FocusX <= db.MaxX && cam.FocusZ >= db.MinZ && cam.FocusZ <= db.MaxZ, "district focus outside bounds");
                view.Pan(100000f, 100000f);
                Assert(cam.FocusX >= db.MinX && cam.FocusX <= db.MaxX && cam.FocusZ >= db.MinZ && cam.FocusZ <= db.MaxZ, "pan escaped district bounds");
                view.Zoom(-100000f);
                Assert(cam.OrthographicSize >= MedievalMapCamera.MinOrthoSize, "district zoom below min");
                Vector3 pos = view.Camera.transform.position;
                Assert(!float.IsNaN(pos.x) && !float.IsNaN(pos.y) && !float.IsNaN(pos.z), "camera position is invalid");
                view.ShowCity();
                Assert(!cam.IsDistrictView && cam.FocusX == 0f && cam.FocusZ == 0f && cam.OrthographicSize == MedievalMapLayout.CityOrthoSize, "city reset failed");
                Note("b3.camera", "city=" + cb.MinX.ToString("0.##", CultureInfo.InvariantCulture) + ".." + cb.MaxX.ToString("0.##", CultureInfo.InvariantCulture)
                    + " yaw=" + MedievalMapCamera.MinYawDeg.ToString(CultureInfo.InvariantCulture) + ".." + MedievalMapCamera.MaxYawDeg.ToString(CultureInfo.InvariantCulture)
                    + " pitch=" + MedievalMapCamera.MinPitchDeg.ToString(CultureInfo.InvariantCulture) + ".." + MedievalMapCamera.MaxPitchDeg.ToString(CultureInfo.InvariantCulture)
                    + " ortho=" + MedievalMapCamera.MinOrthoSize.ToString(CultureInfo.InvariantCulture) + ".." + MedievalMapCamera.MaxOrthoSize.ToString(CultureInfo.InvariantCulture));
            }
            finally
            {
                DestroyView(view);
            }
        }

        private static void DistrictSelection_DoesNotChangeStateHash()
        {
            MedievalCoreData data = LoadData();
            MedievalState state = InitialState(data);
            string hashBefore = MedievalStateSerializer.Hash(state);
            MedievalMapSnapshot snapshot = MedievalMapLayers.CaptureSnapshot(state);
            string snapBefore = MedievalMapLayers.DescribeSnapshot(snapshot);
            MedievalMapView view = NewView();
            try
            {
                view.ShowSnapshot(snapshot);
                view.ShowCity();
                Assert(view.GetVisibleDistrictLabelIds().Count == 8, "city view should show 8 district labels");
                view.SelectDistrict("riverside");
                Assert(view.GetVisibleDistrictLabelIds().Count == 1, "district view should show only the selected label");
                Assert(view.GetVisibleDistrictLabelIds()[0] == "riverside", "selected label id mismatch");
                view.Pan(95f, -40f);
                view.Zoom(-18f);
                view.Rotate(11f, -6f);
                view.SelectDistrict("castle");
                view.ShowCity();
                view.Pan(-50000f, 50000f);
                string hashAfter = MedievalStateSerializer.Hash(state);
                Assert(hashBefore == hashAfter, "camera operations changed the core state hash");
                Assert(snapBefore == MedievalMapLayers.DescribeSnapshot(view.Snapshot), "camera operations changed the public snapshot");
                Assert(snapBefore == MedievalMapLayers.DescribeSnapshot(snapshot), "camera operations mutated the original snapshot");
                Note("b3.stateHash", hashBefore);
            }
            finally
            {
                DestroyView(view);
            }
        }

        private static int DifferentPixels(string aPath, string bPath)
        {
            var a = new Texture2D(2, 2, TextureFormat.RGB24, false);
            var b = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                a.LoadImage(File.ReadAllBytes(aPath));
                b.LoadImage(File.ReadAllBytes(bPath));
                Assert(a.width == b.width && a.height == b.height, "screenshot sizes differ");
                Color32[] pa = a.GetPixels32();
                Color32[] pb = b.GetPixels32();
                int diff = 0;
                for (int i = 0; i < pa.Length; i++)
                {
                    if (pa[i].r != pb[i].r || pa[i].g != pb[i].g || pa[i].b != pb[i].b) diff++;
                }
                return diff;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(a);
                UnityEngine.Object.DestroyImmediate(b);
            }
        }

        private static void CityAndDistrictScreenshots_AreDistinct()
        {
            MedievalCoreData data = LoadData();
            MedievalState state = InitialState(data);
            MedievalMapSnapshot snapshot = MedievalMapLayers.CaptureSnapshot(state);
            MedievalMapView view = NewView();
            try
            {
                view.ShowSnapshot(snapshot);
                view.ShowCity();
                string cityPath = Path.Combine(OutDir, "city_ja.png");
                CaptureView(view, cityPath, 1280, 720);
                int w, h;
                ReadPngSize(cityPath, out w, out h);
                Assert(w == 1280 && h == 720, "city screenshot size mismatch");
                Assert(new FileInfo(cityPath).Length > 10000, "city screenshot too small");

                Assert(view.SelectDistrict("market"), "market selection failed");
                string districtPath = Path.Combine(OutDir, "district_market_ja.png");
                CaptureView(view, districtPath, 1280, 720);
                ReadPngSize(districtPath, out w, out h);
                Assert(w == 1280 && h == 720, "district screenshot size mismatch");
                Assert(new FileInfo(districtPath).Length > 10000, "district screenshot too small");
                int diff = DifferentPixels(cityPath, districtPath);
                Assert(diff > 5000, "city and district screenshots are not distinct enough: " + diff);
                // extreme camera inputs still keep the map inside the city bounds
                view.ShowCity();
                view.Pan(100000f, -100000f);
                view.Zoom(100000f);
                view.Rotate(10000f, 10000f);
                Assert(view.MapCamera.FocusX >= MedievalMapLayout.CityBounds.MinX && view.MapCamera.FocusX <= MedievalMapLayout.CityBounds.MaxX, "extreme input escaped map");
                Note("b3.screenshots", cityPath + ";" + districtPath + ";diffPixels=" + diff);
            }
            finally
            {
                DestroyView(view);
            }
        }

        private static string DescribeOverlay(MedievalMapOverlay o)
        {
            if (o == null) return "";
            var sb = new StringBuilder();
            sb.Append("L=").Append((int)o.Layer).Append(";K=").Append(o.LegendKey ?? "").Append('\n');
            for (int i = 0; i < o.Markers.Count; i++)
            {
                MedievalOverlayMarker m = o.Markers[i];
                sb.Append(m.Kind).Append('|').Append(m.Id).Append('|').Append(m.DistrictId).Append('|').Append(m.SubKind)
                  .Append('|').Append(m.Shape).Append('|').Append(m.Value.ToString(CultureInfo.InvariantCulture))
                  .Append('|').Append(m.LabelKey ?? "").Append('\n');
            }
            return sb.ToString();
        }

        private static string OverlayKinds(MedievalMapOverlay o)
        {
            var kinds = new List<string>();
            for (int i = 0; i < o.Markers.Count; i++)
            {
                if (!kinds.Contains(o.Markers[i].Kind)) kinds.Add(o.Markers[i].Kind);
            }
            kinds.Sort(StringComparer.Ordinal);
            return string.Join(",", kinds.ToArray());
        }

        private static void Layers_ShowOnlySelectedInformation()
        {
            MedievalCoreData data = LoadData();
            MedievalState state = InitialState(data);
            MedievalMapSnapshot snapshot = MedievalMapLayers.CaptureSnapshot(state);
            string[] expectedKeys =
            {
                "medieval.legend.normal", "medieval.legend.roads", "medieval.legend.water",
                "medieval.legend.landvalue", "medieval.legend.risk",
            };
            string[][] allowedKinds =
            {
                new string[0],
                new[] { "road", "roadDistrict" },
                new[] { "water", "waterDistrict" },
                new[] { "land" },
                new[] { "riskObserved", "riskDisaster", "riskRepair" },
            };
            MedievalMapView view = NewView();
            try
            {
                view.ShowSnapshot(snapshot);
                for (int l = 0; l < 5; l++)
                {
                    MedievalMapLayer layer = (MedievalMapLayer)l;
                    view.SetLayer(layer);
                    MedievalMapOverlay overlay = view.CurrentOverlay;
                    Assert(overlay != null && overlay.Layer == layer, "overlay missing for layer " + layer);
                    Assert(overlay.LegendKey == expectedKeys[l], "wrong legend key for layer " + layer + ": " + overlay.LegendKey);
                    for (int i = 0; i < overlay.Markers.Count; i++)
                    {
                        MedievalOverlayMarker m = overlay.Markers[i];
                        bool ok = false;
                        for (int k = 0; k < allowedKinds[l].Length; k++) if (string.Equals(allowedKinds[l][k], m.Kind, StringComparison.Ordinal)) ok = true;
                        Assert(ok, "layer " + layer + " exposes foreign marker kind " + m.Kind);
                        Assert(!string.IsNullOrEmpty(m.Shape), "marker must have a non-color shape: " + layer + "/" + m.Kind);
                        Assert(!string.IsNullOrEmpty(m.LabelKey), "marker should name a legend key: " + layer + "/" + m.Kind);
                    }
                    if (l != 0 && l != 4) Assert(overlay.Markers.Count > 0, "layer " + layer + " has no markers");
                    if (l == 0) Assert(overlay.Markers.Count == 0, "normal layer must not show information markers");
                    if (l == 3)
                    {
                        int landCount = 0;
                        for (int i = 0; i < overlay.Markers.Count; i++) if (overlay.Markers[i].Kind == "land") landCount++;
                        Assert(landCount == 8, "land value layer must have one marker per district");
                    }
                    string layerPath = Path.Combine(OutDir, "layer_" + layer.ToString().ToLowerInvariant() + ".png");
                    CaptureView(view, layerPath, 1280, 720);
                    Assert(new FileInfo(layerPath).Length > 10000, "layer screenshot too small: " + layer);
                }
                // Markers satisfy the overlay marker allowlist.
                var allowed = new HashSet<string>(StringComparer.Ordinal) { "Kind", "Id", "DistrictId", "SubKind", "Shape", "Value", "LabelKey" };
                FieldInfo[] fields = typeof(MedievalOverlayMarker).GetFields(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < fields.Length; i++) Assert(allowed.Contains(fields[i].Name), "overlay marker field not allowed: " + fields[i].Name);
                Note("b4.layers", "normal=" + view.CurrentOverlay.Markers.Count.ToString(CultureInfo.InvariantCulture));
            }
            finally
            {
                DestroyView(view);
            }
        }

        private static MedievalState StateWithInspectionAndHistory(MedievalCoreData data)
        {
            MedievalState s = InitialState(data);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                if (s.Buildings[i].DistrictId == "market")
                {
                    s.Buildings[i].InspectedTurn = s.Turn;
                    s.Buildings[i].Condition = 640;
                    break;
                }
            }
            s.Disasters.Add(new MedievalDisasterRecord
            {
                Turn = s.Turn, Kind = "fire", DistrictId = "market", ParcelId = "market/p01-00",
                BuildingId = "market/p01-00/tavern", Risk = 777, Roll = 23, Damage = 300, Destroyed = false,
            });
            s.Repairs.Add(new MedievalRepairRecord
            {
                Turn = s.Turn, BuildingId = "market/p01-00/tavern", DistrictId = "market", Cost = 60, RestoredTo = 840,
            });
            return s;
        }

        private static void RiskLayer_ExcludesUninspectedValues()
        {
            MedievalCoreData data = LoadData();
            MedievalState initial = InitialState(data);
            MedievalMapSnapshot snap = MedievalMapLayers.CaptureSnapshot(initial);
            MedievalMapOverlay risk = MedievalMapLayers.BuildOverlay(snap, MedievalMapLayer.Risk);
            Assert(risk.Layer == MedievalMapLayer.Risk, "risk overlay layer mismatch");
            for (int i = 0; i < risk.Markers.Count; i++)
            {
                Assert(risk.Markers[i].Kind != "riskObserved", "uninspected state exposed observed condition markers");
            }
            MedievalState hidden = initial.Clone();
            for (int i = 0; i < hidden.Buildings.Count; i++) hidden.Buildings[i].Condition = 11;
            MedievalMapSnapshot hiddenSnap = MedievalMapLayers.CaptureSnapshot(hidden);
            Assert(DescribeOverlay(risk) == DescribeOverlay(MedievalMapLayers.BuildOverlay(hiddenSnap, MedievalMapLayer.Risk)), "uninspected condition changed risk layer");

            MedievalState inspected = StateWithInspectionAndHistory(data);
            MedievalMapSnapshot insSnap = MedievalMapLayers.CaptureSnapshot(inspected);
            MedievalMapOverlay insRisk = MedievalMapLayers.BuildOverlay(insSnap, MedievalMapLayer.Risk);
            bool sawObserved = false, sawDisaster = false, sawRepair = false;
            for (int i = 0; i < insRisk.Markers.Count; i++)
            {
                MedievalOverlayMarker m = insRisk.Markers[i];
                if (m.Kind == "riskObserved")
                {
                    sawObserved = true;
                    Assert(m.Value == 640, "observed condition marker value should be the public observed condition");
                    Assert(m.SubKind == "observed", "observed marker subkind mismatch");
                }
                if (m.Kind == "riskDisaster") sawDisaster = true;
                if (m.Kind == "riskRepair") sawRepair = true;
            }
            Assert(sawObserved && sawDisaster && sawRepair, "risk layer must show inspected, confirmed disaster and repair information");
            Assert(insRisk.Markers.Count == 3, "risk layer should contain only the inspected building and two confirmed history markers");
            MedievalMapView view = NewView();
            try
            {
                UiSettings.Locale = "ja";
                UiSettings.TextScaleIndex = 0;
                view.ShowSnapshot(insSnap);
                view.SetLayer(MedievalMapLayer.Risk);
                string path = Path.Combine(OutDir, "risk_inspected_ja.png");
                CaptureView(view, path, 1280, 720);
                Assert(new FileInfo(path).Length > 10000, "risk inspected screenshot too small");
                Note("b4.riskScreenshot", path);
            }
            finally
            {
                DestroyView(view);
            }
        }

        private static void HiddenDeteriorationAndFutureDisasters_AreNotVisible()
        {
            MedievalCoreData data = LoadData();
            MedievalState clean = StateWithInspectionAndHistory(data);
            MedievalState hidden = clean.Clone();
            hidden.Seed = 777;
            hidden.W[4] = -600;
            hidden.Treasury = 987654;
            hidden.Disasters[0].Risk = 999;
            hidden.Disasters[0].Roll = 0;
            hidden.Disasters.Add(new MedievalDisasterRecord
            {
                Turn = hidden.Turn + 4, Kind = "flood", DistrictId = "riverside", ParcelId = "riverside/p00-00",
                BuildingId = "riverside/p00-00/dock", Risk = 888, Roll = 2, Damage = 250, Destroyed = false,
            });
            hidden.Repairs.Add(new MedievalRepairRecord
            {
                Turn = hidden.Turn + 4, BuildingId = "riverside/p00-00/dock", DistrictId = "riverside", Cost = 60, RestoredTo = 900,
            });
            for (int i = 0; i < hidden.Buildings.Count; i++)
            {
                if (hidden.Buildings[i].InspectedTurn == 0) hidden.Buildings[i].Condition = 0;
            }
            MedievalMapSnapshot a = MedievalMapLayers.CaptureSnapshot(clean);
            MedievalMapSnapshot b = MedievalMapLayers.CaptureSnapshot(hidden);
            Assert(MedievalMapLayers.DescribeSnapshot(a) == MedievalMapLayers.DescribeSnapshot(b), "hidden values changed public snapshot");
            for (int l = 0; l < 5; l++)
            {
                MedievalMapLayer layer = (MedievalMapLayer)l;
                Assert(DescribeOverlay(MedievalMapLayers.BuildOverlay(a, layer)) == DescribeOverlay(MedievalMapLayers.BuildOverlay(b, layer)), "hidden values changed layer " + layer);
            }
            MedievalMapView view = NewView();
            try
            {
                view.ShowSnapshot(a);
                view.SetLayer(MedievalMapLayer.Risk);
                string textA = TextsOf(view);
                view.ShowSnapshot(b);
                view.SetLayer(MedievalMapLayer.Risk);
                string textB = TextsOf(view);
                Assert(textA == textB, "hidden values changed visible risk labels");
                // also change only the risk layer on a clean view and ensure screenshots/labels stay identical
            }
            finally
            {
                DestroyView(view);
            }
        }

        private static string TextsOf(MedievalMapView view)
        {
            // The scene snapshot text is already compared; include visible UI texts and layers.
            var sb = new StringBuilder();
            List<MedievalMapScreenRect> texts = view.GetVisibleTextRects();
            for (int i = 0; i < texts.Count; i++) sb.Append(texts[i].Id).Append('=').Append(texts[i].Text).Append(';');
            sb.Append("|overlay=").Append(DescribeOverlay(view.CurrentOverlay));
            return sb.ToString();
        }

        private static MedievalMapMetricSample MeasureScene(MedievalMapView view, MedievalMapSnapshot snapshot, string scene)
        {
            UiSettings.Locale = "ja";
            UiSettings.TextScaleIndex = 0;
            view.ShowSnapshot(snapshot);
            view.ShowCity();
            view.SetLayer(MedievalMapLayer.Normal);
            view.RefreshSettings();
            return MedievalMapMetrics.Measure(view, scene, 30, 120, 1280, 720);
        }

        private static void WriteMetricsFile(MedievalMapMetricSample a, MedievalMapMetricSample b)
        {
            var sb = new StringBuilder();
            sb.Append("{\n  \"samples\": [\n");
            AppendMetric(sb, a, true);
            AppendMetric(sb, b, false);
            sb.Append("  ]\n}\n");
            File.WriteAllText(Path.Combine(OutDir, "metrics.json"), sb.ToString(), new UTF8Encoding(false));
        }

        private static void AppendMetric(StringBuilder sb, MedievalMapMetricSample m, bool comma)
        {
            sb.Append("    {\n");
            sb.Append("      \"scene\": \"").Append(Escape(m.Scene)).Append("\",\n");
            sb.Append("      \"buildKind\": \"").Append(Escape(m.BuildKind)).Append("\",\n");
            sb.Append("      \"unityVersion\": \"").Append(Escape(m.UnityVersion)).Append("\",\n");
            sb.Append("      \"graphicsDevice\": \"").Append(Escape(m.GraphicsDevice)).Append("\",\n");
            sb.Append("      \"graphicsDeviceType\": \"").Append(Escape(m.GraphicsDeviceType)).Append("\",\n");
            sb.Append("      \"processorCount\": ").Append(m.ProcessorCount.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"operatingSystem\": \"").Append(Escape(m.OperatingSystem)).Append("\",\n");
            sb.Append("      \"renderWidth\": ").Append(m.RenderWidth.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"renderHeight\": ").Append(m.RenderHeight.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"vsync\": \"").Append(Escape(m.VSync)).Append("\",\n");
            sb.Append("      \"targetFrameRate\": \"").Append(Escape(m.TargetFrameRate)).Append("\",\n");
            sb.Append("      \"warmupFrames\": ").Append(m.WarmupFrames.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"measuredFrames\": ").Append(m.MeasuredFrames.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"cameraMode\": \"").Append(Escape(m.CameraMode)).Append("\",\n");
            sb.Append("      \"layer\": \"").Append(Escape(m.Layer)).Append("\",\n");
            sb.Append("      \"locale\": \"").Append(Escape(m.Locale)).Append("\",\n");
            sb.Append("      \"textScale\": \"").Append(m.TextScale.ToString("0.##", CultureInfo.InvariantCulture)).Append("\",\n");
            sb.Append("      \"totalGameObjects\": ").Append(m.TotalGameObjects.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"buildingGameObjects\": ").Append(m.BuildingGameObjects.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"rendererCount\": ").Append(m.RendererCount.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"activeRendererCount\": ").Append(m.ActiveRendererCount.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"buildingCount\": ").Append(m.BuildingCount.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"nearTriangles\": ").Append(m.NearTriangles.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"farTriangles\": ").Append(m.FarTriangles.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"averageFrameMs\": ").Append(m.AverageFrameMs.ToString("0.0000", CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"minFrameMs\": ").Append(m.MinFrameMs.ToString("0.0000", CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"maxFrameMs\": ").Append(m.MaxFrameMs.ToString("0.0000", CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"p95FrameMs\": ").Append(m.P95FrameMs.ToString("0.0000", CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"fps\": ").Append(m.Fps.ToString("0.00", CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"rawFrameMs\": [");
            for (int i = 0; i < m.RawFrameMs.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(m.RawFrameMs[i].ToString("0.000", CultureInfo.InvariantCulture));
            }
            sb.Append("]\n    }").Append(comma ? "," : "").Append("\n");
        }

        private static void Metrics_ReportInitialAndMaximumScene()
        {
            MedievalCoreData data = LoadData();
            MedievalState initial = InitialState(data);
            MedievalState maximum = BuildMaximumState(data, initial);
            MedievalMapSnapshot initialSnap = MedievalMapLayers.CaptureSnapshot(initial);
            MedievalMapSnapshot maxSnap = MedievalMapLayers.CaptureSnapshot(maximum);
            MedievalMapView view = NewView();
            try
            {
                view.ShowSnapshot(initialSnap);
                view.ShowCity();
                view.SetLayer(MedievalMapLayer.Normal);
                view.RefreshSettings();
                Assert(!view.MapCamera.FarLod, "city view should use near meshes");
                view.Zoom(500f);
                Assert(view.MapCamera.FarLod, "zoomed-out view should use far LOD");
                view.ShowCity();
                Assert(view.SetDistrictVisible("market", false), "district hide failed");
                Assert(!view.IsDistrictVisible("market"), "district did not hide");
                view.SetDistrictVisible("market", true);
                Assert(view.IsDistrictVisible("market"), "district did not restore");

                MedievalMapMetricSample a = MeasureScene(view, initialSnap, "initial-240");
                MedievalMapMetricSample b = MeasureScene(view, maxSnap, "maximum-384");
                Assert(a.BuildingCount == 240 && b.BuildingCount == 384, "metric building counts mismatch");
                Assert(a.BuildingGameObjects == 0 && b.BuildingGameObjects == 0, "building GameObjects must be zero");
                Assert(a.TotalGameObjects == b.TotalGameObjects, "object count changed between initial and maximum");
                Assert(a.FarTriangles < a.NearTriangles && b.FarTriangles < b.NearTriangles, "far meshes must be simpler");
                Assert(a.MeasuredFrames == 120 && b.MeasuredFrames == 120 && a.RawFrameMs.Count == 120 && b.RawFrameMs.Count == 120, "frame samples missing");
                Assert(a.AverageFrameMs > 0.0 && b.AverageFrameMs > 0.0, "frame time not measured");
                Assert(a.RenderWidth == 1280 && a.RenderHeight == 720, "metric render size mismatch");
                Assert(!string.IsNullOrEmpty(a.BuildKind) && a.BuildKind.IndexOf("Editor", StringComparison.Ordinal) >= 0, "build kind must record Editor");
                WriteMetricsFile(a, b);
                Note("b5.initial", "objects=" + a.TotalGameObjects + ";activeRenderers=" + a.ActiveRendererCount + ";avgMs=" + a.AverageFrameMs.ToString("0.000", CultureInfo.InvariantCulture)
                    + ";p95Ms=" + a.P95FrameMs.ToString("0.000", CultureInfo.InvariantCulture) + ";fps=" + a.Fps.ToString("0.0", CultureInfo.InvariantCulture));
                Note("b5.maximum", "objects=" + b.TotalGameObjects + ";activeRenderers=" + b.ActiveRendererCount + ";avgMs=" + b.AverageFrameMs.ToString("0.000", CultureInfo.InvariantCulture)
                    + ";p95Ms=" + b.P95FrameMs.ToString("0.000", CultureInfo.InvariantCulture) + ";fps=" + b.Fps.ToString("0.0", CultureInfo.InvariantCulture));
            }
            finally
            {
                DestroyView(view);
            }
        }

        private static void PcScene_Meets60FpsTarget()
        {
            MedievalCoreData data = LoadData();
            MedievalState initial = InitialState(data);
            MedievalState maximum = BuildMaximumState(data, initial);
            MedievalMapSnapshot initialSnap = MedievalMapLayers.CaptureSnapshot(initial);
            MedievalMapSnapshot maxSnap = MedievalMapLayers.CaptureSnapshot(maximum);
            MedievalMapView view = NewView();
            try
            {
                MedievalMapMetricSample a = MeasureScene(view, initialSnap, "initial-240");
                MedievalMapMetricSample b = MeasureScene(view, maxSnap, "maximum-384");
                Assert(a.Fps >= 60.0, "Editor PC initial scene below 60 fps target: " + a.Fps.ToString("0.0", CultureInfo.InvariantCulture));
                Assert(b.Fps >= 60.0, "Editor PC maximum scene below 60 fps target: " + b.Fps.ToString("0.0", CultureInfo.InvariantCulture));
                Assert(a.AverageFrameMs <= 1000.0 / 60.0, "initial frame time above 16.67 ms");
                Assert(b.AverageFrameMs <= 1000.0 / 60.0, "maximum frame time above 16.67 ms");
                Note("b5.pcTarget", "initialFps=" + a.Fps.ToString("0.0", CultureInfo.InvariantCulture) + ";maximumFps=" + b.Fps.ToString("0.0", CultureInfo.InvariantCulture)
                    + ";mode=" + a.BuildKind + ";backend=" + a.GraphicsDeviceType + ";target=60fps;releaseMeasured=false;mobileMeasured=false");
            }
            finally
            {
                DestroyView(view);
            }
        }

        private static readonly string[] RequiredMapStringKeys =
        {
            "medieval.title",
            "medieval.district.castle", "medieval.district.market", "medieval.district.artisan", "medieval.district.residential",
            "medieval.district.riverside", "medieval.district.temple", "medieval.district.farm", "medieval.district.outer",
            "medieval.view.city",
            "medieval.layer.normal", "medieval.layer.roads", "medieval.layer.water", "medieval.layer.landvalue", "medieval.layer.risk",
            "medieval.camera.zoom_in", "medieval.camera.zoom_out", "medieval.camera.rotate_left", "medieval.camera.rotate_right",
            "medieval.legend.normal", "medieval.legend.roads", "medieval.legend.water", "medieval.legend.landvalue", "medieval.legend.risk",
        };

        private static string FileSha256(string path)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = File.ReadAllBytes(path);
                byte[] hash = sha.ComputeHash(bytes);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        private static string EscapeJsonString(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");
        }

        private static void Strings_HaveMatchingJaAndEnKeys()
        {
            string path = Path.Combine(RepoRoot, "unity", "StatuteCity", "Assets", "StatuteCity", "Resources", "Ui", "strings.json");
            string json = File.ReadAllText(path, new UTF8Encoding(false));
            var parsed = JsonParser.Parse(json);
            Assert(parsed.IsOk, "strings.json parse failed: " + parsed.Error);
            JsonValue locales = parsed.Value.Get("locales");
            Assert(locales != null && locales.Kind == JsonKind.Array, "strings.json has no locales array");
            var maps = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            for (int i = 0; i < locales.Items.Count; i++)
            {
                JsonValue loc = locales.Items[i];
                string code = loc.Get("code").StringValue;
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                JsonValue entries = loc.Get("entries");
                for (int e = 0; e < entries.Items.Count; e++)
                {
                    string key = entries.Items[e].Get("key").StringValue;
                    string value = entries.Items[e].Get("value").StringValue;
                    Assert(!map.ContainsKey(key), "duplicate string key in " + code + ": " + key);
                    map[key] = value;
                }
                maps[code] = map;
            }
            Assert(maps.ContainsKey("en") && maps.ContainsKey("ja"), "strings.json must contain locales en and ja");
            var en = maps["en"];
            var ja = maps["ja"];
            Assert(en.Count == ja.Count, "ja/en key count differs");
            foreach (KeyValuePair<string, string> kv in en) Assert(ja.ContainsKey(kv.Key), "missing ja key: " + kv.Key);
            foreach (KeyValuePair<string, string> kv in ja) Assert(en.ContainsKey(kv.Key), "missing en key: " + kv.Key);
            for (int i = 0; i < RequiredMapStringKeys.Length; i++)
            {
                string key = RequiredMapStringKeys[i];
                Assert(en.ContainsKey(key) && !string.IsNullOrEmpty(en[key]), "missing en map string: " + key);
                Assert(ja.ContainsKey(key) && !string.IsNullOrEmpty(ja[key]), "missing ja map string: " + key);
            }
            string enLegacy = LegacyStringsCanonical(en, "en");
            string jaLegacy = LegacyStringsCanonical(ja, "ja");
            Assert(StateSerializer.Sha256Hex(enLegacy) == "3272ade54935ab7ae7ab438cba6f1580e3ed3f7170393c10e2395cdb9428bb77", "legacy en strings changed");
            Assert(StateSerializer.Sha256Hex(jaLegacy) == "0ca2c1487868a42653b83fcd0bc226420473a8fdf5c78f700944b905a6c440b4", "legacy ja strings changed");
            int enLegacyCount = 0;
            foreach (KeyValuePair<string, string> kv in en) if (!kv.Key.StartsWith("medieval.", StringComparison.Ordinal)) enLegacyCount++;
            Assert(enLegacyCount == 147, "legacy key count changed: " + enLegacyCount);
            Note("b6.strings", "enKeys=" + en.Count + ";jaKeys=" + ja.Count + ";legacyKeys=" + enLegacyCount);
        }

        private static string LegacyStringsCanonical(Dictionary<string, string> map, string code)
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, string> kv in map) if (!kv.Key.StartsWith("medieval.", StringComparison.Ordinal)) keys.Add(kv.Key);
            keys.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder();
            sb.Append(code).Append('|');
            for (int i = 0; i < keys.Count; i++) sb.Append(keys[i]).Append('=').Append(map[keys[i]]).Append('\n');
            return sb.ToString();
        }

        private static void CheckFit(MedievalMapView view, string context)
        {
            Canvas.ForceUpdateCanvases();
            float cw = view.CanvasWidth, ch = view.CanvasHeight;
            MedievalMapScreenRect map = view.MapAreaRect;
            MedievalMapScreenRect top = view.TopPanelRect;
            MedievalMapScreenRect bottom = view.BottomPanelRect;
            Assert(view.CurrentOverlay != null && UiStrings.Has(view.CurrentOverlay.LegendKey), "legend string missing for " + context);
            List<MedievalMapScreenRect> texts = view.GetVisibleTextRects();
            for (int i = 0; i < texts.Count; i++)
            {
                MedievalMapScreenRect t = texts[i];
                Assert(!string.IsNullOrEmpty(t.Text), "empty text: " + context + "/" + t.Id);
                Assert(t.Width > 0f && t.Height > 0f, "zero-size text: " + context + "/" + t.Id);
                Assert(t.X >= -1f && t.Y >= -1f && t.XMax <= cw + 1f && t.YMax <= ch + 1f, "text out of screen: " + context + "/" + t.Id + "=" + t.X + "," + t.Y + "," + t.Width + "," + t.Height);
                for (int j = i + 1; j < texts.Count; j++)
                {
                    Assert(!t.Overlaps(texts[j], 0.5f), "text overlap: " + context + " " + t.Id + " vs " + texts[j].Id);
                }
            }
            List<MedievalMapScreenRect> labels = view.GetVisibleDistrictLabelRects();
            int expectedLabels = view.MapCamera.IsDistrictView ? 1 : 8;
            Assert(labels.Count == expectedLabels, "label count mismatch: " + context + " got " + labels.Count);
            for (int i = 0; i < labels.Count; i++)
            {
                MedievalMapScreenRect l = labels[i];
                Assert(l.X >= map.X - 1f && l.Y >= map.Y - 1f && l.XMax <= map.XMax + 1f && l.YMax <= map.YMax + 1f, "district label outside map area: " + context + "/" + l.Id);
                Assert(!l.Overlaps(top, 0.5f) && !l.Overlaps(bottom, 0.5f), "district label overlaps panel: " + context + "/" + l.Id);
                for (int j = i + 1; j < labels.Count; j++) Assert(!l.Overlaps(labels[j], 0.5f), "district labels overlap: " + context);
            }
            List<MedievalMapScreenRect> controls = view.GetControlRects();
            Assert(controls.Count == 18, "expected 18 map controls, got " + controls.Count + " at " + context);
            for (int i = 0; i < controls.Count; i++)
            {
                MedievalMapScreenRect c = controls[i];
                Assert(c.Width >= 44f && c.Height >= 44f, "control too small: " + context + "/" + c.Id + " " + c.Width + "x" + c.Height);
                Assert(c.X >= bottom.X - 1f && c.Y >= bottom.Y - 1f && c.XMax <= bottom.XMax + 1f && c.YMax <= bottom.YMax + 1f, "control outside panel: " + context + "/" + c.Id);
                Assert(c.X >= -1f && c.Y >= -1f && c.XMax <= cw + 1f && c.YMax <= ch + 1f, "control outside screen: " + context + "/" + c.Id);
                for (int j = i + 1; j < controls.Count; j++) Assert(!c.Overlaps(controls[j], 0.5f), "controls overlap: " + context + " " + c.Id + " vs " + controls[j].Id);
            }
            List<string> issues = view.GetTextFitIssues();
            Assert(issues.Count == 0, "text overflow: " + context + " " + string.Join("; ", issues.ToArray()));
        }

        private static void Labels_FitAtAllApprovedTextScales()
        {
            MedievalCoreData data = LoadData();
            MedievalState state = InitialState(data);
            MedievalMapSnapshot snapshot = MedievalMapLayers.CaptureSnapshot(state);
            string[] locales = { "ja", "en" };
            string[] districtIds = { "city", "market" };
            string[] modeList = { "city", "castle", "market", "artisan", "residential", "riverside", "temple", "farm", "outer" };
            MedievalMapView view = NewView();
            int checkedCombos = 0, screenshots = 0;
            try
            {
                view.ShowSnapshot(snapshot);
                for (int li = 0; li < locales.Length; li++)
                {
                    UiSettings.Locale = locales[li];
                    for (int si = 0; si < 3; si++)
                    {
                        UiSettings.TextScaleIndex = si;
                        for (int layer = 0; layer < 5; layer++)
                        {
                            view.SetLayer((MedievalMapLayer)layer);
                            for (int mi = 0; mi < modeList.Length; mi++)
                            {
                                string mode = modeList[mi];
                                if (mode == "city") view.ShowCity();
                                else Assert(view.SelectDistrict(mode), "select district failed: " + mode);
                                view.RefreshSettings();
                                string context = locales[li] + "/scale" + si + "/" + ((MedievalMapLayer)layer) + "/" + mode;
                                CheckFit(view, context);
                                checkedCombos++;
                                if (mi == 0 || mi == 2)
                                {
                                    string path = Path.Combine(OutDir, "fit_" + mode + "_" + ((MedievalMapLayer)layer).ToString().ToLowerInvariant()
                                        + "_" + locales[li] + "_scale" + si.ToString(CultureInfo.InvariantCulture) + ".png");
                                    CaptureView(view, path, 1280, 720);
                                    Assert(new FileInfo(path).Length > 10000, "fit screenshot too small: " + path);
                                    screenshots++;
                                }
                            }
                        }
                    }
                }
                // reduced motion is inherited and does not break the layout
                UiSettings.Locale = "ja";
                UiSettings.TextScaleIndex = 2;
                UiSettings.ReduceMotion = true;
                view.ShowCity();
                view.SetLayer(MedievalMapLayer.Risk);
                view.RefreshSettings();
                CheckFit(view, "reduced-motion/ja/scale2/risk/city");
                UiSettings.ReduceMotion = false;
                Note("b6.labels", "checkedCombos=" + checkedCombos + ";screenshots=" + screenshots + ";saved=" + OutDir);
            }
            finally
            {
                DestroyView(view);
            }
        }

        private static void LegacyMap_RemainsUnchanged()
        {
            string baseUi = Path.Combine(RepoRoot, "unity", "StatuteCity", "Assets", "StatuteCity", "Scripts", "Ui");
            Assert(FileSha256(Path.Combine(baseUi, "MapDiorama.cs")) == "888f13c3a080f34f0b2c886979cc1bc47ac59a3f18a2181602e5c1e9d890f3e9", "MapDiorama.cs changed");
            Assert(FileSha256(Path.Combine(baseUi, "DioramaLayout.cs")) == "8c20f8903e7a76d0e514bc41e53fd9650b316cec7915e0f2f59a55eaa15ded36", "DioramaLayout.cs changed");
            Assert(FileSha256(Path.Combine(baseUi, "DioramaArt.cs")) == "1760f0d7901dc23d7c407089c4e7f33d7f22b366eb8a6da5d96f46fc39d72c50", "DioramaArt.cs changed");
            Assert(FileSha256(Path.Combine(baseUi, "DioramaGlyphs.cs")) == "7c018f9c6c83aad631d9bfda550be37836b4a4bcb4136e3202fb9ea12a512540", "DioramaGlyphs.cs changed");
            Assert(FileSha256(Path.Combine(baseUi, "DioramaPrng.cs")) == "65823312ed90e0ca16d11d4ce69fe27797c73ebeb9b4a9dbaacbcc3efd0422c5", "DioramaPrng.cs changed");
            Assert(FileSha256(Path.Combine(baseUi, "DeskView.cs")) == "f8968d90f4accce87065a6495dd49e6d12847797760f672ffd6d51017b587527", "DeskView.cs changed");
            Assert(FileSha256(Path.Combine(baseUi, "UiSettings.cs")) == "9b6086dd8f90e7f26cedb6de0e94f540ec76207b1789b1d55ebab84c0468730c", "UiSettings.cs changed");
            string bootstrap = Path.Combine(RepoRoot, "unity", "StatuteCity", "Assets", "StatuteCity", "Scripts", "BridgeBootstrap.cs");
            string bootstrapText = File.ReadAllText(bootstrap, new UTF8Encoding(false));
            // C4 deliberately adds explicit medieval selection to BridgeBootstrap; the default (no ruleset args) must stay legacy.
            Assert(BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity" }, out bool defaultMedieval, out string selectionError) && !defaultMedieval && selectionError == null,
                "bootstrap default must remain legacy");
            Assert(BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity", "-ruleset", "medieval-city-v1", "-stateVersion", "2" }, out bool selectedMedieval, out _) && selectedMedieval,
                "bootstrap medieval selection failed");
            string deskText = File.ReadAllText(Path.Combine(baseUi, "DeskView.cs"), new UTF8Encoding(false));
            Assert(deskText.IndexOf("Medieval", StringComparison.Ordinal) < 0, "DeskView must not register the medieval map");
            Assert(bootstrapText.IndexOf("AwakeMedieval", StringComparison.Ordinal) >= 0, "BridgeBootstrap medieval explicit path missing");
            Assert(UiSettings.DefaultLocale == "en", "default locale rule changed");
            Note("b6.legacy", "legacy desk/map files, default locale and default bootstrap selection unchanged; explicit medieval bootstrap added by C4");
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
            sb.Append("  ],\n");
            sb.Append("  \"details\": [\n");
            for (int i = 0; i < Details.Count; i++)
            {
                sb.Append("    { \"key\": \"").Append(Escape(Details[i].Key)).Append("\", \"value\": \"")
                  .Append(Escape(Details[i].Value)).Append("\" }").Append(i + 1 < Details.Count ? "," : "").Append("\n");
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
