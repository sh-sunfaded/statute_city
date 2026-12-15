using System.Collections.Generic;
using System.Text;

namespace StatuteCity.Core
{
    public enum JsonKind
    {
        Null,
        Bool,
        Integer,
        String,
        Array,
        Object
    }

    /// <summary>
    /// Minimal JSON value. Numbers are integers only (the core has no floating point).
    /// Object members are kept in a list in source order; lookups use ordinal comparison.
    /// </summary>
    public sealed class JsonValue
    {
        public readonly JsonKind Kind;
        public readonly bool BoolValue;
        public readonly long IntValue;
        public readonly string StringValue;
        public readonly List<JsonValue> Items;
        public readonly List<KeyValuePair<string, JsonValue>> Members;

        private JsonValue(JsonKind kind, bool b, long i, string s, List<JsonValue> items, List<KeyValuePair<string, JsonValue>> members)
        {
            Kind = kind;
            BoolValue = b;
            IntValue = i;
            StringValue = s;
            Items = items;
            Members = members;
        }

        public static readonly JsonValue Null = new JsonValue(JsonKind.Null, false, 0, null, null, null);

        public static JsonValue Bool(bool b)
        {
            return new JsonValue(JsonKind.Bool, b, 0, null, null, null);
        }

        public static JsonValue Int(long i)
        {
            return new JsonValue(JsonKind.Integer, false, i, null, null, null);
        }

        public static JsonValue Str(string s)
        {
            if (s == null) return Null;
            return new JsonValue(JsonKind.String, false, 0, s, null, null);
        }

        public static JsonValue Arr(List<JsonValue> items)
        {
            return new JsonValue(JsonKind.Array, false, 0, null, items ?? new List<JsonValue>(), null);
        }

        public static JsonValue Obj(List<KeyValuePair<string, JsonValue>> members)
        {
            return new JsonValue(JsonKind.Object, false, 0, null, null, members ?? new List<KeyValuePair<string, JsonValue>>());
        }

        /// <summary>Returns the member with the given key (ordinal), or null when absent or not an object.</summary>
        public JsonValue Get(string key)
        {
            if (Kind != JsonKind.Object) return null;
            for (int i = 0; i < Members.Count; i++)
            {
                if (string.Equals(Members[i].Key, key, System.StringComparison.Ordinal)) return Members[i].Value;
            }
            return null;
        }
    }

    /// <summary>Builder for JSON objects used by the canonical writer.</summary>
    public sealed class JsonObjectBuilder
    {
        private readonly List<KeyValuePair<string, JsonValue>> _members = new List<KeyValuePair<string, JsonValue>>();

        public JsonObjectBuilder Add(string key, JsonValue value)
        {
            _members.Add(new KeyValuePair<string, JsonValue>(key, value ?? JsonValue.Null));
            return this;
        }

        public JsonObjectBuilder Add(string key, long value)
        {
            return Add(key, JsonValue.Int(value));
        }

        public JsonObjectBuilder Add(string key, bool value)
        {
            return Add(key, JsonValue.Bool(value));
        }

        public JsonObjectBuilder Add(string key, string value)
        {
            return Add(key, JsonValue.Str(value));
        }

        public JsonObjectBuilder AddNullable(string key, int? value)
        {
            return Add(key, value.HasValue ? JsonValue.Int(value.Value) : JsonValue.Null);
        }

        public JsonValue Build()
        {
            return JsonValue.Obj(_members);
        }
    }

    /// <summary>Strict JSON parser (RFC 8259 subset: integers only). Never throws.</summary>
    public static class JsonParser
    {
        private const int MaxDepth = 64;

        public static Result<JsonValue> Parse(string text)
        {
            if (text == null) return Result<JsonValue>.Fail(ErrorCodes.JsonParse, "input is null");
            var p = new State(text);
            p.SkipWs();
            JsonValue v;
            string err = p.ParseValue(0, out v);
            if (err != null) return Result<JsonValue>.Fail(ErrorCodes.JsonParse, err + " at " + p.Pos);
            p.SkipWs();
            if (p.Pos != text.Length) return Result<JsonValue>.Fail(ErrorCodes.JsonParse, "trailing characters at " + p.Pos);
            return Result<JsonValue>.Ok(v);
        }

