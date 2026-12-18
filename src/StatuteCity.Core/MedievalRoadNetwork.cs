using System.Collections.Generic;

namespace StatuteCity.Core
{
    public sealed class MedievalRoadPath
    {
        public string[] Nodes = new string[0];
        public string[] Edges = new string[0];
        public int Distance;
    }

    /// <summary>
    /// Road graph of the medieval-city core (plan A, task A6). Shortest paths minimize distance, then the
    /// lexicographic node-ID sequence; all scans and tie-breaks are ordinal and independent of input order.
    /// </summary>
    public static class MedievalRoadNetwork
    {
        public static bool IsUsable(MedievalRoadEdge e)
        {
            if (e == null) return false;
            if (e.Blocked) return false;
            if (e.IsBridge && !e.BridgeIntact) return false;
            return true;
        }

        public static Result<MedievalRoadPath> ShortestPath(IReadOnlyList<MedievalRoadEdge> edges, string from, string to)
        {
            if (edges == null || string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to))
                return Result<MedievalRoadPath>.Fail(ErrorCodes.InvalidInput, "road path needs from and to");
            if (string.Equals(from, to, System.StringComparison.Ordinal))
            {
                return Result<MedievalRoadPath>.Ok(new MedievalRoadPath { Nodes = new[] { from }, Edges = new string[0], Distance = 0 });
            }
            var sortedEdges = new List<MedievalRoadEdge>(edges.Count);
            for (int i = 0; i < edges.Count; i++) if (edges[i] != null) sortedEdges.Add(edges[i]);
            sortedEdges.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            var nodes = new List<string>();
            for (int i = 0; i < sortedEdges.Count; i++)
            {
                AddNode(nodes, sortedEdges[i].From);
                AddNode(nodes, sortedEdges[i].To);
            }
            nodes.Sort((a, b) => string.CompareOrdinal(a, b));
            int fromIndex = IndexOfNode(nodes, from);
            int toIndex = IndexOfNode(nodes, to);
            if (fromIndex < 0 || toIndex < 0) return Result<MedievalRoadPath>.Fail(ErrorCodes.InvalidInput, "road path endpoint is not in the graph");

            int n = nodes.Count;
            var dist = new long[n];
            var used = new bool[n];
            var bestNodes = new List<string>[n];
            var bestEdges = new List<string>[n];
            for (int i = 0; i < n; i++) dist[i] = long.MaxValue;
            dist[fromIndex] = 0;
            bestNodes[fromIndex] = new List<string> { from };
            bestEdges[fromIndex] = new List<string>();

            for (int step = 0; step < n; step++)
            {
                int u = -1;
                for (int i = 0; i < n; i++)
                {
                    if (used[i] || dist[i] == long.MaxValue) continue;
                    if (u < 0 || dist[i] < dist[u] || (dist[i] == dist[u] && string.CompareOrdinal(nodes[i], nodes[u]) < 0)) u = i;
                }
                if (u < 0) break;
                used[u] = true;
                if (bestNodes[u] == null) continue;

                for (int e = 0; e < sortedEdges.Count; e++)
                {
                    MedievalRoadEdge edge = sortedEdges[e];
                    if (!IsUsable(edge)) continue;
                    int v;
                    if (string.Equals(edge.From, nodes[u], System.StringComparison.Ordinal)) v = IndexOfNode(nodes, edge.To);
                    else if (string.Equals(edge.To, nodes[u], System.StringComparison.Ordinal)) v = IndexOfNode(nodes, edge.From);
                    else continue;
                    if (v < 0) continue;
                    long candidateDistance = dist[u] + edge.Distance;
                    var candidateNodes = new List<string>(bestNodes[u]);
                    candidateNodes.Add(nodes[v]);
                    var candidateEdges = new List<string>(bestEdges[u]);
                    candidateEdges.Add(edge.Id);
                    if (candidateDistance < dist[v] ||
                        (candidateDistance == dist[v] && (bestNodes[v] == null || ComparePaths(candidateNodes, bestNodes[v]) < 0)))
                    {
                        dist[v] = candidateDistance;
                        bestNodes[v] = candidateNodes;
                        bestEdges[v] = candidateEdges;
                    }
                }
            }

