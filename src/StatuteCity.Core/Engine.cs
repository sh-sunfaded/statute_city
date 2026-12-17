using System;
using System.Collections.Generic;

namespace StatuteCity.Core
{
    /// <summary>
    /// Deterministic core (spec 6). The engine itself is stateless apart from the immutable CoreData;
    /// all game state lives in GameState. Public methods never throw.
    /// </summary>
    public sealed class Engine
    {
        private readonly CoreData _data;

        public Engine(CoreData data)
        {
            _data = data;
        }

        public CoreData Data
        {
            get { return _data; }
        }

        /// <summary>Loads the embedded data files and creates an engine.</summary>
        public static Result<Engine> CreateDefault()
        {
            var d = CoreData.LoadEmbedded();
            if (!d.IsOk) return Result<Engine>.Fail(d.Error);
            return Result<Engine>.Ok(new Engine(d.Value));
        }

        /// <summary>
        /// Creates the initial state for a seed (/reset). Weights start at 0; zone indicators are the
        /// configured base values plus a jitter drawn from the seeded SplitMix64, in zone order.
        /// </summary>
        public GameState Reset(int seed)
        {
            var rng = new SplitMix64(unchecked((ulong)seed));
            var zones = new ZoneState[Constants.ZoneCount];
            for (int i = 0; i < Constants.ZoneCount; i++)
            {
                ZoneConfig zc = _data.Balance.Zones[i];
                long jitter = zc.Jitter > 0 ? rng.NextBelow(2 * zc.Jitter + 1) - zc.Jitter : 0;
                zones[i] = new ZoneState { ZoneId = zc.ZoneId, Role = zc.Role, Indicator = zc.BaseIndicator + jitter, Strictness = _data.Balance.StrictnessInitial };
            }
            return new GameState
            {
                Seed = seed,
                Turn = Constants.FirstTurn,
                W = new int[Constants.AxisCount],
                Captured = new bool[Constants.AxisCount],
                OmnibusFired = false,
                Statutes = new List<Statute>(),
                Zones = zones,
                RunEnded = false,
                EndingId = null,
                LoopholeCount = 0,
            };
        }

        /// <summary>Normalizes and parses one statute without touching any state.</summary>
        public Result<Statute> ParseStatute(string text, int turn, int index)
        {
            var n = TextNormalizer.Nfkc(text);
            if (!n.IsOk) return Result<Statute>.Fail(n.Error);
            string raw = n.Value;
            ParsedTags tags = TagParser.Parse(raw);
            if (TextNormalizer.IsBlank(tags.Body))
            {
                return Result<Statute>.Fail(ErrorCodes.InvalidInput, "statute " + index + " has no body text");
            }
            KeywordEntry k = KeywordMatcher.Match(tags.Body, _data.Keywords);
            var s = new Statute
            {
                Id = "s" + turn.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                RawText = raw,
                SunsetTurns = tags.SunsetTurns,
                Hierarchy = tags.Hierarchy,
                Ambiguity = tags.Ambiguity,
                Nudge = tags.Nudge,
                IsValid = true,
                CreatedTurn = turn,
                ExpiresTurn = tags.SunsetTurns.HasValue ? turn + tags.SunsetTurns.Value : int.MaxValue,
                Axis = k == null ? Constants.NoAxis : k.Axis,
                Delta = k == null ? 0 : k.Delta,
                Keyword = k == null ? null : k.Keyword,
                InvalidReason = InvalidReasons.None,
                InvalidatedTurn = 0,
            };
            return Result<Statute>.Ok(s);
        }

