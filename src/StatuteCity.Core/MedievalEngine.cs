using System.Collections.Generic;
using System.Globalization;

namespace StatuteCity.Core
{
    /// <summary>
    /// Turn engine for the medieval-city core (plan A tasks A7 and A8). The existing legacy Engine is untouched;
    /// this engine follows design section 5 steps 1..8 in fixed order.
    /// </summary>
    public sealed class MedievalEngine
    {
        private const int NudgeDeltaMul = 800;

        private readonly MedievalCoreData _data;

        public MedievalEngine(MedievalCoreData data)
        {
            _data = data;
        }

        public Result<MedievalState> Reset(int seed)
        {
            if (_data == null) return Result<MedievalState>.Fail(ErrorCodes.InvalidData, "medieval core data is null");
            return MedievalCityGenerator.Generate(_data, seed);
        }

        public Result<MedievalTurnReport> SubmitTurn(MedievalState state, IEnumerable<string> statutes)
        {
            if (state == null) return Result<MedievalTurnReport>.Fail(ErrorCodes.InvalidInput, "state is null");
            if (_data == null) return Result<MedievalTurnReport>.Fail(ErrorCodes.InvalidData, "medieval core data is null");
            if (!string.Equals(state.RulesetId, MedievalConstants.RulesetId, System.StringComparison.Ordinal) ||
                state.StateVersion != MedievalConstants.StateVersion)
            {
                return Result<MedievalTurnReport>.Fail(ErrorCodes.InvalidInput, "medieval state rulesetId or stateVersion mismatch");
            }
            if (state.RunEnded) return Result<MedievalTurnReport>.Fail(ErrorCodes.InvalidInput, "medieval run already ended");

            int turn = state.Turn;
            var report = new MedievalTurnReport { Turn = turn };

            // Step 1: normalize, parse tags, apply hierarchy and sunset.
            var texts = new List<string>();
            if (statutes != null)
            {
                foreach (string t in statutes) texts.Add(t);
            }
            var fresh = new List<Statute>(texts.Count);
            for (int i = 0; i < texts.Count; i++)
            {
                var parsed = MedievalStatuteParser.ParseStatute(texts[i], turn, i, _data);
                if (!parsed.IsOk) return Result<MedievalTurnReport>.Fail(parsed.Error);
                fresh.Add(parsed.Value);
            }
            MedievalStatuteParser.ApplyHierarchy(state.Statutes, fresh, turn);
            for (int i = 0; i < fresh.Count; i++) state.Statutes.Add(fresh[i]);
            MedievalStatuteParser.ApplySunset(state.Statutes, turn);
            for (int i = 0; i < fresh.Count; i++)
            {
                if (fresh[i].Axis < 0) continue;
                report.Rules.Add(new Rule { Axis = fresh[i].Axis, Delta = fresh[i].Delta, SourceStatuteId = fresh[i].Id });
            }

            // Step 2: decay weights, add clipped axis deltas mapped to the 16 medieval axes.
            ApplyWeights(state, fresh, report);

            // Step 3: district rules (zoning, taxes, upkeep, inspection duty).
            MedievalDevelopmentSimulation.ApplyDistrictRules(state, _data.Balance, report);

            // Step 4: road and water policy plus network recomputation.
            ApplyNetworkPolicy(state, _data.Balance, turn, report);
            MedievalRoadNetwork.Recompute(state, _data.Balance);
            MedievalWaterNetwork.Recompute(state, _data.Balance);

            // Step 5: land value, population, demand, new construction and use conversion.
            MedievalDevelopmentSimulation.ApplyDevelopment(state, _data.Balance, turn, report);

            // Step 6: aging, inspection, repair, fire and flood.
            MedievalDisasterSimulation.ApplyAgingAndRepair(state, _data.Balance, turn, report);
            MedievalDisasterSimulation.ApplyDisasters(state, _data.Balance, turn, report);

            // Step 7: loophole events and causal records.
            ApplyLoopholes(state, _data.Balance, turn, report);

            // Step 8: end-of-run judgement and ending selection.
            if (_data.Endings != null)
            {
                bool thresholdHit = false;
                for (int a = 0; a < MedievalConstants.AxisCount; a++)
                {
                    if (FixedPoint.Abs(state.W[a]) >= _data.Balance.EndThreshold) thresholdHit = true;
                }
                if (thresholdHit || turn >= _data.Balance.TurnLimit)
                {
                    state.RunEnded = true;
                    int ending = MedievalEndingJudge.Judge(state, _data.Endings);
                    state.EndingId = ending;
                    MedievalDevelopmentSimulation.AddCausal(state, report, new MedievalCausalRecord
                    {
                        Turn = turn,
                        Kind = "ending",
                        Cause = thresholdHit ? "endThreshold" : "turnLimit",
                        Outcome = "ending:" + ending.ToString(CultureInfo.InvariantCulture),
                        Axis = MedievalConstants.NoAxis,
                        Value = ending,
                    });
                }
            }
            report.RunEnded = state.RunEnded;
            report.EndingId = state.EndingId;
            if (!state.RunEnded) state.Turn = turn + 1;
            return Result<MedievalTurnReport>.Ok(report);
        }

