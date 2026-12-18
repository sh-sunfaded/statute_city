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
