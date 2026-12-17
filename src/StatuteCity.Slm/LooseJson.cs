using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace StatuteCity.Slm
{
    /// <summary>
    /// Tolerant JSON reader for what the model API sends back. The core reader refuses non-integer numbers (the core has no
    /// floating point), but the API answer contains some (e.g. avgLogprobs), so this one accepts any valid JSON.
    /// Values: Dictionary&lt;string, object&gt;, List&lt;object&gt;, string, double, bool, null. Not used for anything that
    /// reaches game state.
    /// </summary>
    internal static class LooseJson
    {
        private const int MaxDepth = 64;

        public static bool TryParse(string text, out object value)
        {
            value = null;
            if (text == null) return false;
            int pos = 0;
            if (!ReadValue(text, ref pos, 0, out value)) return false;
            SkipSpace(text, ref pos);
            return pos == text.Length;
        }

        private static void SkipSpace(string s, ref int p)
        {
            while (p < s.Length && (s[p] == ' ' || s[p] == '\t' || s[p] == '\n' || s[p] == '\r')) p++;
        }

        private static bool ReadValue(string s, ref int p, int depth, out object v)
        {
            v = null;
            if (depth > MaxDepth) return false;
            SkipSpace(s, ref p);
            if (p >= s.Length) return false;
            char c = s[p];
            if (c == '{')
            {
                p++;
                var d = new Dictionary<string, object>();
                SkipSpace(s, ref p);
                if (p < s.Length && s[p] == '}') { p++; v = d; return true; }
                while (true)
                {
                    SkipSpace(s, ref p);
                    if (!ReadString(s, ref p, out string key)) return false;
                    SkipSpace(s, ref p);
                    if (p >= s.Length || s[p] != ':') return false;
                    p++;
                    if (!ReadValue(s, ref p, depth + 1, out object item)) return false;
                    d[key] = item;
                    SkipSpace(s, ref p);
                    if (p >= s.Length) return false;
                    if (s[p] == ',') { p++; continue; }
                    if (s[p] == '}') { p++; break; }
                    return false;
                }
                v = d;
                return true;
            }
            if (c == '[')
            {
                p++;
                var list = new List<object>();
                SkipSpace(s, ref p);
                if (p < s.Length && s[p] == ']') { p++; v = list; return true; }
                while (true)
                {
                    if (!ReadValue(s, ref p, depth + 1, out object item)) return false;
                    list.Add(item);
                    SkipSpace(s, ref p);
                    if (p >= s.Length) return false;
                    if (s[p] == ',') { p++; continue; }
                    if (s[p] == ']') { p++; break; }
                    return false;
                }
                v = list;
                return true;
            }
            if (c == '"')
            {
                if (!ReadString(s, ref p, out string str)) return false;
                v = str;
                return true;
            }
            if (string.CompareOrdinal(s, p, "true", 0, 4) == 0) { p += 4; v = true; return true; }
            if (string.CompareOrdinal(s, p, "false", 0, 5) == 0) { p += 5; v = false; return true; }
            if (string.CompareOrdinal(s, p, "null", 0, 4) == 0) { p += 4; v = null; return true; }
            int start = p;
            if (p < s.Length && s[p] == '-') p++;
            while (p < s.Length && ((s[p] >= '0' && s[p] <= '9') || s[p] == '.' || s[p] == 'e' || s[p] == 'E' || s[p] == '+' || s[p] == '-')) p++;
            if (p == start) return false;
            if (!double.TryParse(s.Substring(start, p - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double num)) return false;
            v = num;
            return true;
        }

        private static bool ReadString(string s, ref int p, out string result)
        {
            result = null;
            if (p >= s.Length || s[p] != '"') return false;
            p++;
            var sb = new StringBuilder();
            while (p < s.Length)
            {
                char c = s[p++];
                if (c == '"') { result = sb.ToString(); return true; }
                if (c < 0x20) return false;
                if (c != '\\') { sb.Append(c); continue; }
                if (p >= s.Length) return false;
                char e = s[p++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (p + 4 > s.Length) return false;
                        if (!int.TryParse(s.Substring(p, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code)) return false;
                        sb.Append((char)code);
                        p += 4;
                        break;
                    default: return false;
                }
            }
            return false;
        }
    }
}