        /// <summary>
        /// Processes one turn (/law). On failure the state is left unchanged.
        /// </summary>
        public Result<TurnReport> SubmitTurn(GameState state, IReadOnlyList<string> texts)
        {
            if (state == null) return Result<TurnReport>.Fail(ErrorCodes.InvalidInput, "state is null");
            if (state.RunEnded) return Result<TurnReport>.Fail(ErrorCodes.RunEnded, "the run has already ended");
            if (texts == null || texts.Count == 0) return Result<TurnReport>.Fail(ErrorCodes.InvalidInput, "at least one statute is required");

            int turn = state.Turn;

            // 1. Parse tags and fix the statutes. Validate everything before mutating the state.
            var fresh = new List<Statute>(texts.Count);
            for (int i = 0; i < texts.Count; i++)
            {
                if (texts[i] == null) return Result<TurnReport>.Fail(ErrorCodes.InvalidInput, "statute " + (i + 1) + " is null");
                var s = ParseStatute(texts[i], turn, i + 1);
                if (!s.IsOk) return Result<TurnReport>.Fail(s.Error);
                fresh.Add(s.Value);
            }

            try
            {
                return Result<TurnReport>.Ok(Apply(state, fresh));
            }
            catch (Exception ex)
            {
                // Should be unreachable; kept so the contract "never throws" holds even for bugs.
                return Result<TurnReport>.Fail(ErrorCodes.Internal, ex.GetType().Name + ": " + ex.Message);
            }
        }