        private sealed class State
        {
            private readonly string _s;
            public int Pos;

            public State(string s)
            {
                _s = s;
                Pos = 0;
                // Skip a UTF-8 BOM if the caller kept it.
                if (_s.Length > 0 && _s[0] == '﻿') Pos = 1;
            }

            public void SkipWs()
            {
                while (Pos < _s.Length)
                {
                    char c = _s[Pos];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r') Pos++;
                    else break;
                }
            }

            public string ParseValue(int depth, out JsonValue value)
            {
                value = null;
                if (depth > MaxDepth) return "nesting too deep";
                if (Pos >= _s.Length) return "unexpected end";
                char c = _s[Pos];
                if (c == '{') return ParseObject(depth, out value);
                if (c == '[') return ParseArray(depth, out value);
                if (c == '"')
                {
                    string s;
                    string e = ParseString(out s);
                    if (e != null) return e;
                    value = JsonValue.Str(s);
                    return null;
                }
                if (c == '-' || (c >= '0' && c <= '9')) return ParseInteger(out value);
                if (Match("true")) { value = JsonValue.Bool(true); return null; }
                if (Match("false")) { value = JsonValue.Bool(false); return null; }
                if (Match("null")) { value = JsonValue.Null; return null; }
                return "unexpected character";
            }

            private bool Match(string literal)
            {
                if (Pos + literal.Length > _s.Length) return false;
                if (string.CompareOrdinal(_s, Pos, literal, 0, literal.Length) != 0) return false;
                Pos += literal.Length;
                return true;
            }

            private string ParseObject(int depth, out JsonValue value)
            {
                value = null;
                Pos++; // {
                var members = new List<KeyValuePair<string, JsonValue>>();
                SkipWs();
                if (Pos < _s.Length && _s[Pos] == '}')
                {
                    Pos++;
                    value = JsonValue.Obj(members);
                    return null;
                }
                while (true)
                {
                    SkipWs();
                    if (Pos >= _s.Length || _s[Pos] != '"') return "expected key";
                    string key;
                    string e = ParseString(out key);
                    if (e != null) return e;
                    for (int i = 0; i < members.Count; i++)
                    {
                        if (string.Equals(members[i].Key, key, System.StringComparison.Ordinal)) return "duplicate key '" + key + "'";
                    }
                    SkipWs();
                    if (Pos >= _s.Length || _s[Pos] != ':') return "expected ':'";
                    Pos++;
                    SkipWs();
                    JsonValue v;
                    e = ParseValue(depth + 1, out v);
                    if (e != null) return e;
                    members.Add(new KeyValuePair<string, JsonValue>(key, v));
                    SkipWs();
                    if (Pos >= _s.Length) return "unexpected end in object";
                    if (_s[Pos] == ',') { Pos++; continue; }
                    if (_s[Pos] == '}') { Pos++; break; }
                    return "expected ',' or '}'";
                }
                value = JsonValue.Obj(members);
                return null;
            }

            private string ParseArray(int depth, out JsonValue value)
            {
                value = null;
                Pos++; // [
                var items = new List<JsonValue>();
                SkipWs();
                if (Pos < _s.Length && _s[Pos] == ']')
                {
                    Pos++;
                    value = JsonValue.Arr(items);
                    return null;
                }
                while (true)
                {
                    SkipWs();
                    JsonValue v;
                    string e = ParseValue(depth + 1, out v);
                    if (e != null) return e;
                    items.Add(v);
                    SkipWs();
                    if (Pos >= _s.Length) return "unexpected end in array";
                    if (_s[Pos] == ',') { Pos++; continue; }
                    if (_s[Pos] == ']') { Pos++; break; }
                    return "expected ',' or ']'";
                }
                value = JsonValue.Arr(items);
                return null;
            }

