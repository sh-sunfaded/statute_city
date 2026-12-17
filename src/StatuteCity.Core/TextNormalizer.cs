using System;
using System.Text;

namespace StatuteCity.Core
{
    public static class TextNormalizer
    {
        /// <summary>NFKC normalization (spec 4.1). Invalid UTF-16 input is reported as a failure.</summary>
        public static Result<string> Nfkc(string text)
        {
            if (text == null) return Result<string>.Fail(ErrorCodes.InvalidInput, "text is null");
            try
            {
                return Result<string>.Ok(text.Normalize(NormalizationForm.FormKC));
            }
            catch (Exception ex)
            {
                return Result<string>.Fail(ErrorCodes.InvalidInput, "text cannot be normalized: " + ex.Message);
            }
        }

        /// <summary>Whitespace test used by the core. Fixed set, independent of culture and Unicode tables.</summary>
        public static bool IsSpace(char c)
        {
            return c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '　';
        }

        public static bool IsBlank(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (!IsSpace(s[i])) return false;
            }
            return true;
        }
    }

    /// <summary>Result of parsing the leading tags of a statute.</summary>
    public sealed class ParsedTags
    {
        public int? SunsetTurns;
        public int Hierarchy = Constants.HierarchyDefault;
        public int Ambiguity = Constants.AmbiguityDefault;
        public int Nudge = NudgeKinds.None;
        public string Body = "";
    }

    /// <summary>
    /// Parses leading tags such as [期限:5][階層:2][曖昧:300] (spec 4). Input must already be NFKC-normalized,
    /// so full-width brackets and colons have become ASCII. Values out of range are clipped.
    /// </summary>
    public static class TagParser
    {
        public const string SunsetKey = "期限";
        public const string HierarchyKey = "階層";
        public const string AmbiguityKey = "曖昧";
        public const string NudgeTag = "ナッジ";
        public const string NudgeExplainedTag = "ナッジ+説明";

        // Values of 期限 meaning "no sunset".
        private static readonly string[] NoSunsetWords = { "なし", "無", "無期限" };

        // Upper bound used when parsing integers, to avoid overflow. Anything larger is clipped anyway.
        private const long ParseCap = 1000000000L;

        public static ParsedTags Parse(string normalized)
        {
            var tags = new ParsedTags();
            int pos = 0;
            int n = normalized.Length;
            while (true)
            {
                int p = pos;
                while (p < n && TextNormalizer.IsSpace(normalized[p])) p++;
                if (p >= n || normalized[p] != '[') break;
                int close = normalized.IndexOf(']', p + 1);
                if (close < 0) break;
                string inner = normalized.Substring(p + 1, close - p - 1);
                int colon = inner.IndexOf(':');
                if (colon < 0)
                {
                    // Flag tags without a value: [ナッジ] and [ナッジ+説明].
                    string flag = Trim(inner);
                    if (string.Equals(flag, NudgeTag, StringComparison.Ordinal)) tags.Nudge = NudgeKinds.Nudge;
                    else if (string.Equals(flag, NudgeExplainedTag, StringComparison.Ordinal)) tags.Nudge = NudgeKinds.NudgePlusExplanation;
                    else break;
                    pos = close + 1;
                    continue;
                }
                if (colon == 0) break;
                string key = Trim(inner.Substring(0, colon));
                string value = Trim(inner.Substring(colon + 1));
                Apply(tags, key, value);
                pos = close + 1;
            }
            tags.Body = normalized.Substring(pos);
            return tags;
        }

        private static void Apply(ParsedTags tags, string key, string value)
        {
            if (string.Equals(key, SunsetKey, StringComparison.Ordinal))
            {
                for (int i = 0; i < NoSunsetWords.Length; i++)
                {
                    if (string.Equals(value, NoSunsetWords[i], StringComparison.Ordinal))
                    {
                        tags.SunsetTurns = null;
                        return;
                    }
                }
                long v;
                if (TryParseInteger(value, out v)) tags.SunsetTurns = (int)FixedPoint.Clamp(v, Constants.SunsetMin, Constants.SunsetMax);
                return;
            }
            if (string.Equals(key, HierarchyKey, StringComparison.Ordinal))
            {
                long v;
                if (TryParseInteger(value, out v)) tags.Hierarchy = (int)FixedPoint.Clamp(v, Constants.HierarchyMin, Constants.HierarchyMax);
                return;
            }
            if (string.Equals(key, AmbiguityKey, StringComparison.Ordinal))
            {
                long v;
                if (TryParseFixed(value, out v)) tags.Ambiguity = (int)FixedPoint.Clamp(v, Constants.AmbiguityMin, Constants.AmbiguityMax);
                return;
            }
            // Unknown tag keys are ignored.
        }

        private static string Trim(string s)
        {
            int a = 0, b = s.Length;
            while (a < b && TextNormalizer.IsSpace(s[a])) a++;
            while (b > a && TextNormalizer.IsSpace(s[b - 1])) b--;
            return s.Substring(a, b - a);
        }

        /// <summary>ASCII integer with optional sign. Saturates at +-ParseCap.</summary>
        public static bool TryParseInteger(string s, out long value)
        {
            value = 0;
            int i = 0;
            bool neg = false;
            if (i < s.Length && (s[i] == '-' || s[i] == '+'))
            {
                neg = s[i] == '-';
                i++;
            }
            if (i >= s.Length) return false;
            long acc = 0;
            for (; i < s.Length; i++)
            {
                char c = s[i];
                if (c < '0' || c > '9') return false;
                if (acc < ParseCap) acc = acc * 10 + (c - '0');
            }
            if (acc > ParseCap) acc = ParseCap;
            value = neg ? -acc : acc;
            return true;
        }

        /// <summary>
        /// Fixed-point value. "0.3" means 300 (decimal fraction, digits past the third are truncated);
        /// a value without a decimal point is already fixed-point ("300" means 300).
        /// </summary>
        public static bool TryParseFixed(string s, out long value)
        {
            value = 0;
            int dot = s.IndexOf('.');
            if (dot < 0) return TryParseInteger(s, out value);
            string intPart = s.Substring(0, dot);
            string frac = s.Substring(dot + 1);
            bool neg = intPart.Length > 0 && intPart[0] == '-';
            long ip;
            if (intPart.Length == 0 || string.Equals(intPart, "-", StringComparison.Ordinal) || string.Equals(intPart, "+", StringComparison.Ordinal))
            {
                ip = 0;
            }
            else if (!TryParseInteger(intPart, out ip))
            {
                return false;
            }
            if (frac.Length == 0) return false;
            long fp = 0;
            for (int i = 0; i < frac.Length; i++)
            {
                char c = frac[i];
                if (c < '0' || c > '9') return false;
                if (i < 3) fp = fp * 10 + (c - '0');
            }
            for (int i = frac.Length; i < 3; i++) fp *= 10;
            long absInt = ip < 0 ? -ip : ip;
            long mag = absInt * Constants.Scale + fp;
            value = neg ? -mag : mag;
            return true;
        }
    }

    /// <summary>Dictionary lookup result for one statute body.</summary>
    public sealed class KeywordMatch
    {
        public KeywordEntry Entry;   // null when nothing matched
    }

    /// <summary>
    /// Keyword lookup (spec 4.3-4.5). Every keyword found anywhere in the body (ordinal search) is a candidate.
    /// The winner is the longest keyword; ties go to the larger priority, then to the ordinal-smallest keyword.
    /// The dictionary is scanned in its sorted order, so the result never depends on enumeration order.
    /// </summary>
    public static class KeywordMatcher
    {
        public static KeywordEntry Match(string body, KeywordEntry[] sortedKeywords)
        {
            KeywordEntry best = null;
            for (int i = 0; i < sortedKeywords.Length; i++)
            {
                KeywordEntry k = sortedKeywords[i];
                if (body.IndexOf(k.Keyword, StringComparison.Ordinal) < 0) continue;
                if (best == null || Better(k, best)) best = k;
            }
            return best;
        }

        private static bool Better(KeywordEntry a, KeywordEntry b)
        {
            if (a.Keyword.Length != b.Keyword.Length) return a.Keyword.Length > b.Keyword.Length;
            if (a.Priority != b.Priority) return a.Priority > b.Priority;
            return string.CompareOrdinal(a.Keyword, b.Keyword) < 0;
        }
    }
}
