using System.Globalization;
using StatuteCity.Core;

namespace StatuteCity.Game.Ui
{
    public struct MedievalMapBounds
    {
        public float MinX;
        public float MaxX;
        public float MinZ;
        public float MaxZ;

        public float Width { get { return MaxX - MinX; } }
        public float Depth { get { return MaxZ - MinZ; } }
        public float CenterX { get { return (MinX + MaxX) * 0.5f; } }
        public float CenterZ { get { return (MinZ + MaxZ) * 0.5f; } }
        public bool Contains(float x, float z) { return x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ; }

        public MedievalMapBounds Inflate(float amount)
        {
            return new MedievalMapBounds { MinX = MinX - amount, MaxX = MaxX + amount, MinZ = MinZ - amount, MaxZ = MaxZ + amount };
        }
    }

    public sealed class MedievalParcelPose
    {
        public float X;
        public float Z;
        public float AngleDeg;
        public float Scale;
    }

    /// <summary>
    /// Pure functions for the logical map layout (plan B task B1): district and parcel coordinates, district boundaries,
    /// city camera bounds and parcel poses are computed only from logical IDs and approved constants. No seed, no core PRNG
    /// state, no mutable state and no dependency on input enumeration order. Presentation only.
    /// </summary>
    public static class MedievalMapLayout
    {
        public const int ParcelCols = MedievalConstants.ParcelCols;   // 8
        public const int ParcelRows = MedievalConstants.ParcelRows;   // 6
        public const float ParcelCellW = 11f;
        public const float ParcelCellD = 13f;
        public const float DistrictGapX = 18f;
        public const float DistrictGapZ = 24f;
        public const float DistrictBlockW = ParcelCols * ParcelCellW;   // 88
        public const float DistrictBlockD = ParcelRows * ParcelCellD;  // 78
        public const float CityWidth = MedievalConstants.DistrictCols * DistrictBlockW + (MedievalConstants.DistrictCols - 1) * DistrictGapX; // 406
        public const float CityDepth = MedievalConstants.DistrictRows * DistrictBlockD + (MedievalConstants.DistrictRows - 1) * DistrictGapZ; // 180

        public static readonly string[] DistrictIds =
        {
            "castle", "market", "artisan", "residential",
            "riverside", "temple", "farm", "outer",
        };

        public static readonly string[] DistrictNamesJa =
        {
            "城下", "市場", "職人町", "住宅町",
            "河岸", "寺町", "農地", "外町",
        };

        public static int DistrictIndex(string id)
        {
            for (int i = 0; i < DistrictIds.Length; i++)
            {
                if (string.Equals(DistrictIds[i], id, System.StringComparison.Ordinal)) return i;
            }
            return -1;
        }

        public static MedievalMapBounds CityBounds
        {
            get { return new MedievalMapBounds { MinX = -CityWidth * 0.5f, MaxX = CityWidth * 0.5f, MinZ = -CityDepth * 0.5f, MaxZ = CityDepth * 0.5f }; }
        }

        public static MedievalMapBounds DistrictBounds(string districtId)
        {
            int index = DistrictIndex(districtId);
            if (index < 0) return new MedievalMapBounds();
            int col = index % MedievalConstants.DistrictCols;
            int row = index / MedievalConstants.DistrictCols;
            float x0 = -CityWidth * 0.5f + col * (DistrictBlockW + DistrictGapX);
            float z0 = CityDepth * 0.5f - (row * (DistrictBlockD + DistrictGapZ) + DistrictBlockD);
            return new MedievalMapBounds { MinX = x0, MaxX = x0 + DistrictBlockW, MinZ = z0, MaxZ = z0 + DistrictBlockD };
        }

        public static void DistrictCenter(string districtId, out float x, out float z)
        {
            MedievalMapBounds b = DistrictBounds(districtId);
            x = b.CenterX;
            z = b.CenterZ;
        }

