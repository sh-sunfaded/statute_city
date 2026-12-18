using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using StatuteCity.Core;
using Xunit;

namespace StatuteCity.Core.Tests
{
    public class MedievalCityGeneratorTests
    {
        private static string Fixture(string name)
        {
            return File.ReadAllText(Path.Combine(TestSupport.RepoRoot, "tests", "StatuteCity.Core.Tests", "Fixtures", name), new UTF8Encoding(false));
        }

        private static MedievalCoreData LoadData()
        {
            var r = MedievalCoreData.FromJson(Fixture("medieval-balance.json"), Fixture("medieval-districts.json"));
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        // A3 uses the existing canonical JSON writer as a temporary snapshot; A4 switches this to MedievalStateSerializer.
        private static string Snapshot(MedievalState s)
        {
            var sb = new StringBuilder();
            sb.Append("seed=").Append(s.Seed.ToString(CultureInfo.InvariantCulture)).Append('|');
            sb.Append("turn=").Append(s.Turn.ToString(CultureInfo.InvariantCulture)).Append('|');
            for (int i = 0; i < s.Districts.Count; i++)
            {
                MedievalDistrict d = s.Districts[i];
                sb.Append("D:").Append(d.Id).Append(':').Append(d.Role).Append(':').Append(d.Population.ToString(CultureInfo.InvariantCulture));
                sb.Append(':').Append(d.LandValue.ToString(CultureInfo.InvariantCulture)).Append('|');
            }
            for (int i = 0; i < s.Parcels.Count; i++)
            {
                MedievalParcel p = s.Parcels[i];
                sb.Append("P:").Append(p.Id).Append(':').Append(p.BuildingId ?? "").Append('|');
            }
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                MedievalBuilding b = s.Buildings[i];
                sb.Append("B:").Append(b.Id).Append(':').Append(b.Material).Append(':').Append(b.Use).Append(':');
                sb.Append(b.Condition.ToString(CultureInfo.InvariantCulture)).Append('|');
            }
            for (int i = 0; i < s.Roads.Count; i++)
            {
                MedievalRoadEdge e = s.Roads[i];
                sb.Append("R:").Append(e.Id).Append(':').Append(e.From).Append(':').Append(e.To).Append(':');
                sb.Append(e.Distance.ToString(CultureInfo.InvariantCulture)).Append(':').Append(e.Capacity.ToString(CultureInfo.InvariantCulture));
                sb.Append(':').Append(e.IsBridge ? "1" : "0").Append('|');
            }
            for (int i = 0; i < s.WaterNodes.Count; i++)
            {
                MedievalWaterNode n = s.WaterNodes[i];
                sb.Append("W:").Append(n.Id).Append(':').Append(n.DistrictId).Append(':').Append(n.Kind).Append(':');
                sb.Append(n.Supply.ToString(CultureInfo.InvariantCulture)).Append(':').Append(n.Pollution.ToString(CultureInfo.InvariantCulture));
                for (int u = 0; u < n.Upstream.Count; u++) sb.Append(',').Append(n.Upstream[u]);
                sb.Append('|');
            }
            return sb.ToString();
        }