        private void ApplyWeights(MedievalState state, List<Statute> fresh, MedievalTurnReport report)
        {
            MedievalBalance bal = _data.Balance;
            var raw = new int[MedievalConstants.AxisCount];
            for (int i = 0; i < fresh.Count; i++)
            {
                Statute s = fresh[i];
                if (!s.IsValid || s.Axis < 0 || s.Axis >= MedievalConstants.AxisCount) continue;
                long delta = s.Delta;
                if (s.Nudge != NudgeKinds.None) delta = delta * NudgeDeltaMul / MedievalConstants.Scale;
                raw[s.Axis] += (int)delta;
            }
            for (int a = 0; a < MedievalConstants.AxisCount; a++)
            {
                int decayed = (int)(((long)state.W[a] * bal.Gamma) / MedievalConstants.Scale);
                int delta = FixedPoint.Clamp(raw[a], -bal.DeltaClip, bal.DeltaClip);
                report.DeltaAxis[a] = delta;
                state.W[a] = FixedPoint.Clamp(decayed + delta, MedievalConstants.WeightMin, MedievalConstants.WeightMax);
            }
        }

        private static void ApplyNetworkPolicy(MedievalState state, MedievalBalance bal, int turn, MedievalTurnReport report)
        {
            int road = state.W[4];
            if (road <= -bal.BridgeCollapseThreshold)
            {
                var sorted = SortedRoads(state.Roads);
                for (int i = 0; i < sorted.Count; i++)
                {
                    if (sorted[i].IsBridge && sorted[i].BridgeIntact)
                    {
                        sorted[i].BridgeIntact = false;
                        AddNetworkCausal(state, report, turn, 4, road, "collapsed", sorted[i].Id);
                        break;
                    }
                }
            }
            else if (road <= -bal.RoadBlockThreshold)
            {
                var sorted = SortedRoads(state.Roads);
                for (int i = 0; i < sorted.Count; i++)
                {
                    if (!sorted[i].Blocked && (!sorted[i].IsBridge || sorted[i].BridgeIntact))
                    {
                        sorted[i].Blocked = true;
                        AddNetworkCausal(state, report, turn, 4, road, "blocked", sorted[i].Id);
                        break;
                    }
                }
            }
            else if (road >= bal.RoadRepairThreshold)
            {
                var sorted = SortedRoads(state.Roads);
                bool done = false;
                for (int i = 0; i < sorted.Count; i++)
                {
                    if (sorted[i].Blocked)
                    {
                        sorted[i].Blocked = false;
                        AddNetworkCausal(state, report, turn, 4, road, "unblocked", sorted[i].Id);
                        done = true;
                        break;
                    }
                }
                if (!done)
                {
                    for (int i = 0; i < sorted.Count; i++)
                    {
                        if (sorted[i].IsBridge && !sorted[i].BridgeIntact)
                        {
                            sorted[i].BridgeIntact = true;
                            AddNetworkCausal(state, report, turn, 4, road, "restoredBridge", sorted[i].Id);
                            break;
                        }
                    }
                }
            }

            var wells = SortedWaterNodes(state.WaterNodes, "well");
            int water = state.W[6];
            if (water <= -bal.WaterNeglectThreshold)
            {
                for (int i = 0; i < wells.Count; i++)
                {
                    if (wells[i].Supply > 0)
                    {
                        MedievalWaterNetwork.DepleteWell(wells[i], bal.WellDepletionPerTurn);
                        AddNetworkCausal(state, report, turn, 6, water, "depleted", wells[i].Id);
                        break;
                    }
                }
            }
            else if (water >= bal.WaterRestoreThreshold)
            {
                for (int i = 0; i < wells.Count; i++)
                {
                    if (wells[i].Supply < bal.WaterQualityMax)
                    {
                        wells[i].Supply = FixedPoint.Clamp(wells[i].Supply + bal.WellRestorePerTurn, 0, bal.WaterQualityMax);
                        wells[i].WaterAmount = wells[i].Supply;
                        AddNetworkCausal(state, report, turn, 6, water, "restoredWell", wells[i].Id);
                        break;
                    }
                }
            }

            var channels = SortedWaterNodes(state.WaterNodes, "channel");
            int pollution = state.W[7];
            if (pollution <= -bal.PollutionThreshold)
            {
                for (int i = 0; i < channels.Count; i++)
                {
                    if (channels[i].PollutionSource < bal.WaterQualityMax)
                    {
                        MedievalWaterNetwork.Pollute(channels[i], bal.PollutionPerTurn, bal.WaterQualityMax);
                        AddNetworkCausal(state, report, turn, 7, pollution, "polluted", channels[i].Id);
                        break;
                    }
                }
            }
            else if (pollution >= bal.PollutionThreshold)
            {
                for (int i = 0; i < channels.Count; i++)
                {
                    if (channels[i].PollutionSource > 0)
                    {
                        MedievalWaterNetwork.Clean(channels[i], bal.PollutionCleanupPerTurn);
                        AddNetworkCausal(state, report, turn, 7, pollution, "cleaned", channels[i].Id);
                        break;
                    }
                }
            }
        }