        public static string CategoryOf(string districtId)
        {
            switch (districtId)
            {
                case "castle": return "administrative";
                case "market": return "economy";
                case "artisan": return "workshop";
                case "residential": return "housing";
                case "riverside": return "water";
                case "temple": return "social";
                case "farm": return "farm";
                case "outer": return "trade";
                default: return "housing";
            }
        }

        /// <summary>FNV-1a 32-bit hash of a logical ID. Pure and independent of runtime hash codes.</summary>
        public static uint StableHash(string text)
        {
            uint hash = 2166136261u;
            if (text != null)
            {
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash = unchecked(hash * 16777619u);
                }
            }
            return hash;
        }

        /// <summary>Pure pose from a parcel logical ID ("district/pCC-RR"), independent of input order or core seed.</summary>
        public static MedievalParcelPose ParcelPose(string parcelId)
        {
            string districtId = null;
            int col = 0, row = 0;
            if (!ParseParcelId(parcelId, out districtId, out col, out row))
            {
                uint h = StableHash(parcelId ?? "");
                return new MedievalParcelPose
                {
                    X = (((h & 0xFFFF) / 65535f) - 0.5f) * CityWidth,
                    Z = ((((h >> 16) & 0xFFFF) / 65535f) - 0.5f) * CityDepth,
                    AngleDeg = 0f,
                    Scale = 1f,
                };
            }
            MedievalMapBounds b = DistrictBounds(districtId);
            float cx = b.MinX + (col + 0.5f) * ParcelCellW;
            float cz = b.MaxZ - (row + 0.5f) * ParcelCellD;
            uint ph = StableHash(parcelId);
            float jx = (((ph & 0xFF) / 255f) * 2f - 1f) * 0.75f;
            float jz = ((((ph >> 8) & 0xFF) / 255f) * 2f - 1f) * 0.85f;
            float angle = ((((ph >> 16) & 0xFF) / 255f) * 2f - 1f) * 4f;
            float scale = 0.94f + ((((ph >> 24) & 0xFF) / 255f) * 0.10f);
            return new MedievalParcelPose { X = cx + jx, Z = cz + jz, AngleDeg = angle, Scale = scale };
        }

        public static bool ParseParcelId(string parcelId, out string districtId, out int col, out int row)
        {
            districtId = null;
            col = 0;
            row = 0;
            if (string.IsNullOrEmpty(parcelId)) return false;
            int slash = parcelId.IndexOf('/');
            if (slash <= 0 || slash + 7 > parcelId.Length) return false;
            string local = parcelId.Substring(slash + 1);
            if (local.Length < 6 || local[0] != 'p' || local[3] != '-') return false;
            if (!int.TryParse(local.Substring(1, 2), NumberStyles.None, CultureInfo.InvariantCulture, out col)) return false;
            if (!int.TryParse(local.Substring(4, 2), NumberStyles.None, CultureInfo.InvariantCulture, out row)) return false;
            if (col < 0 || col >= ParcelCols || row < 0 || row >= ParcelRows) return false;
            districtId = parcelId.Substring(0, slash);
            return DistrictIndex(districtId) >= 0;
        }

        public static string ParcelIdText(string districtId, int col, int row)
        {
            return districtId + "/p" + col.ToString("00", CultureInfo.InvariantCulture) + "-" + row.ToString("00", CultureInfo.InvariantCulture);
        }

        public const float CityPitchDeg = 62f;
        public const float CityYawDeg = -18f;
        public const float MinPitchDeg = 45f;
        public const float MaxPitchDeg = 90f;
        public const float MinYawDeg = -35f;
        public const float MaxYawDeg = 35f;
        public const float CityOrthoSize = 138f;
        public const float DistrictOrthoSize = 62f;
        public const float MinOrthoSize = 48f;
        public const float MaxOrthoSize = 180f;
        public const float FarLodOrthoSize = 155f;
    }
}
