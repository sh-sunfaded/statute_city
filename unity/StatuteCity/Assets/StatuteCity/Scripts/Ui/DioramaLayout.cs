using System.Collections.Generic;
using System.Globalization;

namespace StatuteCity.Game.Ui
{
    /// <summary>One parcel of a zone (the reference ParcelMapper's site and angle, on Statute City's three zone plates).</summary>
    public sealed class DioramaParcel
    {
        public float X;
        public float Z;
        public float AngleDeg;
        public float Scale;
    }

    public sealed class DioramaRoad
    {
        public float X;
        public float Z;
        public float W;
        public float D;
        public float AngleDeg;
    }

    public sealed class DioramaRiverPoint
    {
        public float X;
        public float Z;
        public float Width;
    }

    public sealed class DioramaPlan
    {
        public readonly DioramaParcel[][] Parcels = new DioramaParcel[3][];
        public readonly List<DioramaRoad> Roads = new List<DioramaRoad>();
        public readonly List<DioramaRiverPoint> River = new List<DioramaRiverPoint>();
    }

    /// <summary>
    /// Deterministic layout of the terrain model, ported from the previous game (imperial-decree, author's own code):
    /// the twelve parcels of each zone (ParcelMapper / BuildingLayout, hash jitter and rotation), the roads between the
    /// zones and along the front and back (RoadRouter), and the meandering waterway (terrain/Hydrology). The pseudo-3D
    /// painter's algorithm is not needed in Unity, so only the layout is carried over. Presentation only.
    /// </summary>
    public static class DioramaLayout
    {
        public const int ZoneCount = 3;
        public const int ParcelsPerZone = 12;   // 3 columns x 4 rows, as in the previous map's parcels
        public const int Cols = 3;
        public const int Rows = 4;

        public const float PlinthW = 380f, PlinthD = 400f, PlinthH = 14f;
        public const float LandW = 360f, LandD = 380f, LandY = 14f, LandT = 4f;
        public const float ZoneW = 92f, ZoneGap = 12f, ZoneDepth = 340f, ZoneZ = 5f;
        public const float ZoneFrontZ = ZoneZ - ZoneDepth * 0.5f;   // -165
        public const float ZoneBackZ = ZoneZ + ZoneDepth * 0.5f;    // 175
        public const float ZoneY = LandY + LandT;                   // 18
        public const float ZoneT = 4f;                              // plate thickness
        public const float ZoneTop = ZoneY + ZoneT;                 // 22: buildings stand here
        public const float RoadT = 2.5f;
        public const float WaterT = 2.5f;
        public const float WaterX0 = 136f, WaterW = 44f;
        public const float BuildFrontZ = -152f, BuildBackZ = 135f;
        public const float LabelZ = 158f;
        public static readonly float[] ZoneCenterX = { -126f, -22f, 82f };
        private const float RiverZ = 182f;

        public static DioramaPlan Build(uint seed)
        {
            var plan = new DioramaPlan();
            string saveId = seed.ToString(CultureInfo.InvariantCulture);
            for (int z = 0; z < ZoneCount; z++)
            {
                plan.Parcels[z] = MapParcels(saveId, z);
            }
            RouteRoads(plan);
            GenerateRiver(plan, seed);
            return plan;
        }

        /// <summary>The 3x4 parcels of one zone: hash-jittered sites and rotations inside each cell.</summary>
        private static DioramaParcel[] MapParcels(string saveId, int zone)
        {
            var parcels = new DioramaParcel[ParcelsPerZone];
            float cellW = ZoneW / Cols;
            float cellD = (BuildBackZ - BuildFrontZ) / Rows;
            for (int k = 0; k < ParcelsPerZone; k++)
            {
                int col = k % Cols;
                int row = k / Cols;
                float cx = ZoneCenterX[zone] + (col - (Cols - 1) * 0.5f) * cellW;
                float cz = BuildFrontZ + (row + 0.5f) * cellD;
                uint state = DioramaPrng.SeedFor(saveId + ":building:" + (zone * 100 + k).ToString(CultureInfo.InvariantCulture));
                var p = new DioramaParcel
                {
                    X = cx + DioramaPrng.Range(ref state, -1.1f, 1.1f),
                    Z = cz + DioramaPrng.Range(ref state, -2.2f, 2.2f),
                    AngleDeg = DioramaPrng.Range(ref state, -6f, 6f),
                    Scale = DioramaPrng.Range(ref state, 0.94f, 1.04f),
                };
                parcels[k] = p;
            }
            return parcels;
        }

        /// <summary>Main roads: lanes between the zones, the front avenue and the back lane before the label strip.</summary>
        private static void RouteRoads(DioramaPlan plan)
        {
            for (int z = 0; z < ZoneCount - 1; z++)
            {
                float x = (ZoneCenterX[z] + ZoneCenterX[z + 1]) * 0.5f;
                plan.Roads.Add(new DioramaRoad { X = x, Z = ZoneZ, W = ZoneGap, D = ZoneDepth, AngleDeg = 0f });
            }
            float avenueX = (-LandW * 0.5f + 8f + WaterX0) * 0.5f;
            float avenueW = (WaterX0 - (-LandW * 0.5f + 8f));
            plan.Roads.Add(new DioramaRoad { X = avenueX, Z = ZoneFrontZ - 9f, W = avenueW, D = 10f, AngleDeg = 0f });
            plan.Roads.Add(new DioramaRoad { X = avenueX, Z = BuildBackZ + 7f, W = avenueW, D = 5f, AngleDeg = 0f });
        }

        /// <summary>A meandering river along the back edge that joins the water strip on the right (hash-seeded).</summary>
        private static void GenerateRiver(DioramaPlan plan, uint seed)
        {
            uint state = DioramaPrng.DeriveSeed(DioramaPrng.SeedFor("hydrology:" + seed.ToString(CultureInfo.InvariantCulture)), 7);
            float phase = DioramaPrng.Range(ref state, 0f, 6.283f);
            float amp = DioramaPrng.Range(ref state, 2.2f, 3.6f);
            float baseWidth = DioramaPrng.Range(ref state, 6.5f, 8.5f);
            const int steps = 12;
            float x0 = -LandW * 0.5f + 8f;
            float x1 = WaterX0 + 6f;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float x = x0 + (x1 - x0) * t;
                float z = RiverZ + (float)System.Math.Sin(t * System.Math.PI * 1.7f + phase) * amp
                          + DioramaPrng.Range(ref state, -0.7f, 0.7f);
                float w = baseWidth * (0.8f + 0.25f * (float)System.Math.Sin(t * System.Math.PI * 2.3f + phase * 0.5f));
                plan.River.Add(new DioramaRiverPoint { X = x, Z = z, Width = w });
            }
        }
    }
}