        private TurnReport Apply(GameState state, List<Statute> fresh)
        {
            Balance bal = _data.Balance;
            int turn = state.Turn;
            var report = new TurnReport { Turn = turn };

            // 2. Map each statute to a rule (unmatched statutes keep a Delta=0 rule with Axis=-1).
            for (int i = 0; i < fresh.Count; i++)
            {
                report.Rules.Add(new Rule { Axis = fresh[i].Axis, Delta = fresh[i].Delta, SourceStatuteId = fresh[i].Id });
            }

            // 3. Hierarchy.
            ApplyHierarchy(state, fresh, turn);
            state.Statutes.AddRange(fresh);

            // 4. Clip each valid statute's delta (then nudge and capture multipliers, W2 spec 4.2/4.5) and sum per axis.
            var deltaAxis = new int[Constants.AxisCount];
            for (int i = 0; i < fresh.Count; i++)
            {
                Statute s = fresh[i];
                if (!s.IsValid || s.Axis < 0) continue;
                deltaAxis[s.Axis] += Meta.EffectiveDelta(s.Delta, s.Nudge, state.Captured[s.Axis], bal);
            }
            report.DeltaAxis = deltaAxis;

            // 5-6. Decay once per turn (integer division, truncation toward zero; a captured axis uses the capture decay), add, clip.
            for (int a = 0; a < Constants.AxisCount; a++)
            {
                int gamma = state.Captured[a] ? bal.CaptureDecay : Constants.Gamma;
                int w = (int)(((long)state.W[a] * gamma) / Constants.Scale);
                w += deltaAxis[a];
                state.W[a] = FixedPoint.Clamp(w, Constants.WeightMin, Constants.WeightMax);
            }

            // 6b. Zone transition, fixed order (W2 spec 3.3): rule -> map -> economic -> (event, in step 8).
            // Rule distortion: the representative axis (largest |w|) moves the interpretation strictness of every zone.
            int ruleAxis = Distortion.RepresentativeAxis(state.W);
            int ruleDelta = Distortion.RuleDelta(state.W[ruleAxis], Distortion.AxisAmbiguity(state, ruleAxis), bal);
            for (int z = 0; z < state.Zones.Length; z++)
            {
                state.Zones[z].Strictness = FixedPoint.Clamp(state.Zones[z].Strictness + ruleDelta, 0, bal.StrictnessMax);
            }
            report.StrictnessDelta = ruleDelta;

            // Map distortion: driven by the signed weight of each zone's axis.
            report.MapRates = new int[state.Zones.Length];
            report.EconomicRates = new int[state.Zones.Length];
            for (int z = 0; z < state.Zones.Length; z++)
            {
                int axis = bal.Zones[z].Axis;
                int rate = Distortion.MapRate(state.W[axis], bal);
                state.Zones[z].Indicator = Distortion.ApplyRate(state.Zones[z].Indicator, rate);
                report.MapRates[z] = rate;
            }

            // Economic distortion: same zone axes, scaled by the fiscal weight.
            for (int z = 0; z < state.Zones.Length; z++)
            {
                int axis = bal.Zones[z].Axis;
                int rate = Distortion.EconomicRate(state.W[axis], state.W[bal.FiscalAxis], bal);
                state.Zones[z].Indicator = Distortion.ApplyRate(state.Zones[z].Indicator, rate);
                report.EconomicRates[z] = rate;
            }

            // 6c. Fixed compliance cost, once per statute valid at enactment (W2 spec 4.3).
            int costSum = 0;
            for (int i = 0; i < fresh.Count; i++)
            {
                if (fresh[i].IsValid) costSum += Meta.StatuteCost(fresh[i].Nudge, state.OmnibusFired, bal);
            }
            report.ComplianceRates = new int[state.Zones.Length];
            for (int z = 0; z < state.Zones.Length; z++)
            {
                int rate = Meta.ComplianceRate(costSum, state.Zones[z].Indicator, bal);
                state.Zones[z].Indicator = Distortion.ApplyRate(state.Zones[z].Indicator, rate);
                report.ComplianceRates[z] = rate;
            }

            // 7. Sunset.
            for (int i = 0; i < state.Statutes.Count; i++)
            {
                Statute s = state.Statutes[i];
                if (s.IsValid && s.ExpiresTurn <= turn) Invalidate(s, InvalidReasons.Expired, turn);
            }

            // 7b. Omnibus (W2 spec 4.4): judged once, when the configured turn is processed. The hidden-cover risk
            // picks a regulatory axis from the seeded PRNG and lowers its weight.
            if (!state.OmnibusFired && turn == bal.OmnibusTurn && state.ValidStatuteCount() >= bal.OmnibusMinValid)
            {
                state.OmnibusFired = true;
                int axis = Meta.OmnibusAxis(state.Seed, bal);
                state.W[axis] = FixedPoint.Clamp(state.W[axis] - bal.OmnibusAxisShift, Constants.WeightMin, Constants.WeightMax);
                report.OmnibusFired = true;
                report.OmnibusAxis = axis;
            }

            // 7c. Capture (W2 spec 4.5): an axis with enough valid statutes becomes fixed, and is released
            // once fewer than CaptureRelease remain. Applies from the next turn on.
            for (int a = 0; a < Constants.AxisCount; a++)
            {
                int onAxis = 0;
                for (int i = 0; i < state.Statutes.Count; i++)
                {
                    if (state.Statutes[i].IsValid && state.Statutes[i].Axis == a) onAxis++;
                }
                if (!state.Captured[a] && onAxis >= bal.CaptureThreshold) state.Captured[a] = true;
                else if (state.Captured[a] && onAxis < bal.CaptureRelease) state.Captured[a] = false;
            }

            // 8. Loophole penalty: k-th firing when valid > LAW_LIMIT + LAW_REARM * (k - 1).
            int valid = state.ValidStatuteCount();
            while (valid > bal.LawLimit + (long)bal.LawRearm * state.LoopholeCount)
            {
                int excess = valid - bal.LawLimit;
                int rep = Distortion.RepresentativeAxis(state.W);
                int rate = Distortion.EventRate(state.W[rep], excess, bal);
                for (int z = 0; z < state.Zones.Length; z++)
                {
                    state.Zones[z].Indicator = Distortion.ApplyRate(state.Zones[z].Indicator, rate);
                }
                state.LoopholeCount++;
                report.Loopholes.Add(new LoopholeEvent
                {
                    Ordinal = state.LoopholeCount,
                    ValidCount = valid,
                    Excess = excess,
                    RepresentativeAxis = rep,
                    Rate = rate,
                });
            }

            // 9. End of run.
            bool thresholdHit = false;
            for (int a = 0; a < Constants.AxisCount; a++)
            {
                if (FixedPoint.Abs(state.W[a]) >= bal.EndThreshold) thresholdHit = true;
            }
            if (thresholdHit || turn >= bal.TurnLimit)
            {
                state.RunEnded = true;
                state.EndingId = EndingJudge.Judge(state, _data.Endings);
            }

            // 10. Advance the turn unless the run ended.
            if (!state.RunEnded) state.Turn = turn + 1;

            report.RunEnded = state.RunEnded;
            report.EndingId = state.EndingId;
            return report;
        }

