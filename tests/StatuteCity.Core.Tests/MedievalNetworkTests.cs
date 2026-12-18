using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using StatuteCity.Core;
using Xunit;

namespace StatuteCity.Core.Tests
{
    public class MedievalNetworkTests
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

        private static MedievalRoadEdge Edge(string id, string from, string to, int distance, int capacity = 100, bool bridge = false)
        {
            string a = string.CompareOrdinal(from, to) <= 0 ? from : to;
            string b = string.CompareOrdinal(from, to) <= 0 ? to : from;
            return new MedievalRoadEdge { Id = id, From = a, To = b, Distance = distance, Capacity = capacity, Toll = 0, IsBridge = bridge, BridgeIntact = true, Blocked = false };
        }

        [Fact]
        public void RoadPath_BreaksTiesByNodeId()
        {
            var edges = new List<MedievalRoadEdge>
            {
                Edge("r1", "A", "B", 10),
                Edge("r2", "B", "D", 10),
                Edge("r3", "A", "C", 10),
                Edge("r4", "C", "D", 10),
                Edge("r5", "A", "D", 20),
            };
            var p = MedievalRoadNetwork.ShortestPath(edges, "A", "D");
            Assert.True(p.IsOk, p.IsOk ? "" : p.Error.ToString());
            Assert.Equal(20, p.Value.Distance);
            Assert.Equal(new[] { "A", "B", "D" }, p.Value.Nodes);
            Assert.Equal(new[] { "r1", "r2" }, p.Value.Edges);

            edges.Reverse();
            var p2 = MedievalRoadNetwork.ShortestPath(edges, "A", "D");
            Assert.True(p2.IsOk);
            Assert.Equal(new[] { "A", "B", "D" }, p2.Value.Nodes);
            Assert.Equal(20, p2.Value.Distance);
        }

        [Fact]
        public void RoadBlockade_IsolatesExpectedDistrict()
        {
            MedievalCoreData data = LoadData();
            var gen = MedievalCityGenerator.Generate(data, 4242);
            Assert.True(gen.IsOk);
            MedievalState s = gen.Value;
            MedievalRoadNetwork.Recompute(s, data.Balance);
            foreach (MedievalDistrict d in s.Districts)
            {
                Assert.True(s.Network.Find(d.Id).RoadConnected, d.Id + " should initially reach the market");
            }
            foreach (MedievalRoadEdge e in s.Roads)
            {
                if (string.Equals(e.From, "farm", StringComparison.Ordinal) || string.Equals(e.To, "farm", StringComparison.Ordinal)) e.Blocked = true;
            }
            MedievalRoadNetwork.Recompute(s, data.Balance);
            Assert.False(s.Network.Find("farm").RoadConnected);
            Assert.Equal(0, s.Network.Find("farm").RoadDistance);
            Assert.True(s.Network.Find("market").RoadConnected);
            Assert.True(s.Network.Find("castle").RoadConnected);
            var path = MedievalRoadNetwork.ShortestPath(s.Roads, "farm", "market");
            Assert.False(path.IsOk);
        }

        [Fact]
        public void BridgeRemoval_RecomputesAccess()
        {
            MedievalCoreData data = LoadData();
            var s = new MedievalState();
            s.Districts.Add(new MedievalDistrict { Id = "market", Name = "市場", InitialRole = "商業", Role = "商業", ParcelCount = 48 });
            s.Districts.Add(new MedievalDistrict { Id = "riverside", Name = "河岸", InitialRole = "輸送と保管", Role = "輸送と保管", ParcelCount = 48 });
            s.Districts.Add(new MedievalDistrict { Id = "temple", Name = "寺町", InitialRole = "文化と救済", Role = "文化と救済", ParcelCount = 48 });
            var bridge = Edge("r-bridge", "market", "riverside", 10, 100, true);
            s.Roads.Add(bridge);
            s.Roads.Add(Edge("r-mt", "market", "temple", 50));
            s.Roads.Add(Edge("r-tr", "temple", "riverside", 50));
            MedievalRoadNetwork.Recompute(s, data.Balance);
            Assert.True(s.Network.Find("riverside").RoadConnected);
            Assert.Equal(10, s.Network.Find("riverside").RoadDistance);

            bridge.BridgeIntact = false;
            MedievalRoadNetwork.Recompute(s, data.Balance);
            Assert.True(s.Network.Find("riverside").RoadConnected);
            Assert.Equal(100, s.Network.Find("riverside").RoadDistance);

            for (int i = 0; i < s.Roads.Count; i++)
            {
                if (!string.Equals(s.Roads[i].Id, "r-bridge", StringComparison.Ordinal)) s.Roads[i].Blocked = true;
            }
            MedievalRoadNetwork.Recompute(s, data.Balance);
            Assert.False(s.Network.Find("riverside").RoadConnected);
        }