            if (bestNodes[toIndex] == null) return Result<MedievalRoadPath>.Fail(ErrorCodes.InvalidInput, "no road path from " + from + " to " + to);
            return Result<MedievalRoadPath>.Ok(new MedievalRoadPath
            {
                Nodes = bestNodes[toIndex].ToArray(),
                Edges = bestEdges[toIndex].ToArray(),
                Distance = (int)dist[toIndex],
            });
        }

        public static void Recompute(MedievalState state, MedievalBalance bal)
        {
            if (state == null || bal == null) return;
            var districts = new List<MedievalDistrict>(state.Districts);
            districts.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            MedievalNetworkState old = state.Network ?? new MedievalNetworkState();
            var next = new MedievalNetworkState
            {
                TotalWaterSupply = old.TotalWaterSupply,
                TotalWaterPollution = old.TotalWaterPollution,
            };
            for (int i = 0; i < districts.Count; i++)
            {
                MedievalDistrict d = districts[i];
                MedievalDistrictNetworkState prev = old.Find(d.Id);
                var nd = new MedievalDistrictNetworkState { DistrictId = d.Id };
                if (prev != null)
                {
                    nd.WaterSupply = prev.WaterSupply;
                    nd.WaterDemand = prev.WaterDemand;
                    nd.WaterShortage = prev.WaterShortage;
                    nd.WaterPollution = prev.WaterPollution;
                    nd.WaterQuality = prev.WaterQuality;
                }
                if (string.Equals(d.Id, "market", System.StringComparison.Ordinal))
                {
                    nd.RoadConnected = true;
                    nd.RoadDistance = 0;
                    nd.RoadCapacity = DistrictRoadCapacity(d, bal);
                }
                else
                {
                    var path = ShortestPath(state.Roads, d.Id, "market");
                    if (path.IsOk)
                    {
                        nd.RoadConnected = true;
                        nd.RoadDistance = path.Value.Distance;
                        nd.RoadCapacity = System.Math.Min(DistrictRoadCapacity(d, bal), MinimumCapacity(state.Roads, path.Value.Edges));
                    }
                    else
                    {
                        nd.RoadConnected = false;
                        nd.RoadDistance = 0;
                        nd.RoadCapacity = 0;
                    }
                }
                next.TotalRoadCapacity += nd.RoadCapacity;
                next.Districts.Add(nd);
            }
            state.Network = next;
        }

        private static int DistrictRoadCapacity(MedievalDistrict d, MedievalBalance bal)
        {
            return bal.RoadCapacityBase + FixedPoint.Mul(d.RoadWeight, bal.RoadCapacityLandWeight);
        }

        private static int MinimumCapacity(IReadOnlyList<MedievalRoadEdge> edges, string[] edgeIds)
        {
            int min = int.MaxValue;
            bool any = false;
            for (int i = 0; i < edgeIds.Length; i++)
            {
                for (int e = 0; e < edges.Count; e++)
                {
                    if (!string.Equals(edges[e].Id, edgeIds[i], System.StringComparison.Ordinal)) continue;
                    if (!any || edges[e].Capacity < min) min = edges[e].Capacity;
                    any = true;
                    break;
                }
            }
            return any ? min : 0;
        }

        private static int ComparePaths(List<string> a, List<string> b)
        {
            int n = a.Count < b.Count ? a.Count : b.Count;
            for (int i = 0; i < n; i++)
            {
                int c = string.CompareOrdinal(a[i], b[i]);
                if (c != 0) return c;
            }
            return a.Count.CompareTo(b.Count);
        }

        private static void AddNode(List<string> nodes, string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            for (int i = 0; i < nodes.Count; i++) if (string.Equals(nodes[i], id, System.StringComparison.Ordinal)) return;
            nodes.Add(id);
        }

        private static int IndexOfNode(List<string> nodes, string id)
        {
            for (int i = 0; i < nodes.Count; i++) if (string.Equals(nodes[i], id, System.StringComparison.Ordinal)) return i;
            return -1;
        }
    }
}