        /// <summary>
        /// Spec 6.3. Within the turn: for each axis, only the highest-level statute stays valid
        /// (same level: the earlier one wins). Across turns: a new statute of a strictly higher level
        /// preempts older valid statutes on the same axis, and a new statute of a strictly lower level than
        /// an older valid one is preempted itself. Equal levels across turns coexist (accumulation).
        /// Unmatched statutes have no axis and are never subject to hierarchy.
        /// </summary>
        private static void ApplyHierarchy(GameState state, List<Statute> fresh, int turn)
        {
            for (int axis = 0; axis < Constants.AxisCount; axis++)
            {
                Statute winner = null;
                for (int i = 0; i < fresh.Count; i++)
                {
                    Statute s = fresh[i];
                    if (s.Axis != axis) continue;
                    if (winner == null || s.Hierarchy > winner.Hierarchy) winner = s;
                }
                if (winner == null) continue;

                for (int i = 0; i < fresh.Count; i++)
                {
                    Statute s = fresh[i];
                    if (s.Axis == axis && !ReferenceEquals(s, winner)) Invalidate(s, InvalidReasons.Preempted, turn);
                }

                int existingMax = 0;
                for (int i = 0; i < state.Statutes.Count; i++)
                {
                    Statute s = state.Statutes[i];
                    if (s.IsValid && s.Axis == axis && s.Hierarchy > existingMax) existingMax = s.Hierarchy;
                }
                if (existingMax == 0) continue;

                if (winner.Hierarchy < existingMax)
                {
                    Invalidate(winner, InvalidReasons.Preempted, turn);
                }
                else if (winner.Hierarchy > existingMax)
                {
                    for (int i = 0; i < state.Statutes.Count; i++)
                    {
                        Statute s = state.Statutes[i];
                        if (s.IsValid && s.Axis == axis && s.Hierarchy < winner.Hierarchy) Invalidate(s, InvalidReasons.Preempted, turn);
                    }
                }
            }
        }

        private static void Invalidate(Statute s, int reason, int turn)
        {
            s.IsValid = false;
            s.InvalidReason = reason;
            s.InvalidatedTurn = turn;
        }

        /// <summary>RIA preview (design v0.6 2): clipped dictionary delta (with the nudge factor) times (1 - ambiguity). No state change.</summary>
        public Result<RiaPreview> Preview(string text)
        {
            var s = ParseStatute(text, 0, 1);
            if (!s.IsOk) return Result<RiaPreview>.Fail(s.Error);
            var p = new RiaPreview { Axis = s.Value.Axis, Ambiguity = s.Value.Ambiguity };
            if (s.Value.Axis >= 0)
            {
                int clipped = Meta.EffectiveDelta(s.Value.Delta, s.Value.Nudge, false, _data.Balance);
                p.Score = (int)(((long)clipped * (Constants.Scale - s.Value.Ambiguity)) / Constants.Scale);
            }
            return Result<RiaPreview>.Ok(p);
        }
    }

    public sealed class RiaPreview
    {
        public int Axis;
        public int Score;
        public int Ambiguity;
    }

    /// <summary>W2 meta attributes (spec 4): nudge, compliance cost, omnibus, capture. Pure functions of the balance values.</summary>
    public static class Meta
    {
        private const ulong OmnibusSalt = 0x4F4D4E4942555321UL;

        /// <summary>
        /// Effective delta of one statute: clip to the delta range, nudge (x0.8 for [ナッジ] only), capture (x1.5 on a fixed axis),
        /// then clip again so the per-statute range [-300, +300] always holds.
        /// </summary>
        public static int EffectiveDelta(int rawDelta, int nudge, bool axisCaptured, Balance bal)
        {
            long d = FixedPoint.Clamp(rawDelta, -Constants.DeltaClip, Constants.DeltaClip);
            if (nudge == NudgeKinds.Nudge) d = (d * bal.NudgeDeltaMul) / Constants.Scale;
            if (axisCaptured) d = (d * bal.CaptureDeltaMul) / Constants.Scale;
            return (int)FixedPoint.Clamp(d, -Constants.DeltaClip, Constants.DeltaClip);
        }

        /// <summary>
        /// Compliance cost of one statute (a positive rate): the fixed cost, halved for either nudge kind,
        /// then x0.7 once the omnibus has fired. The order is fixed: nudge first, omnibus second.
        /// </summary>
        public static int StatuteCost(int nudge, bool omnibusFired, Balance bal)
        {
            long c = bal.ComplianceCost;
            if (nudge != NudgeKinds.None) c = (c * bal.NudgeCostMul) / Constants.Scale;
            if (omnibusFired) c = (c * bal.OmnibusCostMul) / Constants.Scale;
            return (int)c;
        }

