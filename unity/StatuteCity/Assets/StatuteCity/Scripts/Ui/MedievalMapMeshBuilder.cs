using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    public sealed class MedievalMapTypeMapping
    {
        public string Type;
        public string Family;
    }

    public sealed class MedievalMeshGroupInfo
    {
        public string Material;
        public int TriangleCount;
        public int VertexCount;
        public int BuildingCount;
    }

    public sealed class MedievalDistrictMesh
    {
        public string DistrictId;
        public int BuildingCount;
        public Mesh NearMesh;
        public Mesh FarMesh;
        public Material[] NearMaterials;
        public Material[] FarMaterials;
        public List<MedievalMeshGroupInfo> NearGroups = new List<MedievalMeshGroupInfo>();
        public List<MedievalMeshGroupInfo> FarGroups = new List<MedievalMeshGroupInfo>();
        public int NearVertexCount;
        public int NearTriangleCount;
        public int FarVertexCount;
        public int FarTriangleCount;
    }

    public sealed class MedievalMapMeshSet
    {
        public List<MedievalDistrictMesh> Districts = new List<MedievalDistrictMesh>();
        public Mesh GroundMesh;
        public Mesh RoadMesh;
        public Mesh WaterMesh;
        public Mesh ShadowMesh;
        public Material[] GroundMaterials;
        public Material[] RoadMaterials;
        public Material[] WaterMaterials;
        public Material[] ShadowMaterials;
        public int TotalBuildings;
        public int TotalNearTriangles;
        public int TotalFarTriangles;
        public int TotalVertices;
        public int WellCount;
        public int BridgeCount;
        public int CartCount;
    }

    /// <summary>
    /// Procedural medieval map meshes (plan B task B2). Buildings, wells, bridges and carts are merged into one near mesh
    /// and one far-simplified mesh per district, with submeshes grouped by material (wood, stone, brick, plaster, roof,
    /// accent). Vertex colours and blob shadows carry flat shading; no real-time shadows, no per-building GameObjects.
    /// Input is the public snapshot only; ordering is fixed by logical IDs.
    /// </summary>
    public static class MedievalMapMeshBuilder
    {
        public const int MaterialCategoryCount = 6;
        public static readonly string[] MaterialNames = { "wood", "stone", "brick", "plaster", "roof", "accent" };

        public static readonly string[] ApprovedTypes =
        {
            "house", "tenement", "merchanthouse", "market", "tavern", "inn", "tradinghouse",
            "workshop", "smithy", "sawmill", "watermill", "mill", "warehouse", "woodshed", "stable",
            "castle", "townhall", "barracks", "gatehouse", "temple", "school", "infirmary",
            "graveyard", "wellhouse", "sharedwell", "farm", "pasture", "pier", "dock", "sluice",
        };

        private static readonly string[] ApprovedFamilies =
        {
            "house", "merchant", "workshop", "warehouse", "civic", "temple", "castle", "farm", "pier",
        };

        private static readonly Dictionary<string, string> TypeToFamily = BuildTypeMap();
        private static readonly Dictionary<string, string> TypeNote = BuildNoteMap();
        private static Material[] _opaqueMaterials;
        private static Material _shadowMaterial;

        private static Dictionary<string, string> BuildTypeMap()
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            Add(map, "house", "house"); Add(map, "tenement", "house"); Add(map, "tavern", "house");
            Add(map, "inn", "house"); Add(map, "woodshed", "house"); Add(map, "stable", "house");
            Add(map, "merchanthouse", "merchant"); Add(map, "market", "merchant"); Add(map, "tradinghouse", "merchant");
            Add(map, "workshop", "workshop"); Add(map, "smithy", "workshop"); Add(map, "sawmill", "workshop");
            Add(map, "watermill", "workshop"); Add(map, "mill", "workshop");
            Add(map, "warehouse", "warehouse");
            Add(map, "townhall", "civic"); Add(map, "barracks", "civic"); Add(map, "school", "civic");
            Add(map, "infirmary", "civic"); Add(map, "gatehouse", "civic"); Add(map, "wellhouse", "civic");
            Add(map, "sharedwell", "civic"); Add(map, "sluice", "civic");
            Add(map, "temple", "temple"); Add(map, "graveyard", "temple");
            Add(map, "castle", "castle");
            Add(map, "farm", "farm"); Add(map, "pasture", "farm");
            Add(map, "pier", "pier"); Add(map, "dock", "pier");
            return map;
        }

        private static Dictionary<string, string> BuildNoteMap()
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            Add(map, "house", "gabled timber house"); Add(map, "tenement", "tall narrow timber house");
            Add(map, "merchanthouse", "brick merchant house with awning"); Add(map, "market", "open stall with striped awning");
            Add(map, "tavern", "house with hanging sign"); Add(map, "inn", "house with side annex");
            Add(map, "tradinghouse", "brick trading house with turret"); Add(map, "workshop", "timber workshop with chimney");
            Add(map, "smithy", "stone forge with chimney"); Add(map, "sawmill", "timber mill with log stack");
            Add(map, "watermill", "watermill with wheel"); Add(map, "mill", "tower mill with sails");
            Add(map, "warehouse", "wide warehouse with large door"); Add(map, "woodshed", "low lean-to shed");
            Add(map, "stable", "low stable with fenced yard"); Add(map, "castle", "stone keep with corner towers");
            Add(map, "townhall", "stone hall with bell tower"); Add(map, "barracks", "long stone barracks");
            Add(map, "gatehouse", "twin gate towers"); Add(map, "temple", "tall temple with steeple");
            Add(map, "school", "brick school with gable"); Add(map, "infirmary", "timber infirmary with chimney");
            Add(map, "graveyard", "low walled graveyard with markers"); Add(map, "wellhouse", "roofed well house");
            Add(map, "sharedwell", "shared stone well"); Add(map, "farm", "farmhouse with field rows");
            Add(map, "pasture", "fence and low shed"); Add(map, "pier", "timber deck on posts");
            Add(map, "dock", "timber dock with crates"); Add(map, "sluice", "stone channel sluice");
            return map;
        }

        private static void Add(Dictionary<string, string> map, string key, string value) { map[key] = value; }

        public static string VisualFamilyOf(string type)
        {
            if (type != null && TypeToFamily.TryGetValue(type, out string family)) return family;
            return "house";
        }

        public static string VisualNoteOf(string type)
        {
            if (type != null && TypeNote.TryGetValue(type, out string note)) return note;
            return "fallback house";
        }

        public static string[] ApprovedFamilyNames { get { return (string[])ApprovedFamilies.Clone(); } }

        public static List<MedievalMapTypeMapping> TypeMappings()
        {
            var list = new List<MedievalMapTypeMapping>();
            for (int i = 0; i < ApprovedTypes.Length; i++)
            {
                list.Add(new MedievalMapTypeMapping { Type = ApprovedTypes[i], Family = VisualFamilyOf(ApprovedTypes[i]) });
            }
            return list;
        }

        private static Material[] OpaqueMaterials
        {
            get
            {
                if (_opaqueMaterials == null)
                {
                    _opaqueMaterials = new Material[MaterialCategoryCount];
                    for (int i = 0; i < _opaqueMaterials.Length; i++)
                    {
                        _opaqueMaterials[i] = DioramaArt.MakeMaterial(null, 0f, 2000);
                    }
                }
                return _opaqueMaterials;
            }
        }

        public static Material OpaqueMaterialFallback
        {
            get { return OpaqueMaterials[0]; }
        }

        private static Material ShadowMaterial
        {
            get
            {
                if (_shadowMaterial == null) _shadowMaterial = DioramaArt.MakeMaterial(DioramaArt.BlobTexture, 0f, 2990);
                return _shadowMaterial;
            }
        }

        private sealed class Bucket
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<int> Triangles = new List<int>();
            public readonly List<string> Contributors = new List<string>();

            public void AddContributor(string id)
            {
                if (string.IsNullOrEmpty(id)) return;
                for (int i = 0; i < Contributors.Count; i++)
                {
                    if (string.Equals(Contributors[i], id, StringComparison.Ordinal)) return;
                }
                Contributors.Add(id);
            }
        }

        private sealed class GeometryBuilder
        {
            private readonly Bucket[] _buckets = new Bucket[MaterialCategoryCount];
            private string _buildingId;

            public GeometryBuilder()
            {
                for (int i = 0; i < _buckets.Length; i++) _buckets[i] = new Bucket();
            }

            public void BeginBuilding(string id) { _buildingId = id; }
            public void EndBuilding() { _buildingId = null; }

            public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Color color, int category)
            {
                Bucket bkt = _buckets[Mathf.Clamp(category, 0, MaterialCategoryCount - 1)];
                Vector3 n = Vector3.Cross(b - a, c - a);
                n = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up;
                int baseIndex = bkt.Vertices.Count;
                bkt.Vertices.Add(a); bkt.Vertices.Add(b); bkt.Vertices.Add(c);
                bkt.Normals.Add(n); bkt.Normals.Add(n); bkt.Normals.Add(n);
                bkt.Uvs.Add(Vector2.zero); bkt.Uvs.Add(Vector2.zero); bkt.Uvs.Add(Vector2.zero);
                Color shaded = DioramaArt.Shade(color, n, color.a);
                bkt.Colors.Add(shaded); bkt.Colors.Add(shaded); bkt.Colors.Add(shaded);
                bkt.Triangles.Add(baseIndex); bkt.Triangles.Add(baseIndex + 1); bkt.Triangles.Add(baseIndex + 2);
                bkt.AddContributor(_buildingId);
            }

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, int category)
            {
                Bucket bkt = _buckets[Mathf.Clamp(category, 0, MaterialCategoryCount - 1)];
                Vector3 n = Vector3.Cross(b - a, c - a);
                n = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up;
                int baseIndex = bkt.Vertices.Count;
                bkt.Vertices.Add(a); bkt.Vertices.Add(b); bkt.Vertices.Add(c); bkt.Vertices.Add(d);
                bkt.Normals.Add(n); bkt.Normals.Add(n); bkt.Normals.Add(n); bkt.Normals.Add(n);
                bkt.Uvs.Add(new Vector2(0f, 0f)); bkt.Uvs.Add(new Vector2(1f, 0f));
                bkt.Uvs.Add(new Vector2(1f, 1f)); bkt.Uvs.Add(new Vector2(0f, 1f));
                Color shaded = DioramaArt.Shade(color, n, color.a);
                bkt.Colors.Add(shaded); bkt.Colors.Add(shaded); bkt.Colors.Add(shaded); bkt.Colors.Add(shaded);
                bkt.Triangles.Add(baseIndex); bkt.Triangles.Add(baseIndex + 1); bkt.Triangles.Add(baseIndex + 2);
                bkt.Triangles.Add(baseIndex); bkt.Triangles.Add(baseIndex + 2); bkt.Triangles.Add(baseIndex + 3);
                bkt.AddContributor(_buildingId);
            }

            public void AddFlatQuad(float cx, float cz, float w, float d, float y, float yawDeg, Color color, int category)
            {
                Quaternion q = Quaternion.Euler(0f, yawDeg, 0f);
                Vector3 center = new Vector3(cx, y, cz);
                float hx = w * 0.5f, hz = d * 0.5f;
                Vector3 P(float lx, float lz) { return center + q * new Vector3(lx, 0f, lz); }
                AddQuad(P(-hx, hz), P(hx, hz), P(hx, -hz), P(-hx, -hz), color, category);
            }

            public void AddBox(float cx, float cz, float w, float d, float y0, float h, float yawDeg, Color color, int category)
            {
                Quaternion q = Quaternion.Euler(0f, yawDeg, 0f);
                Vector3 center = new Vector3(cx, 0f, cz);
                float hx = w * 0.5f, hz = d * 0.5f, top = y0 + h;
                Vector3 P(float lx, float y, float lz) { return center + q * new Vector3(lx, y, lz); }
                // top
                AddQuad(P(-hx, top, hz), P(hx, top, hz), P(hx, top, -hz), P(-hx, top, -hz), color, category);
                // front (-z), back (+z), left (-x), right (+x)
                AddQuad(P(-hx, y0, -hz), P(hx, y0, -hz), P(hx, top, -hz), P(-hx, top, -hz), color, category);
                AddQuad(P(hx, y0, hz), P(-hx, y0, hz), P(-hx, top, hz), P(hx, top, hz), color, category);
                AddQuad(P(-hx, y0, hz), P(-hx, y0, -hz), P(-hx, top, -hz), P(-hx, top, hz), color, category);
                AddQuad(P(hx, y0, -hz), P(hx, y0, hz), P(hx, top, hz), P(hx, top, -hz), color, category);
            }

            public void AddGableRoof(float cx, float cz, float w, float d, float y0, float rise, float yawDeg, Color color, int category)
            {
                Quaternion q = Quaternion.Euler(0f, yawDeg, 0f);
                Vector3 center = new Vector3(cx, 0f, cz);
                float hx = w * 0.55f, hz = d * 0.58f, ry = y0 + rise;
                Vector3 P(float lx, float y, float lz) { return center + q * new Vector3(lx, y, lz); }
                // two slopes
                AddQuad(P(-hx, y0, hz), P(hx, y0, hz), P(hx, ry, 0f), P(-hx, ry, 0f), color, category);
                AddQuad(P(hx, y0, -hz), P(-hx, y0, -hz), P(-hx, ry, 0f), P(hx, ry, 0f), color, category);
                // gable ends
                AddTriangle(P(-hx, y0, -hz), P(-hx, y0, hz), P(-hx, ry, 0f), color, category);
                AddTriangle(P(hx, y0, hz), P(hx, y0, -hz), P(hx, ry, 0f), color, category);
            }

            public void AddShadow(float cx, float cz, float w, float d, float y, float yawDeg, Color color)
            {
                AddFlatQuad(cx, cz, w, d, y, yawDeg, color, 0);
            }

            public Mesh Build(out Material[] materials, out List<MedievalMeshGroupInfo> groups, out int vertexCount, out int triangleCount)
            {
                var used = new List<int>();
                for (int i = 0; i < _buckets.Length; i++)
                {
                    if (_buckets[i].Triangles.Count > 0) used.Add(i);
                }
                var mesh = new Mesh { name = "MedievalMapMesh", hideFlags = HideFlags.DontSave };
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var uvs = new List<Vector2>();
                var cols = new List<Color>();
                var subTriangles = new List<List<int>>();
                groups = new List<MedievalMeshGroupInfo>();
                materials = new Material[used.Count];
                for (int u = 0; u < used.Count; u++)
                {
                    Bucket b = _buckets[used[u]];
                    int offset = verts.Count;
                    verts.AddRange(b.Vertices);
                    norms.AddRange(b.Normals);
                    uvs.AddRange(b.Uvs);
                    cols.AddRange(b.Colors);
                    var tris = new List<int>(b.Triangles.Count);
                    for (int i = 0; i < b.Triangles.Count; i++) tris.Add(b.Triangles[i] + offset);
                    subTriangles.Add(tris);
                    materials[u] = OpaqueMaterials[used[u]];
                    groups.Add(new MedievalMeshGroupInfo
                    {
                        Material = MaterialNames[used[u]],
                        TriangleCount = b.Triangles.Count / 3,
                        VertexCount = b.Vertices.Count,
                        BuildingCount = b.Contributors.Count,
                    });
                }
                mesh.indexFormat = verts.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(cols);
                mesh.subMeshCount = Mathf.Max(1, subTriangles.Count);
                if (subTriangles.Count == 0) mesh.SetTriangles(new int[0], 0);
                else for (int s = 0; s < subTriangles.Count; s++) mesh.SetTriangles(subTriangles[s], s);
                mesh.RecalculateBounds();
                vertexCount = verts.Count;
                int trisTotal = 0;
                for (int i = 0; i < subTriangles.Count; i++) trisTotal += subTriangles[i].Count / 3;
                triangleCount = trisTotal;
                if (materials.Length == 0) materials = new[] { OpaqueMaterials[0] };
                return mesh;
            }
        }

        private static readonly Color WoodWall = new Color(0.70f, 0.57f, 0.40f, 1f);
        private static readonly Color StoneWall = new Color(0.66f, 0.64f, 0.59f, 1f);
        private static readonly Color BrickWall = new Color(0.72f, 0.55f, 0.42f, 1f);
        private static readonly Color PlasterWall = new Color(0.84f, 0.78f, 0.65f, 1f);
        private static readonly Color RoofTerracotta = new Color(0.55f, 0.34f, 0.28f, 1f);
        private static readonly Color RoofSlate = new Color(0.36f, 0.43f, 0.45f, 1f);
        private static readonly Color AccentWood = new Color(0.35f, 0.25f, 0.16f, 1f);
        private static readonly Color AccentVermilion = new Color(0.56f, 0.22f, 0.17f, 1f);
        private const float GroundY = 13.1f;

        private static int WallCategory(string material)
        {
            if (string.Equals(material, "stone", StringComparison.Ordinal)) return 1;
            if (string.Equals(material, "brick", StringComparison.Ordinal)) return 2;
            return 0;
        }

        private static Color WallColor(string material)
        {
            if (string.Equals(material, "stone", StringComparison.Ordinal)) return StoneWall;
            if (string.Equals(material, "brick", StringComparison.Ordinal)) return BrickWall;
            return WoodWall;
        }

        private static Color DistrictTint(string districtId)
        {
            switch (MedievalMapLayout.CategoryOf(districtId))
            {
                case "administrative": return UiTheme.TintAdministration;
                case "economy": return UiTheme.TintEconomy;
                case "workshop": return UiTheme.TintInfrastructure;
                case "housing": return UiTheme.TintHousing;
                case "water": return UiTheme.TintInfrastructure;
                case "social": return UiTheme.TintSocial;
                case "farm": return UiTheme.TintSocial;
                default: return UiTheme.TintEconomy;
            }
        }

        public static MedievalMapMeshSet BuildScene(MedievalMapSnapshot snapshot)
        {
            var result = new MedievalMapMeshSet();
            if (snapshot == null) return result;

            var districtsById = new Dictionary<string, MedievalDistrictSnapshot>(StringComparer.Ordinal);
            for (int i = 0; i < snapshot.Districts.Count; i++) districtsById[snapshot.Districts[i].Id] = snapshot.Districts[i];

            var nearBuilders = new GeometryBuilder[MedievalMapLayout.DistrictIds.Length];
            var farBuilders = new GeometryBuilder[MedievalMapLayout.DistrictIds.Length];
            var districtBuildingCounts = new int[MedievalMapLayout.DistrictIds.Length];
            for (int i = 0; i < nearBuilders.Length; i++)
            {
                nearBuilders[i] = new GeometryBuilder();
                farBuilders[i] = new GeometryBuilder();
            }

            var ground = new GeometryBuilder();
            var roads = new GeometryBuilder();
            var water = new GeometryBuilder();
            var shadows = new GeometryBuilder();

            // Ground: plinth, land slab, district plates, and one subtle tile for each of the 384 logical parcels.
            ground.AddBox(0f, 0f, MedievalMapLayout.CityWidth + 34f, MedievalMapLayout.CityDepth + 34f, 0f, 8f, 0f, new Color(0.42f, 0.33f, 0.23f, 1f), 0);
            ground.AddBox(0f, 0f, MedievalMapLayout.CityWidth + 14f, MedievalMapLayout.CityDepth + 14f, 8f, 3f, 0f, UiTheme.Land, 0);
            for (int i = 0; i < MedievalMapLayout.DistrictIds.Length; i++)
            {
                string id = MedievalMapLayout.DistrictIds[i];
                MedievalMapBounds db = MedievalMapLayout.DistrictBounds(id);
                Color tint = Color.Lerp(UiTheme.Paper, DistrictTint(id), 0.55f);
                ground.AddBox(db.CenterX, db.CenterZ, db.Width, db.Depth, 11f, 2f, 0f, tint, 0);
            }
            for (int i = 0; i < snapshot.Parcels.Count; i++)
            {
                MedievalParcelSnapshot p = snapshot.Parcels[i];
                MedievalParcelPose pose = MedievalMapLayout.ParcelPose(p.Id);
                float tone = 0.94f + ((MedievalMapLayout.StableHash(p.Id) & 0x0F) / 15f) * 0.10f;
                Color tile = Color.Lerp(UiTheme.Paper, DistrictTint(p.DistrictId), 0.32f) * tone;
                tile.a = 1f;
                ground.AddFlatQuad(pose.X, pose.Z, MedievalMapLayout.ParcelCellW - 1.2f, MedievalMapLayout.ParcelCellD - 1.2f, 13.02f, pose.AngleDeg, tile, 0);
            }

            // Water: a river along the right edge plus a channel strip for each channel node.
            water.AddBox(MedievalMapLayout.CityWidth * 0.5f + 13f, 0f, 16f, MedievalMapLayout.CityDepth + 12f, 10.2f, 1.2f, 0f, UiTheme.Water, 0);
            for (int i = 0; i < snapshot.WaterNodes.Count; i++)
            {
                MedievalWaterNodeSnapshot w = snapshot.WaterNodes[i];
                if (string.Equals(w.Kind, "channel", StringComparison.Ordinal))
                {
                    int di = MedievalMapLayout.DistrictIndex(w.DistrictId);
                    if (di < 0) continue;
                    MedievalMapBounds db = MedievalMapLayout.DistrictBounds(w.DistrictId);
                    uint h = MedievalMapLayout.StableHash(w.Id);
                    float z = db.MinZ + 6f + ((h & 0xFF) / 255f) * (db.Depth - 12f);
                    water.AddBox(db.CenterX, z, db.Width - 8f, 2.2f, 13.0f, 0.35f, 0f, UiTheme.Water, 0);
                }
            }

            // Roads between district centers; bridges have a deck and posts; blocked roads stay visible on the base map.
            for (int i = 0; i < snapshot.Roads.Count; i++)
            {
                MedievalRoadSnapshot r = snapshot.Roads[i];
                float x0, z0, x1, z1;
                MedievalMapLayout.DistrictCenter(r.From, out x0, out z0);
                MedievalMapLayout.DistrictCenter(r.To, out x1, out z1);
                float dx = x1 - x0, dz = z1 - z0;
                float len = Mathf.Sqrt(dx * dx + dz * dz);
                if (len < 0.01f) continue;
                float yaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                float mx = (x0 + x1) * 0.5f, mz = (z0 + z1) * 0.5f;
                if (r.IsBridge && r.BridgeIntact)
                {
                    result.BridgeCount++;
                    roads.AddBox(mx, mz, 6.4f, len, 13.0f, 0.9f, yaw, UiTheme.Road, 0);
                    roads.AddBox(mx, mz, 7.4f, 1.6f, 13.05f, 1.6f, yaw, StoneWall, 0);
                    float nx = -dz / len, nz = dx / len;
                    roads.AddBox(mx + nx * 3.6f, mz + nz * 3.6f, 0.8f, len * 0.9f, 13.4f, 1.8f, yaw, StoneWall, 0);
                    roads.AddBox(mx - nx * 3.6f, mz - nz * 3.6f, 0.8f, len * 0.9f, 13.4f, 1.8f, yaw, StoneWall, 0);
                }
                else if (r.IsBridge && !r.BridgeIntact)
                {
                    result.BridgeCount++;
                    float stub = len * 0.26f;
                    roads.AddBox(x0 + dx * 0.13f, z0 + dz * 0.13f, 6.2f, stub, 13.0f, 0.8f, yaw, StoneWall, 0);
                    roads.AddBox(x0 + dx * 0.87f, z0 + dz * 0.87f, 6.2f, stub, 13.0f, 0.8f, yaw, StoneWall, 0);
                }
                else
                {
                    roads.AddBox(mx, mz, 4.6f, len, 13.03f, 0.55f, yaw, UiTheme.Road, 0);
                }
                uint rh = MedievalMapLayout.StableHash(r.Id);
                if ((rh % 3u) == 0u)
                {
                    result.CartCount++;
                    float t = 0.35f + ((rh >> 8) & 0xFF) / 255f * 0.3f;
                    float cx = x0 + dx * t, cz = z0 + dz * t;
                    roads.AddBox(cx, cz, 2.2f, 1.3f, 13.6f, 1.0f, yaw + 90f, WoodWall, 0);
                    roads.AddBox(cx, cz, 2.5f, 0.4f, 12.6f, 1.5f, yaw, AccentWood, 0);
                }
            }

            // Confirm snapshot order independence: sort buildings by ID before drawing.
            var buildings = new List<MedievalBuildingSnapshot>(snapshot.Buildings);
            buildings.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            for (int i = 0; i < buildings.Count; i++)
            {
                MedievalBuildingSnapshot b = buildings[i];
                int di = MedievalMapLayout.DistrictIndex(b.DistrictId);
                if (di < 0) continue;
                MedievalParcelPose pose = MedievalMapLayout.ParcelPose(b.ParcelId);
                string family = VisualFamilyOf(b.Type);
                float footprintW = FamilyFootprintWidth(family, b.Type);
                float footprintD = FamilyFootprintDepth(family, b.Type);
                nearBuilders[di].BeginBuilding(b.Id);
                AddDetailedBuilding(nearBuilders[di], pose, b, family);
                nearBuilders[di].EndBuilding();
                farBuilders[di].BeginBuilding(b.Id);
                AddFarBuilding(farBuilders[di], pose, b, family);
                farBuilders[di].EndBuilding();
                districtBuildingCounts[di]++;
                shadows.AddShadow(pose.X + 1.4f, pose.Z - 1.0f, footprintW * 1.18f * pose.Scale, footprintD * 1.18f * pose.Scale, 13.06f, pose.AngleDeg, new Color(0f, 0f, 0f, 0.28f));
            }

            // Wells are placed from their water-node logical IDs inside their district (no per-building objects).
            for (int i = 0; i < snapshot.WaterNodes.Count; i++)
            {
                MedievalWaterNodeSnapshot w = snapshot.WaterNodes[i];
                if (!string.Equals(w.Kind, "well", StringComparison.Ordinal)) continue;
                int di = MedievalMapLayout.DistrictIndex(w.DistrictId);
                if (di < 0) continue;
                result.WellCount++;
                MedievalMapBounds db = MedievalMapLayout.DistrictBounds(w.DistrictId);
                uint h = MedievalMapLayout.StableHash(w.Id);
                float wx = db.MinX + 7f + ((h & 0xFF) / 255f) * (db.Width - 14f);
                float wz = db.MinZ + 7f + (((h >> 8) & 0xFF) / 255f) * (db.Depth - 14f);
                Color wall = StoneWall;
                nearBuilders[di].AddBox(wx, wz, 3.2f, 3.2f, GroundY, 1.3f, 0f, wall, 1);
                nearBuilders[di].AddBox(wx - 1.3f, wz, 0.5f, 0.5f, GroundY + 1.3f, 2.8f, 0f, AccentWood, 0);
                nearBuilders[di].AddBox(wx + 1.3f, wz, 0.5f, 0.5f, GroundY + 1.3f, 2.8f, 0f, AccentWood, 0);
                nearBuilders[di].AddGableRoof(wx, wz, 4.0f, 3.8f, GroundY + 4.0f, 1.6f, 0f, RoofTerracotta, 4);
                farBuilders[di].AddBox(wx, wz, 3.2f, 3.2f, GroundY, 1.5f, 0f, wall, 1);
                farBuilders[di].AddGableRoof(wx, wz, 4.0f, 3.8f, GroundY + 1.5f, 1.4f, 0f, RoofTerracotta, 4);
            }

            result.GroundMesh = ground.Build(out result.GroundMaterials, out _, out int gv, out _);
            result.RoadMesh = roads.Build(out result.RoadMaterials, out _, out int rv, out _);
            result.WaterMesh = water.Build(out result.WaterMaterials, out _, out int wv, out _);
            result.ShadowMesh = shadows.Build(out _, out _, out int sv, out _);
            result.ShadowMaterials = new[] { ShadowMaterial };
            result.TotalVertices = gv + rv + wv + sv;

            for (int i = 0; i < MedievalMapLayout.DistrictIds.Length; i++)
            {
                string id = MedievalMapLayout.DistrictIds[i];
                var dm = new MedievalDistrictMesh { DistrictId = id, BuildingCount = districtBuildingCounts[i] };
                dm.NearMesh = nearBuilders[i].Build(out dm.NearMaterials, out dm.NearGroups, out dm.NearVertexCount, out dm.NearTriangleCount);
                dm.FarMesh = farBuilders[i].Build(out dm.FarMaterials, out dm.FarGroups, out dm.FarVertexCount, out dm.FarTriangleCount);
                dm.NearMesh.name = "District_" + id + "_Near";
                dm.FarMesh.name = "District_" + id + "_Far";
                result.Districts.Add(dm);
                result.TotalBuildings += dm.BuildingCount;
                result.TotalNearTriangles += dm.NearTriangleCount;
                result.TotalFarTriangles += dm.FarTriangleCount;
                result.TotalVertices += dm.NearVertexCount + dm.FarVertexCount;
            }
            return result;
        }

        private static readonly Color OverlayRoad = new Color(0.70f, 0.27f, 0.20f, 1f);
        private static readonly Color OverlayWater = new Color(0.24f, 0.42f, 0.52f, 1f);
        private static readonly Color OverlayLand = new Color(0.45f, 0.30f, 0.18f, 1f);
        private static readonly Color OverlayRisk = new Color(0.48f, 0.18f, 0.16f, 1f);
        private static readonly Color OverlaySafe = new Color(0.36f, 0.45f, 0.30f, 1f);

        private static void AddOverlayShape(GeometryBuilder b, float x, float z, float y, string shape, Color color, float value, float yaw)
        {
            int cat = 0;
            switch (shape)
            {
                case "pillar":
                    {
                        float h = 5f + Mathf.Clamp(value / 800f, 0f, 18f);
                        b.AddBox(x, z, 2.4f, 2.4f, y, h, 0f, color, cat);
                        b.AddBox(x, z, 3.0f, 3.0f, y + h, 0.8f, 0f, color, cat);
                        break;
                    }
                case "cross":
                    b.AddBox(x, z, 7.0f, 0.9f, y, 1.1f, 45f, color, cat);
                    b.AddBox(x, z, 0.9f, 7.0f, y, 1.1f, 45f, color, cat);
                    break;
                case "arch":
                    b.AddBox(x - 2.4f, z, 0.9f, 0.9f, y, 4.0f, yaw, color, cat);
                    b.AddBox(x + 2.4f, z, 0.9f, 0.9f, y, 4.0f, yaw, color, cat);
                    b.AddBox(x, z, 5.7f, 0.9f, y + 3.4f, 0.8f, yaw, color, cat);
                    break;
                case "gap":
                    b.AddBox(x - 2.6f, z, 1.0f, 1.0f, y, 3.0f, yaw, color, cat);
                    b.AddBox(x + 2.6f, z, 1.0f, 1.0f, y, 3.0f, yaw, color, cat);
                    break;
                case "ring":
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * 45f * Mathf.Deg2Rad;
                        b.AddBox(x + Mathf.Cos(a) * 4.2f, z + Mathf.Sin(a) * 4.2f, 1.3f, 1.3f, y, 2.6f, k * 45f, color, cat);
                    }
                    break;
                case "hollowCircle":
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k * 60f * Mathf.Deg2Rad;
                        b.AddBox(x + Mathf.Cos(a) * 3.2f, z + Mathf.Sin(a) * 3.2f, 1.0f, 1.0f, y, 1.6f, 0f, color, cat);
                    }
                    break;
                case "circle":
                case "disc":
                    b.AddBox(x, z, 6.8f, 6.8f, y, 0.5f, 0f, color, cat);
                    b.AddBox(x, z, 4.6f, 4.6f, y + 0.5f, 0.5f, 0f, color, cat);
                    if (shape == "disc")
                    {
                        b.AddBox(x, z, 1.4f, 1.4f, y + 1.0f, 3.0f + Mathf.Clamp(value / 500f, 0f, 4f), 0f, color, cat);
                    }
                    break;
                case "diamond":
                    b.AddBox(x, z, 6.4f, 6.4f, y, 0.7f, 45f, color, cat);
                    b.AddBox(x, z, 3.4f, 3.4f, y + 0.7f, 1.6f, 45f, color, cat);
                    break;
                case "triangle":
                    b.AddBox(x, z - 1.8f, 7.0f, 0.8f, y, 1.0f, 0f, color, cat);
                    b.AddBox(x - 2.4f, z + 0.8f, 0.8f, 5.6f, y, 1.0f, 28f, color, cat);
                    b.AddBox(x + 2.4f, z + 0.8f, 0.8f, 5.6f, y, 1.0f, -28f, color, cat);
                    break;
                case "hexagon":
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k * 60f * Mathf.Deg2Rad;
                        b.AddBox(x + Mathf.Cos(a) * 3.8f, z + Mathf.Sin(a) * 3.8f, 1.2f, 1.2f, y, 2.2f, k * 60f, color, cat);
                    }
                    break;
                case "flame":
                    b.AddBox(x, z, 2.6f, 2.6f, y, 4.0f, 0f, color, cat);
                    b.AddBox(x, z, 1.6f, 1.6f, y + 4.0f, 3.6f, 45f, color, cat);
                    b.AddBox(x, z, 0.8f, 0.8f, y + 7.2f, 2.0f, 0f, color, cat);
                    break;
                case "wave":
                    b.AddBox(x, z - 1.4f, 7.4f, 0.9f, y, 0.9f, 20f, color, cat);
                    b.AddBox(x, z + 1.4f, 7.4f, 0.9f, y, 0.9f, -20f, color, cat);
                    b.AddBox(x, z, 7.0f, 0.8f, y + 1.8f, 0.8f, 15f, color, cat);
                    break;
                case "square":
                    b.AddBox(x, z, 4.6f, 4.6f, y, 2.0f, 45f, color, cat);
                    break;
                case "post":
                    b.AddBox(x, z, 1.5f, 1.5f, y, 5.0f, 0f, color, cat);
                    b.AddBox(x, z, 2.6f, 2.6f, y + 5.0f, 0.8f, 0f, color, cat);
                    break;
                default:
                    b.AddBox(x, z, 3.0f, 3.0f, y, 2.4f, yaw, color, cat);
                    break;
            }
        }

        private static Color OverlayColor(MedievalOverlayMarker m)
        {
            if (m.Kind == "road") return OverlayRoad;
            if (m.Kind == "roadDistrict") return m.SubKind == "isolated" ? OverlayRoad : OverlayLand;
            if (m.Kind == "water" || m.Kind == "waterDistrict") return OverlayWater;
            if (m.Kind == "land") return OverlayLand;
            if (m.Kind == "riskObserved") return OverlaySafe;
            if (m.Kind == "riskDisaster") return OverlayRisk;
            if (m.Kind == "riskRepair") return OverlayLand;
            return UiTheme.Ink;
        }

        /// <summary>
        /// Builds one merged overlay mesh for the selected layer from its public markers. Shapes, not just colours,
        /// distinguish states; only the selected layer's markers are present.
        /// </summary>
        public static void BuildOverlayMesh(MedievalMapSnapshot snapshot, MedievalMapOverlay overlay, Mesh mesh, out Material[] materials)
        {
            if (mesh == null) { materials = new[] { OpaqueMaterials[0] }; return; }
            mesh.Clear();
            materials = new[] { OpaqueMaterials[0] };
            if (snapshot == null || overlay == null || overlay.Markers.Count == 0) return;
            var builder = new GeometryBuilder();
            for (int i = 0; i < overlay.Markers.Count; i++)
            {
                MedievalOverlayMarker m = overlay.Markers[i];
                float x = 0f, z = 0f, y = 22f;
                float yaw = 0f;
                bool placed = false;
                if (m.Kind == "road")
                {
                    for (int r = 0; r < snapshot.Roads.Count; r++)
                    {
                        if (!string.Equals(snapshot.Roads[r].Id, m.Id, StringComparison.Ordinal)) continue;
                        float x0, z0, x1, z1;
                        MedievalMapLayout.DistrictCenter(snapshot.Roads[r].From, out x0, out z0);
                        MedievalMapLayout.DistrictCenter(snapshot.Roads[r].To, out x1, out z1);
                        x = (x0 + x1) * 0.5f;
                        z = (z0 + z1) * 0.5f;
                        yaw = Mathf.Atan2(x1 - x0, z1 - z0) * Mathf.Rad2Deg;
                        placed = true;
                        break;
                    }
                }
                else if (m.Kind == "roadDistrict" || m.Kind == "land" || m.Kind == "waterDistrict")
                {
                    float cx, cz;
                    MedievalMapLayout.DistrictCenter(m.DistrictId, out cx, out cz);
                    YawOffset(m.Id, out float ox, out float oz);
                    x = cx + ox * 0.55f;
                    z = cz + oz * 0.55f;
                    if (m.Kind == "land")
                    {
                        x = cx - 32f;
                        z = cz + 26f;
                    }
                    placed = true;
                }
                else if (m.Kind == "water")
                {
                    for (int w = 0; w < snapshot.WaterNodes.Count; w++)
                    {
                        if (!string.Equals(snapshot.WaterNodes[w].Id, m.Id, StringComparison.Ordinal)) continue;
                        float cx, cz;
                        MedievalMapLayout.DistrictCenter(m.DistrictId, out cx, out cz);
                        uint h = MedievalMapLayout.StableHash(m.Id);
                        x = cx + (((h & 0xFF) / 255f) - 0.5f) * 58f;
                        z = cz + ((((h >> 8) & 0xFF) / 255f) - 0.5f) * 42f;
                        placed = true;
                        break;
                    }
                }
                else if (m.Kind == "riskObserved" || m.Kind == "riskDisaster" || m.Kind == "riskRepair")
                {
                    string buildingId = m.Id;
                    int at = buildingId.IndexOf('@');
                    if (at > 0) buildingId = buildingId.Substring(0, at);
                    for (int b = 0; b < snapshot.Buildings.Count; b++)
                    {
                        if (!string.Equals(snapshot.Buildings[b].Id, buildingId, StringComparison.Ordinal)) continue;
                        MedievalParcelPose pose = MedievalMapLayout.ParcelPose(snapshot.Buildings[b].ParcelId);
                        x = pose.X;
                        z = pose.Z;
                        placed = true;
                        break;
                    }
                }
                if (!placed) continue;
                AddOverlayShape(builder, x, z, y, m.Shape, OverlayColor(m), m.Value, yaw);
            }
            var built = builder.Build(out materials, out _, out _, out _);
            mesh.indexFormat = built.indexFormat;
            mesh.SetVertices(new List<Vector3>());
            // copy built mesh data
            mesh.SetVertices(GetVertices(built));
            mesh.SetNormals(GetNormals(built));
            mesh.SetUVs(0, GetUvs(built));
            mesh.SetColors(GetColors(built));
            mesh.subMeshCount = built.subMeshCount;
            for (int s = 0; s < built.subMeshCount; s++) mesh.SetTriangles(built.GetTriangles(s), s);
            mesh.RecalculateBounds();
            DestroyImmediateSafe(built);
        }

        private static void DestroyImmediateSafe(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o);
        }

        private static List<Vector3> GetVertices(Mesh m)
        {
            var l = new List<Vector3>(); m.GetVertices(l); return l;
        }

        private static List<Vector3> GetNormals(Mesh m)
        {
            var l = new List<Vector3>(); m.GetNormals(l); return l;
        }

        private static List<Vector2> GetUvs(Mesh m)
        {
            var l = new List<Vector2>(); m.GetUVs(0, l); return l;
        }

        private static List<Color> GetColors(Mesh m)
        {
            var l = new List<Color>(); m.GetColors(l); return l;
        }

        private static void YawOffset(string id, out float ox, out float oz)
        {
            uint h = MedievalMapLayout.StableHash(id);
            float a = ((h & 0xFF) / 255f) * Mathf.PI * 2f;
            float r = 0.55f + (((h >> 8) & 0xFF) / 255f) * 0.35f;
            ox = Mathf.Cos(a) * r;
            oz = Mathf.Sin(a) * r;
        }

        private static float FamilyFootprintWidth(string family, string type)
        {
            switch (type)
            {
                case "castle": return 10.5f;
                case "warehouse": case "barracks": return 9.2f;
                case "temple": case "gatehouse": case "townhall": return 8.5f;
                case "market": case "farm": case "pasture": case "dock": return 7.8f;
                case "woodshed": case "stable": case "wellhouse": case "sharedwell": case "graveyard": return 6.2f;
                default: return 6.4f;
            }
        }

        private static float FamilyFootprintDepth(string family, string type)
        {
            switch (type)
            {
                case "castle": return 9.8f;
                case "warehouse": case "temple": return 8.6f;
                case "townhall": case "gatehouse": return 8.2f;
                case "barracks": return 5.8f;
                case "market": case "farm": case "pasture": case "dock": return 7.2f;
                case "stable": return 6.0f;
                default: return 6.8f;
            }
        }

        private static void AddRoof(GeometryBuilder b, float x, float z, float w, float d, float y0, float yaw, bool slate, float scale)
        {
            b.AddGableRoof(x, z, w * scale, d * scale, y0, 2.2f * scale, yaw, slate ? RoofSlate : RoofTerracotta, 4);
        }

        private static void AddTimberBeams(GeometryBuilder b, float x, float z, float w, float d, float y0, float h, float yaw, float scale)
        {
            b.AddBox(x, z - d * 0.5f * scale - 0.12f, w * 0.82f * scale, 0.28f, y0 + h * 0.45f, 0.28f, yaw, AccentWood, 5);
            b.AddBox(x - w * 0.28f * scale, z - d * 0.5f * scale - 0.12f, 0.28f, 0.28f, y0 + h * 0.1f, h * 0.8f, yaw, AccentWood, 5);
            b.AddBox(x + w * 0.28f * scale, z - d * 0.5f * scale - 0.12f, 0.28f, 0.28f, y0 + h * 0.1f, h * 0.8f, yaw, AccentWood, 5);
        }

        private static void AddDetailedBuilding(GeometryBuilder b, MedievalParcelPose pose, MedievalBuildingSnapshot bld, string family)
        {
            float x = pose.X, z = pose.Z, yaw = pose.AngleDeg, s = pose.Scale;
            int wallCat = WallCategory(bld.Material);
            Color wall = WallColor(bld.Material);
            Color roof = string.Equals(bld.Material, "stone", StringComparison.Ordinal) ? RoofSlate : RoofTerracotta;
            string type = bld.Type ?? "";
            switch (type)
            {
                case "castle":
                    b.AddBox(x, z, 9.6f * s, 8.8f * s, GroundY, 8.2f * s, yaw, StoneWall, 1);
                    AddTower(b, x - 4.2f * s, z + 3.6f * s, 3.2f * s, GroundY, 11.2f * s, yaw, 1, roof);
                    AddTower(b, x + 4.2f * s, z + 3.6f * s, 3.2f * s, GroundY, 11.2f * s, yaw, 1, roof);
                    AddTower(b, x - 4.2f * s, z - 3.6f * s, 3.2f * s, GroundY, 11.2f * s, yaw, 1, roof);
                    AddTower(b, x + 4.2f * s, z - 3.6f * s, 3.2f * s, GroundY, 11.2f * s, yaw, 1, roof);
                    b.AddBox(x, z - 4.5f * s, 2.2f * s, 0.4f, GroundY, 3.2f * s, yaw, AccentWood, 5);
                    break;
                case "gatehouse":
                    AddTower(b, x - 3.4f * s, z, 3.2f * s, GroundY, 8.8f * s, yaw, 1, roof);
                    AddTower(b, x + 3.4f * s, z, 3.2f * s, GroundY, 8.8f * s, yaw, 1, roof);
                    b.AddBox(x, z, 4.8f * s, 2.6f * s, GroundY + 4.8f * s, 1.6f * s, yaw, StoneWall, 1);
                    b.AddBox(x, z - 1.4f * s, 2.0f * s, 0.4f, GroundY, 4.4f * s, yaw, AccentWood, 5);
                    break;
                case "townhall":
                    b.AddBox(x, z, 8.6f * s, 7.4f * s, GroundY, 6.4f * s, yaw, StoneWall, 1);
                    AddRoof(b, x, z, 9.0f * s, 8.0f * s, GroundY + 6.4f * s, yaw, true, s);
                    b.AddBox(x + 1.8f * s, z + 0.8f * s, 3.2f * s, 3.2f * s, GroundY + 6.4f * s, 5.6f * s, yaw, StoneWall, 1);
                    b.AddGableRoof(x + 1.8f * s, z + 0.8f * s, 3.8f * s, 3.8f * s, GroundY + 12.0f * s, 2.4f * s, yaw, RoofSlate, 4);
                    b.AddBox(x - 2.2f * s, z - 3.8f * s, 1.6f * s, 0.4f, GroundY, 3.6f * s, yaw, AccentWood, 5);
                    break;
                case "temple":
                    b.AddBox(x, z, 7.0f * s, 8.8f * s, GroundY, 7.2f * s, yaw, StoneWall, 1);
                    b.AddGableRoof(x, z, 7.8f * s, 9.6f * s, GroundY + 7.2f * s, 2.6f * s, yaw, RoofTerracotta, 4);
                    b.AddBox(x, z + 2.8f * s, 2.4f * s, 2.4f * s, GroundY + 7.2f * s, 5.6f * s, yaw, StoneWall, 1);
                    b.AddGableRoof(x, z + 2.8f * s, 2.8f * s, 2.8f * s, GroundY + 12.8f * s, 2.6f * s, yaw, RoofSlate, 4);
                    b.AddBox(x, z - 4.5f * s, 1.8f * s, 0.5f, GroundY, 4.0f * s, yaw, AccentWood, 5);
                    break;
                case "barracks":
                    b.AddBox(x, z, 9.2f * s, 4.8f * s, GroundY, 3.8f * s, yaw, StoneWall, 1);
                    AddRoof(b, x, z, 9.8f * s, 5.4f * s, GroundY + 3.8f * s, yaw, true, s);
                    for (int k = 0; k < 3; k++) b.AddBox(x - 3f * s + k * 3f * s, z - 2.5f * s, 0.9f * s, 0.3f, GroundY + 1.4f * s, 1.2f * s, yaw, AccentWood, 5);
                    break;
                case "school":
                    b.AddBox(x, z, 7.6f * s, 6.0f * s, GroundY, 5.0f * s, yaw, BrickWall, 2);
                    AddRoof(b, x, z, 8.2f * s, 6.6f * s, GroundY + 5.0f * s, yaw, false, s);
                    b.AddBox(x + 2.4f * s, z + 1.8f * s, 0.9f * s, 0.9f * s, GroundY + 5.0f * s, 3.0f * s, yaw, StoneWall, 1);
                    break;
                case "infirmary":
                    b.AddBox(x, z, 6.8f * s, 5.6f * s, GroundY, 4.4f * s, yaw, wall, wallCat);
                    AddRoof(b, x, z, 7.4f * s, 6.2f * s, GroundY + 4.4f * s, yaw, false, s);
                    b.AddBox(x - 2.2f * s, z + 1.4f * s, 0.8f * s, 0.8f * s, GroundY + 4.4f * s, 2.6f * s, yaw, StoneWall, 1);
                    AddTimberBeams(b, x, z, 6.4f * s, 5.2f * s, GroundY, 4.2f * s, yaw, s);
                    break;
                case "graveyard":
                    b.AddBox(x, z + 2.8f * s, 6.4f * s, 0.4f, GroundY, 1.1f * s, yaw, StoneWall, 1);
                    b.AddBox(x, z - 2.8f * s, 6.4f * s, 0.4f, GroundY, 1.1f * s, yaw, StoneWall, 1);
                    b.AddBox(x - 3.0f * s, z, 0.4f, 6.0f * s, GroundY, 1.1f * s, yaw, StoneWall, 1);
                    b.AddBox(x + 3.0f * s, z, 0.4f, 6.0f * s, GroundY, 1.1f * s, yaw, StoneWall, 1);
                    for (int k = 0; k < 4; k++) b.AddBox(x - 1.8f * s + k * 1.2f * s, z + ((k % 2 == 0) ? 0.7f : -0.7f) * s, 0.65f * s, 0.35f, GroundY, 1.2f * s, yaw, PlasterWall, 3);
                    break;
                case "wellhouse":
                    b.AddBox(x, z, 3.2f * s, 3.2f * s, GroundY, 1.3f * s, yaw, StoneWall, 1);
                    b.AddBox(x - 1.3f * s, z, 0.4f, 0.4f, GroundY + 1.3f * s, 2.8f * s, yaw, AccentWood, 5);
                    b.AddBox(x + 1.3f * s, z, 0.4f, 0.4f, GroundY + 1.3f * s, 2.8f * s, yaw, AccentWood, 5);
                    b.AddGableRoof(x, z, 4.2f * s, 4.0f * s, GroundY + 4.1f * s, 1.6f * s, yaw, RoofTerracotta, 4);
                    break;
                case "sharedwell":
                    b.AddBox(x, z, 2.6f * s, 2.6f * s, GroundY, 1.2f * s, yaw, StoneWall, 1);
                    b.AddBox(x + 1.0f * s, z, 0.35f, 0.35f, GroundY + 1.2f * s, 2.2f * s, yaw, AccentWood, 5);
                    break;
                case "market":
                    b.AddBox(x, z, 5.2f * s, 3.0f * s, GroundY, 2.2f * s, yaw, WoodWall, 0);
                    b.AddGableRoof(x, z, 6.2f * s, 3.8f * s, GroundY + 2.2f * s, 1.0f * s, yaw, AccentVermilion, 5);
                    b.AddBox(x - 2.4f * s, z - 1.4f * s, 0.3f, 0.3f, GroundY, 2.6f * s, yaw, AccentWood, 5);
                    b.AddBox(x + 2.4f * s, z - 1.4f * s, 0.3f, 0.3f, GroundY, 2.6f * s, yaw, AccentWood, 5);
                    break;
                case "tavern":
                    b.AddBox(x, z, 5.8f * s, 5.8f * s, GroundY, 4.6f * s, yaw, wall, wallCat);
                    AddRoof(b, x, z, 6.4f * s, 6.4f * s, GroundY + 4.6f * s, yaw, false, s);
                    AddTimberBeams(b, x, z, 5.4f * s, 5.4f * s, GroundY, 4.4f * s, yaw, s);
                    b.AddBox(x + 3.1f * s, z - 1.8f * s, 1.0f * s, 0.25f, GroundY + 3.0f * s, 1.0f * s, yaw, AccentVermilion, 5);
                    break;
                case "inn":
                    b.AddBox(x, z, 6.4f * s, 4.8f * s, GroundY, 4.6f * s, yaw, wall, wallCat);
                    AddRoof(b, x, z, 7.0f * s, 5.4f * s, GroundY + 4.6f * s, yaw, false, s);
                    b.AddBox(x + 3.8f * s, z - 1.0f * s, 3.0f * s, 3.8f * s, GroundY, 3.2f * s, yaw, WoodWall, 0);
                    AddRoof(b, x + 3.8f * s, z - 1.0f * s, 3.4f * s, 4.2f * s, GroundY + 3.2f * s, yaw, true, s);
                    break;
                case "warehouse":
                    b.AddBox(x, z, 8.8f * s, 6.8f * s, GroundY, 6.0f * s, yaw, wall, wallCat);
                    AddRoof(b, x, z, 9.4f * s, 7.4f * s, GroundY + 6.0f * s, yaw, true, s);
                    b.AddBox(x, z - 3.5f * s, 2.8f * s, 0.5f, GroundY, 4.6f * s, yaw, AccentWood, 5);
                    break;
                case "smithy":
                    b.AddBox(x, z, 6.2f * s, 5.2f * s, GroundY, 4.0f * s, yaw, StoneWall, 1);
                    AddRoof(b, x, z, 6.8f * s, 5.8f * s, GroundY + 4.0f * s, yaw, true, s);
                    b.AddBox(x - 2.0f * s, z + 1.4f * s, 1.0f * s, 1.0f * s, GroundY + 4.0f * s, 3.4f * s, yaw, StoneWall, 1);
                    b.AddBox(x, z - 2.7f * s, 1.8f * s, 0.4f, GroundY, 2.5f * s, yaw, AccentWood, 5);
                    break;
                case "workshop":
                    b.AddBox(x, z, 6.0f * s, 5.0f * s, GroundY, 4.0f * s, yaw, WoodWall, 0);
                    AddRoof(b, x, z, 6.6f * s, 5.6f * s, GroundY + 4.0f * s, yaw, false, s);
                    AddTimberBeams(b, x, z, 5.6f * s, 4.6f * s, GroundY, 3.8f * s, yaw, s);
                    b.AddBox(x + 1.8f * s, z + 1.4f * s, 0.8f * s, 0.8f * s, GroundY + 4.0f * s, 2.8f * s, yaw, BrickWall, 2);
                    break;
                case "sawmill":
                    b.AddBox(x, z, 6.8f * s, 4.8f * s, GroundY, 3.6f * s, yaw, WoodWall, 0);
                    AddRoof(b, x, z, 7.4f * s, 5.4f * s, GroundY + 3.6f * s, yaw, false, s);
                    b.AddBox(x - 2.6f * s, z - 2.2f * s, 2.2f * s, 1.0f * s, GroundY, 1.0f * s, yaw, AccentWood, 5);
                    b.AddBox(x + 2.6f * s, z - 2.2f * s, 2.2f * s, 1.0f * s, GroundY, 1.0f * s, yaw, AccentWood, 5);
                    break;
                case "watermill":
                    b.AddBox(x, z, 5.6f * s, 4.8f * s, GroundY, 4.8f * s, yaw, WoodWall, 0);
                    AddRoof(b, x, z, 6.2f * s, 5.4f * s, GroundY + 4.8f * s, yaw, false, s);
                    b.AddBox(x - 3.4f * s, z, 0.7f * s, 3.2f * s, GroundY + 1.3f * s, 3.2f * s, yaw, AccentWood, 5);
                    b.AddBox(x - 3.8f * s, z, 0.4f, 0.6f * s, GroundY + 1.2f * s, 3.5f * s, yaw, AccentWood, 5);
                    break;
                case "mill":
                    b.AddBox(x, z, 4.0f * s, 4.0f * s, GroundY, 7.2f * s, yaw, wall, wallCat);
                    b.AddGableRoof(x, z, 4.6f * s, 4.6f * s, GroundY + 7.2f * s, 1.8f * s, yaw, roof, 4);
                    b.AddBox(x, z, 7.4f * s, 0.35f * s, GroundY + 5.8f * s, 0.5f * s, yaw + 20f, AccentWood, 5);
                    b.AddBox(x, z, 0.35f * s, 7.4f * s, GroundY + 5.8f * s, 0.5f * s, yaw + 20f, AccentWood, 5);
                    break;
                case "woodshed":
                    b.AddBox(x, z, 5.2f * s, 4.0f * s, GroundY, 2.2f * s, yaw, WoodWall, 0);
                    b.AddGableRoof(x, z, 5.8f * s, 4.6f * s, GroundY + 2.2f * s, 1.2f * s, yaw, RoofTerracotta, 4);
                    break;
                case "stable":
                    b.AddBox(x - 0.6f * s, z + 0.6f * s, 4.8f * s, 3.4f * s, GroundY, 2.6f * s, yaw, WoodWall, 0);
                    b.AddGableRoof(x - 0.6f * s, z + 0.6f * s, 5.4f * s, 4.0f * s, GroundY + 2.6f * s, 1.2f * s, yaw, RoofTerracotta, 4);
                    b.AddBox(x + 2.6f * s, z - 1.6f * s, 1.8f * s, 0.3f, GroundY, 1.1f * s, yaw, AccentWood, 5);
                    b.AddBox(x + 3.4f * s, z - 1.6f * s, 0.3f, 1.4f * s, GroundY, 1.1f * s, yaw, AccentWood, 5);
                    break;
                case "farm":
                    b.AddBox(x - 1.4f * s, z + 0.8f * s, 4.6f * s, 3.8f * s, GroundY, 3.2f * s, yaw, WoodWall, 0);
                    AddRoof(b, x - 1.4f * s, z + 0.8f * s, 5.2f * s, 4.4f * s, GroundY + 3.2f * s, yaw, false, s);
                    for (int k = 0; k < 3; k++) b.AddBox(x + 0.2f * s, z + 2.0f * s - k * 1.1f * s, 5.0f * s, 0.45f, GroundY + 0.05f, 0.25f, yaw, new Color(0.64f, 0.68f, 0.42f, 1f), 3);
                    break;
                case "pasture":
                    b.AddBox(x - 1.6f * s, z + 0.8f * s, 3.2f * s, 2.6f * s, GroundY, 1.8f * s, yaw, WoodWall, 0);
                    b.AddGableRoof(x - 1.6f * s, z + 0.8f * s, 3.8f * s, 3.2f * s, GroundY + 1.8f * s, 1.0f * s, yaw, RoofTerracotta, 4);
                    for (int k = 0; k < 4; k++) b.AddBox(x + 2.2f * s, z - 1.8f * s + k * 1.2f * s, 0.28f, 0.28f, GroundY, 1.3f * s, yaw, AccentWood, 5);
                    break;
                case "pier":
                    b.AddBox(x, z, 4.8f * s, 2.0f * s, GroundY - 0.4f, 0.55f, yaw, WoodWall, 0);
                    b.AddBox(x - 1.8f * s, z, 0.4f, 0.4f, GroundY - 1.6f, 2.4f * s, yaw, AccentWood, 5);
                    b.AddBox(x + 1.8f * s, z, 0.4f, 0.4f, GroundY - 1.6f, 2.4f * s, yaw, AccentWood, 5);
                    break;
                case "dock":
                    b.AddBox(x, z, 6.4f * s, 2.8f * s, GroundY - 0.3f, 0.6f, yaw, WoodWall, 0);
                    b.AddBox(x - 2.2f * s, z + 0.8f * s, 0.4f, 0.4f, GroundY - 1.5f, 2.5f * s, yaw, AccentWood, 5);
                    b.AddBox(x + 2.2f * s, z + 0.8f * s, 0.4f, 0.4f, GroundY - 1.5f, 2.5f * s, yaw, AccentWood, 5);
                    b.AddBox(x, z - 0.4f * s, 1.6f * s, 1.2f * s, GroundY + 0.3f * s, 1.0f * s, yaw, BrickWall, 2);
                    break;
                case "sluice":
                    b.AddBox(x - 1.8f * s, z, 1.6f * s, 2.2f * s, GroundY, 3.8f * s, yaw, StoneWall, 1);
                    b.AddBox(x + 1.8f * s, z, 1.6f * s, 2.2f * s, GroundY, 3.8f * s, yaw, StoneWall, 1);
                    b.AddBox(x, z, 2.4f * s, 0.6f * s, GroundY + 2.0f * s, 1.3f * s, yaw, AccentWood, 5);
                    break;
                case "tenement":
                    b.AddBox(x, z, 5.2f * s, 5.8f * s, GroundY, 6.4f * s, yaw, wall, wallCat);
                    AddRoof(b, x, z, 5.8f * s, 6.4f * s, GroundY + 6.4f * s, yaw, false, s);
                    AddTimberBeams(b, x, z, 4.8f * s, 5.4f * s, GroundY, 6.2f * s, yaw, s);
                    b.AddBox(x, z - 3.0f * s, 4.6f * s, 0.25f, GroundY + 2.8f * s, 0.25f, yaw, AccentWood, 5);
                    break;
                case "merchanthouse":
                    b.AddBox(x, z, 6.6f * s, 6.4f * s, GroundY, 5.6f * s, yaw, BrickWall, 2);
                    AddRoof(b, x, z, 7.2f * s, 7.0f * s, GroundY + 5.6f * s, yaw, false, s);
                    b.AddBox(x, z - 3.3f * s, 4.4f * s, 1.0f * s, GroundY + 2.9f * s, 0.5f, yaw, AccentVermilion, 5);
                    b.AddBox(x - 2.2f * s, z - 3.5f * s, 0.25f, 0.25f, GroundY + 2.9f * s, 1.2f * s, yaw, AccentWood, 5);
                    break;
                case "tradinghouse":
                    b.AddBox(x, z, 6.6f * s, 6.0f * s, GroundY, 5.4f * s, yaw, BrickWall, 2);
                    AddRoof(b, x, z, 7.2f * s, 6.6f * s, GroundY + 5.4f * s, yaw, true, s);
                    b.AddBox(x + 2.0f * s, z + 0.6f * s, 2.2f * s, 2.2f * s, GroundY + 5.4f * s, 3.2f * s, yaw, BrickWall, 2);
                    b.AddGableRoof(x + 2.0f * s, z + 0.6f * s, 2.6f * s, 2.6f * s, GroundY + 8.6f * s, 1.6f * s, yaw, RoofSlate, 4);
                    break;
                default: // house and any fallback
                    b.AddBox(x, z, 5.2f * s, 5.8f * s, GroundY, 4.0f * s, yaw, wall, wallCat);
                    AddRoof(b, x, z, 5.8f * s, 6.4f * s, GroundY + 4.0f * s, yaw, false, s);
                    AddTimberBeams(b, x, z, 4.8f * s, 5.4f * s, GroundY, 3.8f * s, yaw, s);
                    break;
            }
        }

        private static void AddTower(GeometryBuilder b, float x, float z, float size, float y0, float top, float yaw, int wallCat, Color roof)
        {
            b.AddBox(x, z, size, size, y0, top - y0, yaw, StoneWall, wallCat);
            b.AddGableRoof(x, z, size * 1.2f, size * 1.2f, top, 1.8f, yaw, roof, 4);
        }

        private static void AddFarBuilding(GeometryBuilder b, MedievalParcelPose pose, MedievalBuildingSnapshot bld, string family)
        {
            float x = pose.X, z = pose.Z, yaw = pose.AngleDeg, s = pose.Scale;
            int wallCat = WallCategory(bld.Material);
            Color wall = WallColor(bld.Material);
            Color roof = string.Equals(bld.Material, "stone", StringComparison.Ordinal) ? RoofSlate : RoofTerracotta;
            float h;
            float w;
            float d;
            switch (family)
            {
                case "castle": h = 9.0f; w = 9.4f; d = 8.4f; break;
                case "temple": h = 8.4f; w = 6.8f; d = 8.2f; break;
                case "civic": h = 5.4f; w = 7.2f; d = 5.8f; break;
                case "warehouse": h = 5.8f; w = 8.6f; d = 6.4f; break;
                case "merchant": h = 5.2f; w = 6.4f; d = 5.8f; break;
                case "workshop": h = 4.6f; w = 6.0f; d = 5.0f; break;
                case "farm": h = 2.8f; w = 5.8f; d = 5.4f; break;
                case "pier": h = 1.2f; w = 5.2f; d = 2.4f; break;
                default: h = 4.2f; w = 5.2f; d = 5.6f; break;
            }
            b.AddBox(x, z, w * s, d * s, GroundY, h * s, yaw, wall, wallCat);
            b.AddGableRoof(x, z, w * 1.1f * s, d * 1.1f * s, GroundY + h * s, 1.8f * s, yaw, roof, 4);
        }
    }
}
