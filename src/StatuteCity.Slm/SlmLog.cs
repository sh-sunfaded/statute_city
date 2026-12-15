using System.Collections.Generic;
using System.Threading.Tasks;
using StatuteCity.Core;

namespace StatuteCity.Slm
{
    /// <summary>One answered request as the player saw it (after validation and fallback).</summary>
    public sealed class SlmLogEntry
    {
        public string Key;
        public string Kind;
        public string Text;
        public string Source;
    }

    /// <summary>
    /// Record of the SLM answers of a run, one canonical JSON object per line. Replaying a run feeds these answers back
    /// instead of calling the model, so what the player saw is reproduced exactly (design v0.6 7).
    /// </summary>
    public sealed class SlmLog
    {
        private readonly object _gate = new object();
        private readonly List<SlmLogEntry> _entries = new List<SlmLogEntry>();

        public void Add(SlmLogEntry e)
        {
            lock (_gate) _entries.Add(e);
        }

        public List<SlmLogEntry> Entries()
        {
            lock (_gate) return new List<SlmLogEntry>(_entries);
        }

        public List<string> ToLines()
        {
            var lines = new List<string>();
            foreach (SlmLogEntry e in Entries())
            {
                lines.Add(CanonicalJson.Write(new JsonObjectBuilder().Add("key", e.Key).Add("kind", e.Kind).Add("source", e.Source).Add("text", e.Text).Build()));
            }
            return lines;
        }

        public static Result<SlmLog> FromLines(IEnumerable<string> lines)
        {
            var log = new SlmLog();
            int n = 0;
            foreach (string line in lines)
            {
                n++;
                if (string.IsNullOrWhiteSpace(line)) continue;
                var p = JsonParser.Parse(line);
                if (!p.IsOk || p.Value.Kind != JsonKind.Object) return Result<SlmLog>.Fail(ErrorCodes.InvalidInput, "slm log line " + n + " is not a JSON object");
                string key = Str(p.Value, "key"), kind = Str(p.Value, "kind"), text = Str(p.Value, "text"), source = Str(p.Value, "source");
                if (key == null || kind == null || text == null || source == null) return Result<SlmLog>.Fail(ErrorCodes.InvalidInput, "slm log line " + n + " is missing a field");
                log.Add(new SlmLogEntry { Key = key, Kind = kind, Text = text, Source = source });
            }
            return Result<SlmLog>.Ok(log);
        }

        private static string Str(JsonValue o, string k)
        {
            JsonValue v = o.Get(k);
            return v != null && v.Kind == JsonKind.String ? v.StringValue : null;
        }
    }

    /// <summary>Answers from a recorded log (first entry per key). A request that was never recorded fails.</summary>
    public sealed class ReplaySlmProvider : ISlmProvider
    {
        private readonly Dictionary<string, string> _byKey = new Dictionary<string, string>(System.StringComparer.Ordinal);

        public ReplaySlmProvider(SlmLog log)
        {
            foreach (SlmLogEntry e in log.Entries()) if (!_byKey.ContainsKey(e.Key)) _byKey.Add(e.Key, e.Text);
        }

        public Task<Result<string>> GenerateAsync(SlmRequest request)
        {
            string text;
            if (_byKey.TryGetValue(request.Key, out text)) return Task.FromResult(Result<string>.Ok(text));
            return Task.FromResult(Result<string>.Fail(ErrorCodes.InvalidInput, "no recorded answer for key " + request.Key));
        }
    }
}