        /// <summary>Applied rate for a zone: minus the summed cost, doubled for a zone whose indicator is below the small threshold, clipped to -X.</summary>
        public static int ComplianceRate(int costSum, long zoneIndicator, Balance bal)
        {
            long t = costSum;
            if (zoneIndicator < bal.ComplianceSmallIndicator) t = (t * bal.ComplianceSmallMul) / Constants.Scale;
            return (int)-FixedPoint.Clamp(t, 0, bal.ZoneRateLimit);
        }

        /// <summary>Regulatory axis hit by the omnibus hidden-cover risk: a pure function of the seed (own SplitMix64 stream).</summary>
        public static int OmnibusAxis(int seed, Balance bal)
        {
            var rng = new SplitMix64(unchecked((ulong)seed ^ OmnibusSalt));
            return bal.OmnibusAxes[(int)rng.NextBelow(bal.OmnibusAxes.Length)];
        }
    }

    /// <summary>Distortion templates (spec 7, W2 spec 3): map, rule, economic and event.</summary>
    public static class Distortion
    {
        /// <summary>Map distortion: rate = signed w * MAP / SCALE, clipped to [-X, +X].</summary>
        public static int MapRate(int w, Balance bal)
        {
            long r = ((long)w * bal.MapCoefficient) / Constants.Scale;
            return (int)FixedPoint.Clamp(r, -bal.ZoneRateLimit, bal.ZoneRateLimit);
        }

        /// <summary>
        /// Rule distortion (W2 spec 3.1): additive change of the interpretation strictness.
        /// delta = w * RULE * (1000 + ambiguity) / SCALE^2, clipped to [-X, +X]. Ambiguity (0..1000) at most doubles the coefficient.
        /// </summary>
        public static int RuleDelta(int w, int ambiguity, Balance bal)
        {
            long coef = ((long)bal.RuleCoefficient * (Constants.Scale + ambiguity)) / Constants.Scale;
            long d = ((long)w * coef) / Constants.Scale;
            return (int)FixedPoint.Clamp(d, -bal.ZoneRateLimit, bal.ZoneRateLimit);
        }

        /// <summary>Largest ambiguity among the valid statutes that hit the axis (0 when none).</summary>
        public static int AxisAmbiguity(GameState state, int axis)
        {
            int max = 0;
            for (int i = 0; i < state.Statutes.Count; i++)
            {
                Statute s = state.Statutes[i];
                if (s.IsValid && s.Axis == axis && s.Ambiguity > max) max = s.Ambiguity;
            }
            return max;
        }

        /// <summary>0 = lax, 1 = standard, 2 = strict (W2 spec 3.1).</summary>
        public static int Interpretation(int strictness, Balance bal)
        {
            if (strictness > bal.StrictAbove) return 2;
            if (strictness < bal.LaxBelow) return 0;
            return 1;
        }

        /// <summary>
        /// Economic distortion (W2 spec 3.2): rate = w * ECONOMIC / SCALE; with the fiscal weight at or above FiscalHigh the
        /// rate is multiplied by FiscalHighMul / SCALE (1.5), at or below FiscalLow by FiscalLowMul / SCALE (0.5). Clipped to [-X, +X].
        /// </summary>
        public static int EconomicRate(int w, int fiscalW, Balance bal)
        {
            long r = ((long)w * bal.EconomicCoefficient) / Constants.Scale;
            if (fiscalW >= bal.FiscalHigh) r = (r * bal.FiscalHighMul) / Constants.Scale;
            else if (fiscalW <= bal.FiscalLow) r = (r * bal.FiscalLowMul) / Constants.Scale;
            return (int)FixedPoint.Clamp(r, -bal.ZoneRateLimit, bal.ZoneRateLimit);
        }

        /// <summary>
        /// Event distortion (loophole): always harmful. Magnitude = (|w_rep| + excess * EXCESS_UNIT) * EVENT / SCALE,
        /// clipped to X, applied with a negative sign.
        /// </summary>
        public static int EventRate(int wRep, int excess, Balance bal)
        {
            long input = FixedPoint.Abs(wRep) + (long)excess * bal.EventExcessUnit;
            long mag = (input * bal.EventCoefficient) / Constants.Scale;
            return (int)-FixedPoint.Clamp(mag, 0, bal.ZoneRateLimit);
        }

