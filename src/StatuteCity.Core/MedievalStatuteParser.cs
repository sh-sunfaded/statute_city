using System;
using System.Collections.Generic;
using System.Globalization;

namespace StatuteCity.Core
{
    /// <summary>
    /// Statute parsing, keyword mapping and hierarchy/sunset rules for the medieval-city core (plan A, task A5).
    /// Reuses TextNormalizer.Nfkc, TagParser and the Statute type; the medieval keyword dictionary is A-only test data.
    /// </summary>
    public static class MedievalStatuteParser
    {
        public static Result<Statute> ParseStatute(string text, int turn, int index, MedievalCoreData data)
        {
            if (data == null) return Result<Statute>.Fail(ErrorCodes.InvalidInput, "core data is null");
            var n = TextNormalizer.Nfkc(text);
            if (!n.IsOk) return Result<Statute>.Fail(n.Error);
            string raw = n.Value;
            ParsedTags tags = TagParser.Parse(raw);
            if (TextNormalizer.IsBlank(tags.Body))
            {
                return Result<Statute>.Fail(ErrorCodes.InvalidInput, "statute " + index.ToString(CultureInfo.InvariantCulture) + " has no body text");
            }
            MedievalKeyword k = Match(tags.Body, data.Keywords);
            var s = new Statute
            {
                Id = "s" + turn.ToString(CultureInfo.InvariantCulture) + "-" + index.ToString(CultureInfo.InvariantCulture),
                RawText = raw,
                SunsetTurns = tags.SunsetTurns,
                Hierarchy = tags.Hierarchy,
                Ambiguity = tags.Ambiguity,
                Nudge = tags.Nudge,
                IsValid = true,
                CreatedTurn = turn,
                ExpiresTurn = tags.SunsetTurns.HasValue ? turn + tags.SunsetTurns.Value : int.MaxValue,
                Axis = k == null ? MedievalConstants.NoAxis : k.Axis,
                Delta = k == null ? 0 : k.Delta,
                Keyword = k == null ? null : k.Keyword,
                InvalidReason = InvalidReasons.None,
                InvalidatedTurn = 0,
            };
            return Result<Statute>.Ok(s);
        }

        /// <summary>
        /// Longest keyword wins; ties go to the larger priority, then the ordinal-smallest keyword.
        /// The dictionary is already sorted ordinally, and the scan does not depend on input order.
        /// </summary>
        public static MedievalKeyword Match(string body, MedievalKeyword[] sortedKeywords)
        {
            if (string.IsNullOrEmpty(body) || sortedKeywords == null) return null;
            MedievalKeyword best = null;
            for (int i = 0; i < sortedKeywords.Length; i++)
            {
                MedievalKeyword k = sortedKeywords[i];
                if (k == null || string.IsNullOrEmpty(k.Keyword)) continue;
                if (body.IndexOf(k.Keyword, StringComparison.Ordinal) < 0) continue;
                if (best == null || Better(k, best)) best = k;
            }
            return best;
        }

        private static bool Better(MedievalKeyword a, MedievalKeyword b)
        {
            if (a.Keyword.Length != b.Keyword.Length) return a.Keyword.Length > b.Keyword.Length;
            if (a.Priority != b.Priority) return a.Priority > b.Priority;
            return string.CompareOrdinal(a.Keyword, b.Keyword) < 0;
        }

        /// <summary>
        /// Within a turn: only the highest-level fresh statute on an axis stays valid (earlier wins ties).
        /// Across turns: a strictly higher new level preempts older lower-level statutes, and a new lower level is
        /// preempted itself; equal levels coexist. Statutes without an axis are never preempted.
        /// </summary>
        public static void ApplyHierarchy(List<Statute> existing, List<Statute> fresh, int turn)
        {
            if (fresh == null) return;
            if (existing == null) existing = new List<Statute>();
            for (int axis = 0; axis < MedievalConstants.AxisCount; axis++)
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
                for (int i = 0; i < existing.Count; i++)
                {
                    Statute s = existing[i];
                    if (s.IsValid && s.Axis == axis && s.Hierarchy > existingMax) existingMax = s.Hierarchy;
                }
                if (existingMax == 0) continue;

                if (winner.Hierarchy < existingMax)
                {
                    Invalidate(winner, InvalidReasons.Preempted, turn);
                }
                else if (winner.Hierarchy > existingMax)
                {
                    for (int i = 0; i < existing.Count; i++)
                    {
                        Statute s = existing[i];
                        if (s.IsValid && s.Axis == axis && s.Hierarchy < winner.Hierarchy) Invalidate(s, InvalidReasons.Preempted, turn);
                    }
                }
            }
        }

        public static void ApplySunset(List<Statute> statutes, int turn)
        {
            if (statutes == null) return;
            for (int i = 0; i < statutes.Count; i++)
            {
                Statute s = statutes[i];
                if (s.IsValid && s.ExpiresTurn <= turn) Invalidate(s, InvalidReasons.Expired, turn);
            }
        }

        private static void Invalidate(Statute s, int reason, int turn)
        {
            s.IsValid = false;
            s.InvalidReason = reason;
            s.InvalidatedTurn = turn;
        }
    }
}
