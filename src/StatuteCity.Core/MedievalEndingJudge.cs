using System;

namespace StatuteCity.Core
{
    public sealed class MedievalEndingReference
    {
        public int Id;
        public string Name;
        public int[] Point;         // length 16, fixed-point integers
    }

    public sealed class MedievalEndingCondition
    {
        public string Metric;       // see MedievalEndingMetrics
        public int Axis;            // only for metric "w"
        public string Op;           // ">=" or "<="
        public long Value;
    }

    public sealed class MedievalHiddenEnding
    {
        public int Id;
        public string Name;
        public MedievalEndingCondition[] All;   // AND of all conditions
    }

    public static class MedievalEndingMetrics
    {
        public const string W = "w";
        public const string LoopholeCount = "loopholeCount";
        public const string ValidCount = "validCount";
        public const string StatuteCount = "statuteCount";
        public const string PreemptedCount = "preemptedCount";
        public const string ExpiredCount = "expiredCount";
        public const string MaxAmbiguity = "maxAmbiguity";
        public const string MaxAbsW = "maxAbsW";
        public const string AvgValidAmbiguity = "avgValidAmbiguity";
        public const string Turn = "turn";

        // Medieval-city metrics (A8).
        public const string BuildingCount = "buildingCount";
        public const string Population = "population";
        public const string LandValue = "landValue";
        public const string AvgCondition = "avgCondition";
        public const string FireCount = "fireCount";
        public const string FloodCount = "floodCount";
        public const string RepairCount = "repairCount";
        public const string RoadConnectedCount = "roadConnectedCount";
        public const string IsolatedDistrictCount = "isolatedDistrictCount";
        public const string WaterSupply = "waterSupply";
        public const string WaterPollution = "waterPollution";
        public const string WaterShortage = "waterShortage";
        public const string Treasury = "treasury";

        internal static bool IsKnown(string m)
        {
            return string.Equals(m, W, StringComparison.Ordinal)
                || string.Equals(m, LoopholeCount, StringComparison.Ordinal)
                || string.Equals(m, ValidCount, StringComparison.Ordinal)
                || string.Equals(m, StatuteCount, StringComparison.Ordinal)
                || string.Equals(m, PreemptedCount, StringComparison.Ordinal)
                || string.Equals(m, ExpiredCount, StringComparison.Ordinal)
                || string.Equals(m, MaxAmbiguity, StringComparison.Ordinal)
                || string.Equals(m, MaxAbsW, StringComparison.Ordinal)
                || string.Equals(m, AvgValidAmbiguity, StringComparison.Ordinal)
                || string.Equals(m, Turn, StringComparison.Ordinal)
                || string.Equals(m, BuildingCount, StringComparison.Ordinal)
                || string.Equals(m, Population, StringComparison.Ordinal)
                || string.Equals(m, LandValue, StringComparison.Ordinal)
                || string.Equals(m, AvgCondition, StringComparison.Ordinal)
                || string.Equals(m, FireCount, StringComparison.Ordinal)
                || string.Equals(m, FloodCount, StringComparison.Ordinal)
                || string.Equals(m, RepairCount, StringComparison.Ordinal)
                || string.Equals(m, RoadConnectedCount, StringComparison.Ordinal)
                || string.Equals(m, IsolatedDistrictCount, StringComparison.Ordinal)
                || string.Equals(m, WaterSupply, StringComparison.Ordinal)
                || string.Equals(m, WaterPollution, StringComparison.Ordinal)
                || string.Equals(m, WaterShortage, StringComparison.Ordinal)
                || string.Equals(m, Treasury, StringComparison.Ordinal);
        }
    }

    public sealed class MedievalEndingTable
    {
        public MedievalEndingReference[] References = new MedievalEndingReference[0];   // sorted by Id
        public MedievalHiddenEnding[] Hidden = new MedievalHiddenEnding[0];             // sorted by Id
    }