        /// <summary>Representative axis: largest |w|, ties to the smaller axis index.</summary>
        public static int RepresentativeAxis(int[] w)
        {
            int best = 0;
            for (int a = 1; a < w.Length; a++)
            {
                if (FixedPoint.Abs(w[a]) > FixedPoint.Abs(w[best])) best = a;
            }
            return best;
        }

        /// <summary>indicator += indicator * rate / SCALE (truncation toward zero). Never below zero.</summary>
        public static long ApplyRate(long indicator, int rate)
        {
            long next = indicator + (indicator * rate) / Constants.Scale;
            return next < 0 ? 0 : next;
        }
    }

    /// <summary>Ending judgement (spec 9).</summary>
    public static class EndingJudge
    {
        public static int Judge(GameState state, EndingTable table)
        {
            for (int i = 0; i < table.Hidden.Length; i++)
            {
                if (HiddenMatches(state, table.Hidden[i])) return table.Hidden[i].Id;
            }
            return Nearest(state.W, table);
        }

        /// <summary>Reference point with the smallest squared Euclidean distance; ties go to the smaller id.</summary>
        public static int Nearest(int[] w, EndingTable table)
        {
            int bestId = table.References[0].Id;
            long bestDist = long.MaxValue;
            for (int i = 0; i < table.References.Length; i++)
            {
                EndingReference r = table.References[i];
                long d = SquaredDistance(w, r.Point);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestId = r.Id;
                }
            }
            return bestId;
        }

        public static long SquaredDistance(int[] a, int[] b)
        {
            long sum = 0;
            for (int i = 0; i < a.Length; i++)
            {
                long d = (long)a[i] - b[i];
                sum += d * d;
            }
            return sum;
        }

        public static bool HiddenMatches(GameState state, HiddenEnding h)
        {
            for (int i = 0; i < h.All.Length; i++)
            {
                EndingCondition c = h.All[i];
                long v = Metric(state, c);
                bool ok = string.Equals(c.Op, ">=", StringComparison.Ordinal) ? v >= c.Value : v <= c.Value;
                if (!ok) return false;
            }
            return true;
        }

        public static long Metric(GameState state, EndingCondition c)
        {
            string m = c.Metric;
            if (string.Equals(m, EndingMetrics.W, StringComparison.Ordinal)) return state.W[c.Axis];
            if (string.Equals(m, EndingMetrics.LoopholeCount, StringComparison.Ordinal)) return state.LoopholeCount;
            if (string.Equals(m, EndingMetrics.ValidCount, StringComparison.Ordinal)) return state.ValidStatuteCount();
            if (string.Equals(m, EndingMetrics.StatuteCount, StringComparison.Ordinal)) return state.Statutes.Count;
            if (string.Equals(m, EndingMetrics.Turn, StringComparison.Ordinal)) return state.Turn;
            if (string.Equals(m, EndingMetrics.MaxAbsW, StringComparison.Ordinal))
            {
                long maxW = 0;
                for (int a = 0; a < state.W.Length; a++)
                {
                    if (FixedPoint.Abs(state.W[a]) > maxW) maxW = FixedPoint.Abs(state.W[a]);
                }
                return maxW;
            }
            if (string.Equals(m, EndingMetrics.AvgValidAmbiguity, StringComparison.Ordinal))
            {
                long sum = 0, n = 0;
                for (int i = 0; i < state.Statutes.Count; i++)
                {
                    if (!state.Statutes[i].IsValid) continue;
                    sum += state.Statutes[i].Ambiguity;
                    n++;
                }
                return n == 0 ? 0 : sum / n;
            }
            long count = 0, max = 0;
            for (int i = 0; i < state.Statutes.Count; i++)
            {
                Statute s = state.Statutes[i];
                if (s.InvalidReason == InvalidReasons.Preempted && string.Equals(m, EndingMetrics.PreemptedCount, StringComparison.Ordinal)) count++;
                if (s.InvalidReason == InvalidReasons.Expired && string.Equals(m, EndingMetrics.ExpiredCount, StringComparison.Ordinal)) count++;
                if (s.Ambiguity > max) max = s.Ambiguity;
            }
            if (string.Equals(m, EndingMetrics.MaxAmbiguity, StringComparison.Ordinal)) return max;
            return count;
        }
    }
}
