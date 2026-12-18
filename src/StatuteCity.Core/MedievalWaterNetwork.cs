using System;
using System.Collections.Generic;

namespace StatuteCity.Core
{
    /// <summary>
    /// Water graph of the medieval-city core (plan A, task A6): wells supply water; channels receive water and
    /// pollution from upstream nodes. Propagation is evaluated in node-ID order and never depends on input order.
    /// </summary>
    public static class MedievalWaterNetwork
    {
        public static void Propagate(IReadOnlyList<MedievalWaterNode> nodes, int attenuation, int qualityMax)
        {
            if (nodes == null || nodes.Count == 0) return;
            var sorted = new List<MedievalWaterNode>(nodes.Count);
            for (int i = 0; i < nodes.Count; i++) if (nodes[i] != null) sorted.Add(nodes[i]);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            int n = sorted.Count;
            var water = new int[n];
            var pollution = new int[n];
            var state = new int[n];
            for (int i = 0; i < n; i++) Evaluate(sorted, i, attenuation, qualityMax, water, pollution, state);
            for (int i = 0; i < n; i++)
            {
                sorted[i].WaterAmount = water[i];
                sorted[i].Pollution = pollution[i];
                sorted[i].Quality = qualityMax - pollution[i] < 0 ? 0 : qualityMax - pollution[i];
            }
        }

        private static void Evaluate(List<MedievalWaterNode> sorted, int index, int attenuation, int qualityMax, int[] water, int[] pollution, int[] state)
        {
            if (state[index] == 2) return;
            MedievalWaterNode node = sorted[index];
            if (state[index] == 1)
            {
                water[index] = node.Supply > 0 ? node.Supply : 0;
                pollution[index] = Clamp(node.PollutionSource, 0, qualityMax);
                return;
            }
            state[index] = 1;
            if (string.Equals(node.Kind, "well", StringComparison.Ordinal))
            {
                water[index] = node.Supply > 0 ? node.Supply : 0;
                pollution[index] = Clamp(node.PollutionSource, 0, qualityMax);
            }
            else
            {
                var upstream = new List<string>(node.Upstream);
                upstream.Sort((a, b) => string.CompareOrdinal(a, b));
                int totalWater = 0;
                int totalPollution = node.PollutionSource;
                int count = 0;
                for (int u = 0; u < upstream.Count; u++)
                {
                    int ui = IndexOf(sorted, upstream[u]);
                    if (ui < 0) continue;
                    Evaluate(sorted, ui, attenuation, qualityMax, water, pollution, state);
                    totalWater += water[ui];
                    long propagated = (long)pollution[ui] * attenuation / MedievalConstants.Scale;
                    totalPollution += (int)propagated;
                    count++;
                }
                if (count == 0)
                {
                    water[index] = node.Supply > 0 ? node.Supply : 0;
                }
                else if (node.Supply > 0)
                {
                    water[index] = System.Math.Min(node.Supply, totalWater);
                }
                else
                {
                    water[index] = totalWater;
                }
                pollution[index] = Clamp(totalPollution, 0, qualityMax);
            }
            state[index] = 2;
        }

        public static void DepleteWell(MedievalWaterNode well, int amount)
        {
            if (well == null) return;
            int a = amount < 0 ? 0 : amount;
            well.Supply = well.Supply - a < 0 ? 0 : well.Supply - a;
            well.WaterAmount = well.Supply;
        }

        public static void Pollute(MedievalWaterNode node, int amount, int qualityMax)
        {
            if (node == null) return;
            int a = amount < 0 ? 0 : amount;
            node.PollutionSource = Clamp(node.PollutionSource + a, 0, qualityMax);
        }

        public static void Clean(MedievalWaterNode node, int amount)
        {
            if (node == null) return;
            int a = amount < 0 ? 0 : amount;
            node.PollutionSource = node.PollutionSource - a < 0 ? 0 : node.PollutionSource - a;
        }

        public static void Recompute(MedievalState state, MedievalBalance bal)
        {
            if (state == null || bal == null) return;
            Propagate(state.WaterNodes, bal.WaterQualityAttenuation, bal.WaterQualityMax);
            var districts = new List<MedievalDistrict>(state.Districts);
            districts.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            MedievalNetworkState old = state.Network ?? new MedievalNetworkState();
            var next = new MedievalNetworkState
            {
                TotalRoadCapacity = old.TotalRoadCapacity,
            };
            int countTotal = 0;
            for (int i = 0; i < districts.Count; i++)
            {
                MedievalDistrict d = districts[i];
                MedievalDistrictNetworkState prev = old.Find(d.Id);
                var nd = new MedievalDistrictNetworkState { DistrictId = d.Id };
                if (prev != null)
                {
                    nd.RoadConnected = prev.RoadConnected;
                    nd.RoadDistance = prev.RoadDistance;
                    nd.RoadCapacity = prev.RoadCapacity;
                }
                int supply = 0;
                int pollution = 0;
                int nodes = 0;
                for (int n = 0; n < state.WaterNodes.Count; n++)
                {
                    MedievalWaterNode wn = state.WaterNodes[n];
                    if (!string.Equals(wn.DistrictId, d.Id, StringComparison.Ordinal)) continue;
                    supply += wn.WaterAmount;
                    if (wn.Pollution > pollution) pollution = wn.Pollution;
                    nodes++;
                }
                int buildings = 0;
                for (int b = 0; b < state.Buildings.Count; b++)
                {
                    if (string.Equals(state.Buildings[b].DistrictId, d.Id, StringComparison.Ordinal)) buildings++;
                }
                int demand = buildings * bal.WaterDemandPerBuilding + d.Population / bal.PopulationPerWaterUnit;
                nd.WaterSupply = supply;
                nd.WaterDemand = demand;
                nd.WaterShortage = demand > supply ? demand - supply : 0;
                nd.WaterPollution = nodes > 0 ? pollution : 0;
                nd.WaterQuality = bal.WaterQualityMax - nd.WaterPollution;
                if (nd.WaterQuality < 0) nd.WaterQuality = 0;
                countTotal += nd.WaterSupply;
                next.TotalWaterSupply += nd.WaterSupply;
                next.TotalWaterPollution += nd.WaterPollution;
                next.Districts.Add(nd);
            }
            state.Network = next;
            if (countTotal < 0) next.TotalWaterSupply = 0;
        }

        private static int IndexOf(List<MedievalWaterNode> nodes, string id)
        {
            for (int i = 0; i < nodes.Count; i++) if (string.Equals(nodes[i].Id, id, StringComparison.Ordinal)) return i;
            return -1;
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