        private static MedievalState Gen(MedievalCoreData data, int seed)
        {
            var r = MedievalCityGenerator.Generate(data, seed);
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        [Fact]
        public void SameSeed_ProducesIdenticalCity()
        {
            MedievalCoreData data = LoadData();
            MedievalState a = Gen(data, 4242);
            MedievalState b = Gen(data, 4242);
            Assert.Equal(Snapshot(a), Snapshot(b));
            Assert.Equal(MedievalConstants.RulesetId, a.RulesetId);
            Assert.Equal(MedievalConstants.StateVersion, a.StateVersion);
            Assert.Equal(240, a.Buildings.Count);

            MedievalState other = Gen(data, 4243);
            Assert.Equal(240, other.Buildings.Count);
            Assert.Equal(144, EmptyParcels(other));
            Assert.NotEqual(Snapshot(a), Snapshot(other));
            // The district structure is the same; only generation parameters driven by the seed differ.
            Assert.Equal(a.Districts.Count, other.Districts.Count);
            for (int i = 0; i < a.Districts.Count; i++)
            {
                Assert.Equal(a.Districts[i].Id, other.Districts[i].Id);
                Assert.Equal(a.Districts[i].Role, other.Districts[i].Role);
                Assert.Equal(a.Districts[i].Population, other.Districts[i].Population);
                Assert.Equal(a.Districts[i].LandValue, other.Districts[i].LandValue);
            }
        }

        [Fact]
        public void InitialCity_Has240BuildingsAnd144EmptyParcels()
        {
            MedievalCoreData data = LoadData();
            MedievalState s = Gen(data, 4242);
            Assert.Equal(8, s.Districts.Count);
            Assert.Equal(384, s.Parcels.Count);
            Assert.Equal(240, s.Buildings.Count);
            Assert.Equal(144, EmptyParcels(s));
            foreach (MedievalDistrict d in s.Districts)
            {
                int parcels = 0, occupied = 0;
                for (int i = 0; i < s.Parcels.Count; i++)
                {
                    if (!string.Equals(s.Parcels[i].DistrictId, d.Id, StringComparison.Ordinal)) continue;
                    parcels++;
                    if (!string.IsNullOrEmpty(s.Parcels[i].BuildingId)) occupied++;
                }
                Assert.Equal(48, parcels);
                Assert.Equal(30, occupied);
                Assert.Equal(18, parcels - occupied);
            }
            // One building per parcel and unique IDs.
            var parcelIds = new HashSet<string>(StringComparer.Ordinal);
            var buildingIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (MedievalParcel p in s.Parcels)
            {
                Assert.True(parcelIds.Add(p.Id));
                if (string.IsNullOrEmpty(p.BuildingId)) continue;
                Assert.True(buildingIds.Add(p.BuildingId));
                MedievalBuilding b = s.FindBuilding(p.BuildingId);
                Assert.NotNull(b);
                Assert.Equal(p.Id, b.ParcelId);
            }
            Assert.Equal(s.Buildings.Count, buildingIds.Count);
            // Generated features: roads, at least one bridge, wells and channels, landmark buildings.
            Assert.NotEmpty(s.Roads);
            bool bridge = false;
            foreach (MedievalRoadEdge e in s.Roads) if (e.IsBridge) bridge = true;
            Assert.True(bridge);
            bool well = false, channel = false;
            foreach (MedievalWaterNode n in s.WaterNodes)
            {
                if (string.Equals(n.Kind, "well", StringComparison.Ordinal)) well = true;
                if (string.Equals(n.Kind, "channel", StringComparison.Ordinal)) channel = true;
            }
            Assert.True(well);
            Assert.True(channel);
            bool market = false, castle = false;
            foreach (MedievalBuilding b in s.Buildings)
            {
                if (string.Equals(b.Type, "market", StringComparison.Ordinal)) market = true;
                if (string.Equals(b.Type, "castle", StringComparison.Ordinal)) castle = true;
            }
            Assert.True(market);
            Assert.True(castle);
        }

        [Fact]
        public void BuildingIds_AreStableWhenGenerationOrderChanges()
        {
            MedievalCoreData data = LoadData();
            MedievalState normal = Gen(data, 4242);
            var reversed = new MedievalCoreData
            {
                Balance = data.Balance,
                DistrictConfigs = (MedievalDistrictConfig[])data.DistrictConfigs.Clone(),
            };
            Array.Reverse(reversed.DistrictConfigs);
            MedievalState other = Gen(reversed, 4242);
            Assert.Equal(Snapshot(normal), Snapshot(other));

            // Every building ID is district-id/parcel-id/building-type from its position and use.
            foreach (MedievalBuilding b in normal.Buildings)
            {
                MedievalParcel p = normal.FindParcel(b.ParcelId);
                Assert.NotNull(p);
                Assert.Equal(b.DistrictId, p.DistrictId);
                string local = "p" + p.Col.ToString("00", CultureInfo.InvariantCulture) + "-" + p.Row.ToString("00", CultureInfo.InvariantCulture);
                string expected = b.DistrictId + "/" + local + "/" + b.Type;
                Assert.Equal(expected, b.Id);
            }
        }

        private static int EmptyParcels(MedievalState s)
        {
            int n = 0;
            for (int i = 0; i < s.Parcels.Count; i++) if (string.IsNullOrEmpty(s.Parcels[i].BuildingId)) n++;
            return n;
        }
    }
}
