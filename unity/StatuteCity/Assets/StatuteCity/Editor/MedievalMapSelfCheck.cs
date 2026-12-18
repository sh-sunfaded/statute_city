using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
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