        private static void AddNetworkCausal(
            MedievalState state,
            MedievalTurnReport report,
            int turn,
            int axis,
            int weight,
            string action,
            string targetId)
        {
            Statute source = null;
            for (int i = state.Statutes.Count - 1; i >= 0; i--)
            {
                Statute s = state.Statutes[i];
                if (s.IsValid && s.Axis == axis)
                {
                    source = s;
                    break;
                }
            }
            string cause = "axis" + axis.ToString(CultureInfo.InvariantCulture) + "=" + weight.ToString(CultureInfo.InvariantCulture);
            if (source != null)
            {
                cause = "statute=" + source.Id + ";keyword=" + (source.Keyword ?? "") + ";" + cause;
            }
            MedievalDevelopmentSimulation.AddCausal(state, report, new MedievalCausalRecord
            {
                Turn = turn,
                Kind = "network",
                Cause = cause,
                Outcome = action + ":" + targetId,
                Axis = axis,
                Value = weight,
            });
        }

        private static void ApplyLoopholes(MedievalState state, MedievalBalance bal, int turn, MedievalTurnReport report)
        {
            int valid = state.ValidStatuteCount();
            while (valid > bal.LawLimit + (long)bal.LawRearm * state.LoopholeCount)
            {
                int excess = valid - bal.LawLimit;
                int rep = RepresentativeAxis(state.W);
                int penalty = (int)FixedPoint.Clamp((long)excess * bal.LoopholePenaltyPerExcess, 0, bal.LoopholePenaltyMax);
                for (int i = 0; i < state.Districts.Count; i++)
                {
                    MedievalDistrict d = state.Districts[i];
                    long landCut = (long)d.LandValue * penalty / MedievalConstants.Scale;
                    d.LandValue = (int)FixedPoint.Clamp((long)d.LandValue - landCut, bal.LandValueMin, bal.LandValueMax);
                    long popCut = (long)d.Population * penalty / MedievalConstants.Scale;
                    d.Population = (int)FixedPoint.Clamp((long)d.Population - popCut, bal.PopulationMin, bal.PopulationMax);
                }
                state.LoopholeCount++;
                report.Loopholes.Add(new MedievalLoopholeEvent
                {
                    Ordinal = state.LoopholeCount,
                    ValidCount = valid,
                    Excess = excess,
                    RepresentativeAxis = rep,
                    PenaltyRate = penalty,
                });
                MedievalDevelopmentSimulation.AddCausal(state, report, new MedievalCausalRecord
                {
                    Turn = turn,
                    Kind = "loophole",
                    Cause = "valid=" + valid.ToString(CultureInfo.InvariantCulture)
                        + ";limit=" + bal.LawLimit.ToString(CultureInfo.InvariantCulture),
                    Outcome = "penalty=" + penalty.ToString(CultureInfo.InvariantCulture)
                        + ";axis=" + rep.ToString(CultureInfo.InvariantCulture),
                    Axis = rep,
                    Value = penalty,
                });
            }
        }

        private static int RepresentativeAxis(int[] w)
        {
            int best = 0;
            for (int a = 1; a < w.Length; a++)
            {
                if (FixedPoint.Abs(w[a]) > FixedPoint.Abs(w[best])) best = a;
            }
            return best;
        }

        private static List<MedievalRoadEdge> SortedRoads(List<MedievalRoadEdge> roads)
        {
            var sorted = new List<MedievalRoadEdge>(roads);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return sorted;
        }

        private static List<MedievalWaterNode> SortedWaterNodes(List<MedievalWaterNode> nodes, string kind)
        {
            var sorted = new List<MedievalWaterNode>();
            for (int i = 0; i < nodes.Count; i++)
            {
                if (string.Equals(nodes[i].Kind, kind, System.StringComparison.Ordinal)) sorted.Add(nodes[i]);
            }
            sorted.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return sorted;
        }
    }
}