    /// <summary>
    /// Ending judgement for the medieval-city core (plan A, task A8). Hidden endings are independent AND
    /// conditions checked in ascending Id order and take priority; references use squared Euclidean distance
    /// on the 16 medieval axes with ties to the smaller Id.
    /// </summary>
    public static class MedievalEndingJudge
    {
        public static int Judge(MedievalState state, MedievalEndingTable table)
        {
            if (table == null || table.References == null || table.References.Length == 0) return 0;
            if (table.Hidden != null)
            {
                var hidden = new MedievalHiddenEnding[table.Hidden.Length];
                for (int i = 0; i < table.Hidden.Length; i++) hidden[i] = table.Hidden[i];
                Array.Sort(hidden, (a, b) => a.Id.CompareTo(b.Id));
                for (int i = 0; i < hidden.Length; i++)
                {
                    if (HiddenMatches(state, hidden[i])) return hidden[i].Id;
                }
            }
            return Nearest(state.W, table);
        }

        public static int Nearest(int[] w, MedievalEndingTable table)
        {
            int bestId = table.References[0].Id;
            long bestDist = long.MaxValue;
            var sorted = new MedievalEndingReference[table.References.Length];
            for (int i = 0; i < table.References.Length; i++) sorted[i] = table.References[i];
            Array.Sort(sorted, (a, b) => a.Id.CompareTo(b.Id));
            for (int i = 0; i < sorted.Length; i++)
            {
                MedievalEndingReference r = sorted[i];
                long d = SquaredDistance(w, r.Point);
                if (d < bestDist || (d == bestDist && r.Id < bestId))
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
            for (int i = 0; i < a.Length && i < b.Length; i++)
            {
                long d = (long)a[i] - b[i];
                sum += d * d;
            }
            return sum;
        }

        public static bool HiddenMatches(MedievalState state, MedievalHiddenEnding h)
        {
            if (state == null || h == null || h.All == null) return false;
            for (int i = 0; i < h.All.Length; i++)
            {
                MedievalEndingCondition c = h.All[i];
                long v = Metric(state, c);
                bool ok = string.Equals(c.Op, ">=", StringComparison.Ordinal) ? v >= c.Value : v <= c.Value;
                if (!ok) return false;
            }
            return true;
        }

        public static long Metric(MedievalState state, MedievalEndingCondition c)
        {
            if (state == null || c == null) return 0;
            string m = c.Metric;
            if (string.Equals(m, MedievalEndingMetrics.W, StringComparison.Ordinal))
            {
                if (c.Axis < 0 || c.Axis >= state.W.Length) return 0;
                return state.W[c.Axis];
            }
            if (string.Equals(m, MedievalEndingMetrics.LoopholeCount, StringComparison.Ordinal)) return state.LoopholeCount;
            if (string.Equals(m, MedievalEndingMetrics.ValidCount, StringComparison.Ordinal)) return state.ValidStatuteCount();
            if (string.Equals(m, MedievalEndingMetrics.StatuteCount, StringComparison.Ordinal)) return state.Statutes.Count;
            if (string.Equals(m, MedievalEndingMetrics.Turn, StringComparison.Ordinal)) return state.Turn;
            if (string.Equals(m, MedievalEndingMetrics.MaxAbsW, StringComparison.Ordinal))
            {
                long maxW = 0;
                for (int a = 0; a < state.W.Length; a++)
                {
                    if (FixedPoint.Abs(state.W[a]) > maxW) maxW = FixedPoint.Abs(state.W[a]);
                }
                return maxW;
            }
            if (string.Equals(m, MedievalEndingMetrics.AvgValidAmbiguity, StringComparison.Ordinal))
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
            if (string.Equals(m, MedievalEndingMetrics.BuildingCount, StringComparison.Ordinal)) return state.Buildings.Count;
            if (string.Equals(m, MedievalEndingMetrics.Population, StringComparison.Ordinal))
            {
                long sum = 0;
                for (int i = 0; i < state.Districts.Count; i++) sum += state.Districts[i].Population;
                return sum;
            }
            if (string.Equals(m, MedievalEndingMetrics.LandValue, StringComparison.Ordinal))
            {
                long sum = 0;
                for (int i = 0; i < state.Districts.Count; i++) sum += state.Districts[i].LandValue;
                return sum;
            }
            if (string.Equals(m, MedievalEndingMetrics.AvgCondition, StringComparison.Ordinal))
            {
                if (state.Buildings.Count == 0) return 0;
                long sum = 0;
                for (int i = 0; i < state.Buildings.Count; i++) sum += state.Buildings[i].Condition;
                return sum / state.Buildings.Count;
            }
            if (string.Equals(m, MedievalEndingMetrics.FireCount, StringComparison.Ordinal))
            {
                long count = 0;
                for (int i = 0; i < state.Disasters.Count; i++)
                {
                    if (string.Equals(state.Disasters[i].Kind, "fire", StringComparison.Ordinal)) count++;
                }
                return count;
            }
            if (string.Equals(m, MedievalEndingMetrics.FloodCount, StringComparison.Ordinal))
            {
                long count = 0;
                for (int i = 0; i < state.Disasters.Count; i++)
                {
                    if (string.Equals(state.Disasters[i].Kind, "flood", StringComparison.Ordinal)) count++;
                }
                return count;
            }
            if (string.Equals(m, MedievalEndingMetrics.RepairCount, StringComparison.Ordinal)) return state.Repairs.Count;
            if (string.Equals(m, MedievalEndingMetrics.RoadConnectedCount, StringComparison.Ordinal))
            {
                long count = 0;
                if (state.Network != null)
                {
                    for (int i = 0; i < state.Network.Districts.Count; i++)
                    {
                        if (state.Network.Districts[i].RoadConnected) count++;
                    }
                }
                return count;
            }
            if (string.Equals(m, MedievalEndingMetrics.IsolatedDistrictCount, StringComparison.Ordinal))
            {
                long count = 0;
                if (state.Network != null)
                {
                    for (int i = 0; i < state.Network.Districts.Count; i++)
                    {
                        if (!state.Network.Districts[i].RoadConnected) count++;
                    }
                }
                return count;
            }
            if (string.Equals(m, MedievalEndingMetrics.WaterSupply, StringComparison.Ordinal))
                return state.Network == null ? 0 : state.Network.TotalWaterSupply;
            if (string.Equals(m, MedievalEndingMetrics.WaterPollution, StringComparison.Ordinal))
                return state.Network == null ? 0 : state.Network.TotalWaterPollution;
            if (string.Equals(m, MedievalEndingMetrics.WaterShortage, StringComparison.Ordinal))
            {
                long sum = 0;
                if (state.Network != null)
                {
                    for (int i = 0; i < state.Network.Districts.Count; i++) sum += state.Network.Districts[i].WaterShortage;
                }
                return sum;
            }
            if (string.Equals(m, MedievalEndingMetrics.Treasury, StringComparison.Ordinal)) return state.Treasury;

            long countStatutes = 0, maxAmbiguity = 0;
            for (int i = 0; i < state.Statutes.Count; i++)
            {
                Statute s = state.Statutes[i];
                if (s.InvalidReason == InvalidReasons.Preempted && string.Equals(m, MedievalEndingMetrics.PreemptedCount, StringComparison.Ordinal)) countStatutes++;
                if (s.InvalidReason == InvalidReasons.Expired && string.Equals(m, MedievalEndingMetrics.ExpiredCount, StringComparison.Ordinal)) countStatutes++;
                if (s.Ambiguity > maxAmbiguity) maxAmbiguity = s.Ambiguity;
            }
            if (string.Equals(m, MedievalEndingMetrics.MaxAmbiguity, StringComparison.Ordinal)) return maxAmbiguity;
            return countStatutes;
        }
    }
}