        [Fact]
        public void WellDepletion_ReducesSupply()
        {
            var well = new MedievalWaterNode { Id = "a-well", DistrictId = "castle", Kind = "well", Supply = 100, Quality = 1000 };
            var c1 = new MedievalWaterNode { Id = "b-channel", DistrictId = "castle", Kind = "channel", Supply = 200, Quality = 1000 };
            c1.Upstream.Add("a-well");
            var c2 = new MedievalWaterNode { Id = "c-channel", DistrictId = "castle", Kind = "channel", Supply = 200, Quality = 1000 };
            c2.Upstream.Add("b-channel");
            var nodes = new List<MedievalWaterNode> { well, c1, c2 };
            MedievalWaterNetwork.Propagate(nodes, 800, 1000);
            Assert.Equal(100, well.WaterAmount);
            Assert.Equal(100, c1.WaterAmount);
            Assert.Equal(100, c2.WaterAmount);

            MedievalWaterNetwork.DepleteWell(well, 60);
            var reversed = new List<MedievalWaterNode> { c2, c1, well };
            MedievalWaterNetwork.Propagate(reversed, 800, 1000);
            Assert.Equal(40, well.WaterAmount);
            Assert.Equal(40, c1.WaterAmount);
            Assert.Equal(40, c2.WaterAmount);
            Assert.Equal(40, well.Supply);
        }

        [Fact]
        public void WaterPollution_PropagatesInFixedOrder()
        {
            var well = new MedievalWaterNode { Id = "a-well", DistrictId = "castle", Kind = "well", Supply = 100, PollutionSource = 100, Quality = 1000 };
            var c1 = new MedievalWaterNode { Id = "b-channel", DistrictId = "castle", Kind = "channel", Supply = 200, PollutionSource = 300, Quality = 1000 };
            c1.Upstream.Add("a-well");
            var c2 = new MedievalWaterNode { Id = "c-channel", DistrictId = "castle", Kind = "channel", Supply = 200, PollutionSource = 0, Quality = 1000 };
            c2.Upstream.Add("b-channel");
            var nodes = new List<MedievalWaterNode> { well, c1, c2 };
            MedievalWaterNetwork.Propagate(nodes, 800, 1000);
            Assert.Equal(100, well.Pollution);
            Assert.Equal(900, well.Quality);
            Assert.Equal(380, c1.Pollution);
            Assert.Equal(620, c1.Quality);
            Assert.Equal(304, c2.Pollution);
            Assert.Equal(696, c2.Quality);

            var rev = new List<MedievalWaterNode> { c2.Clone(), c1.Clone(), well.Clone() };
            MedievalWaterNetwork.Propagate(rev, 800, 1000);
            for (int i = 0; i < rev.Count; i++)
            {
                MedievalWaterNode expected = null;
                for (int j = 0; j < nodes.Count; j++) if (string.Equals(nodes[j].Id, rev[i].Id, StringComparison.Ordinal)) expected = nodes[j];
                Assert.NotNull(expected);
                Assert.Equal(expected.WaterAmount, rev[i].WaterAmount);
                Assert.Equal(expected.Pollution, rev[i].Pollution);
                Assert.Equal(expected.Quality, rev[i].Quality);
            }
        }
    }
}
