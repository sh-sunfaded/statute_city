using System;
using System.IO;
using System.Reflection;
using System.Text;
using StatuteCity.Core;

namespace StatuteCity.Slm
{
    /// <summary>Prompt templates and request settings (data/slm-prompts.json, embedded). Version-controlled with the code.</summary>
    public sealed class SlmPromptTemplates
    {
        public const string Resource = "StatuteCity.Data.slm-prompts.json";

        public int Version;
        public string Model;
        public string Endpoint;            // contains {model}
        public int RequestTimeoutMs;
        public int[] BackoffMs;            // waits before the 1st, 2nd, ... retry after an HTTP 429
        public int TemperatureMilli;
        public int TopPMilli;
        public int MaxOutputTokens;
        public string System;
        public string Narrate;
        public string Interpret;

        public string Url
        {
            get { return Endpoint.Replace("{model}", Model); }
        }

        public static Result<SlmPromptTemplates> LoadEmbedded()
        {
            try
            {
                using (Stream s = typeof(SlmPromptTemplates).Assembly.GetManifestResourceStream(Resource))
                {
                    if (s == null) return Result<SlmPromptTemplates>.Fail(ErrorCodes.InvalidData, "missing embedded resource " + Resource);
                    using (var r = new StreamReader(s, new UTF8Encoding(false), true))
                    {
                        return FromJson(r.ReadToEnd());
                    }
                }
            }
            catch (Exception ex)
            {
                return Result<SlmPromptTemplates>.Fail(ErrorCodes.Internal, "failed to read " + Resource + ": " + ex.Message);
            }
        }

        public static Result<SlmPromptTemplates> FromJson(string json)
        {
            var p = JsonParser.Parse(json);
            if (!p.IsOk) return Result<SlmPromptTemplates>.Fail(ErrorCodes.InvalidData, "slm-prompts.json: " + p.Error.Message);
            JsonValue o = p.Value;
            string err = null;
            Func<JsonValue, string, string> str = (obj, key) =>
            {
                JsonValue v = obj == null ? null : obj.Get(key);
                if (v == null || v.Kind != JsonKind.String || v.StringValue.Length == 0) { if (err == null) err = "missing or empty string '" + key + "'"; return ""; }
                return v.StringValue;
            };
            Func<JsonValue, string, int, int, int> num = (obj, key, min, max) =>
            {
                JsonValue v = obj == null ? null : obj.Get(key);
                if (v == null || v.Kind != JsonKind.Integer || v.IntValue < min || v.IntValue > max) { if (err == null) err = "missing or out-of-range integer '" + key + "'"; return 0; }
                return (int)v.IntValue;
            };
            var t = new SlmPromptTemplates();
            t.Version = num(o, "version", 1, int.MaxValue);
            t.Model = str(o, "model");
            t.Endpoint = str(o, "endpoint");
            t.RequestTimeoutMs = num(o, "requestTimeoutMs", 1, 600000);
            t.System = str(o, "system");
            t.Narrate = str(o, "narrate");
            t.Interpret = str(o, "interpret");
            JsonValue gen = o.Get("generation");
            if (gen == null || gen.Kind != JsonKind.Object) err = err ?? "missing object 'generation'";
            else
            {
                t.TemperatureMilli = num(gen, "temperatureMilli", 0, 2000);
                t.TopPMilli = num(gen, "topPMilli", 0, 1000);
                t.MaxOutputTokens = num(gen, "maxOutputTokens", 1, 100000);
            }
            JsonValue bo = o.Get("backoffMs");
            if (bo == null || bo.Kind != JsonKind.Array) err = err ?? "missing array 'backoffMs'";
            else
            {
                t.BackoffMs = new int[bo.Items.Count];
                for (int i = 0; i < bo.Items.Count; i++)
                {
                    JsonValue v = bo.Items[i];
                    if (v.Kind != JsonKind.Integer || v.IntValue < 0 || v.IntValue > 600000) err = err ?? "invalid backoffMs entry";
                    else t.BackoffMs[i] = (int)v.IntValue;
                }
            }
            if (err == null && t.Endpoint.IndexOf("{model}", StringComparison.Ordinal) < 0) err = "endpoint must contain {model}";
            if (err != null) return Result<SlmPromptTemplates>.Fail(ErrorCodes.InvalidData, "slm-prompts.json: " + err);
            return Result<SlmPromptTemplates>.Ok(t);
        }
    }
}