            private string ParseString(out string result)
            {
                result = null;
                Pos++; // opening quote
                var sb = new StringBuilder();
                while (true)
                {
                    if (Pos >= _s.Length) return "unterminated string";
                    char c = _s[Pos++];
                    if (c == '"') break;
                    if (c < 0x20) return "control character in string";
                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }
                    if (Pos >= _s.Length) return "unterminated escape";
                    char e = _s[Pos++];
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
                            if (Pos + 4 > _s.Length) return "bad unicode escape";
                            int code = 0;
                            for (int i = 0; i < 4; i++)
                            {
                                int h = HexValue(_s[Pos + i]);
                                if (h < 0) return "bad unicode escape";
                                code = code * 16 + h;
                            }
                            Pos += 4;
                            sb.Append((char)code);
                            break;
                        default:
                            return "unknown escape";
                    }
                }
                result = sb.ToString();
                return null;
            }

            private static int HexValue(char c)
            {
                if (c >= '0' && c <= '9') return c - '0';
                if (c >= 'a' && c <= 'f') return c - 'a' + 10;
                if (c >= 'A' && c <= 'F') return c - 'A' + 10;
                return -1;
            }

            private string ParseInteger(out JsonValue value)
            {
                value = null;
                bool neg = false;
                if (_s[Pos] == '-')
                {
                    neg = true;
                    Pos++;
                }
                if (Pos >= _s.Length || _s[Pos] < '0' || _s[Pos] > '9') return "expected digit";
                if (_s[Pos] == '0' && Pos + 1 < _s.Length && _s[Pos + 1] >= '0' && _s[Pos + 1] <= '9') return "leading zero";
                // Accumulate as a negative number so long.MinValue is representable.
                long acc = 0;
                while (Pos < _s.Length && _s[Pos] >= '0' && _s[Pos] <= '9')
                {
                    int d = _s[Pos] - '0';
                    if (acc < (long.MinValue + d) / 10) return "integer overflow";
                    acc = acc * 10 - d;
                    Pos++;
                }
                if (Pos < _s.Length && (_s[Pos] == '.' || _s[Pos] == 'e' || _s[Pos] == 'E'))
                {
                    return "non-integer numbers are not allowed (use fixed-point integers)";
                }
                if (!neg)
                {
                    if (acc == long.MinValue) return "integer overflow";
                    acc = -acc;
                }
                value = JsonValue.Int(acc);
                return null;
            }
        }
    }

    /// <summary>
    /// Canonical JSON writer (spec 10): object keys sorted by ordinal comparison, integers only,
    /// no insignificant whitespace, minimal escaping, non-ASCII written as-is (UTF-8 when encoded).
    /// </summary>
    public static class CanonicalJson
    {
        public static string Write(JsonValue value)
        {
            var sb = new StringBuilder();
            WriteValue(sb, value);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, JsonValue v)
        {
            if (v == null)
            {
                sb.Append("null");
                return;
            }
            switch (v.Kind)
            {
                case JsonKind.Null:
                    sb.Append("null");
                    break;
                case JsonKind.Bool:
                    sb.Append(v.BoolValue ? "true" : "false");
                    break;
                case JsonKind.Integer:
                    sb.Append(v.IntValue.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    break;
                case JsonKind.String:
                    WriteString(sb, v.StringValue);
                    break;
                case JsonKind.Array:
                    sb.Append('[');
                    for (int i = 0; i < v.Items.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        WriteValue(sb, v.Items[i]);
                    }
                    sb.Append(']');
                    break;
                case JsonKind.Object:
                    var keys = new List<KeyValuePair<string, JsonValue>>(v.Members);
                    keys.Sort(CompareMembers);
                    sb.Append('{');
                    for (int i = 0; i < keys.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        WriteString(sb, keys[i].Key);
                        sb.Append(':');
                        WriteValue(sb, keys[i].Value);
                    }
                    sb.Append('}');
                    break;
            }
        }

        private static int CompareMembers(KeyValuePair<string, JsonValue> a, KeyValuePair<string, JsonValue> b)
        {
            return string.CompareOrdinal(a.Key, b.Key);
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
