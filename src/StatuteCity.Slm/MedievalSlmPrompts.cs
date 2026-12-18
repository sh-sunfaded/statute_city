using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using StatuteCity.Core;

namespace StatuteCity.Slm
{
    /// <summary>Embedded medieval prompt templates. Kept separate from the legacy slm-prompts.json resource.</summary>
    public sealed class MedievalSlmPromptTemplates
    {
        public const string Resource = "StatuteCity.Data.medieval-slm-prompts.json";
        public int Version;
        public string System;
        public string Narrate;
        public string Interpret;

        public static Result<MedievalSlmPromptTemplates> LoadEmbedded()
        {
            try
            {
                using (Stream s = typeof(MedievalSlmPromptTemplates).Assembly.GetManifestResourceStream(Resource))
                {
                    if (s == null) return Result<MedievalSlmPromptTemplates>.Fail(ErrorCodes.InvalidData, "missing embedded resource " + Resource);
                    using (var r = new StreamReader(s, new UTF8Encoding(false), true))
                    {
                        return FromJson(r.ReadToEnd());
                    }
                }
            }
            catch (Exception ex)
            {
                return Result<MedievalSlmPromptTemplates>.Fail(ErrorCodes.Internal, "failed to read " + Resource + ": " + ex.Message);
            }
        }

        public static Result<MedievalSlmPromptTemplates> FromJson(string json)
        {
            var p = JsonParser.Parse(json);
            if (!p.IsOk) return Result<MedievalSlmPromptTemplates>.Fail(ErrorCodes.InvalidData, "medieval-slm-prompts.json: " + p.Error.Message);
            var o = p.Value;
            string Read(string key)
            {
                JsonValue v = o.Get(key);
                if (v == null || v.Kind != JsonKind.String || v.StringValue.Length == 0) return null;
                return v.StringValue;
            }
            JsonValue ver = o.Get("version");
            var t = new MedievalSlmPromptTemplates
            {
                Version = ver != null && ver.Kind == JsonKind.Integer && ver.IntValue == 1 ? 1 : 0,
                System = Read("system"),
                Narrate = Read("narrate"),
                Interpret = Read("interpret"),
            };
            if (t.Version != 1 || t.System == null || t.Narrate == null || t.Interpret == null)
                return Result<MedievalSlmPromptTemplates>.Fail(ErrorCodes.InvalidData, "medieval-slm-prompts.json: invalid version or missing template");
            if (t.Narrate.IndexOf("{facts}", StringComparison.Ordinal) < 0 || t.Interpret.IndexOf("{lawText}", StringComparison.Ordinal) < 0)
                return Result<MedievalSlmPromptTemplates>.Fail(ErrorCodes.InvalidData, "medieval-slm-prompts.json: missing placeholder");
            return Result<MedievalSlmPromptTemplates>.Ok(t);
        }
    }

    /// <summary>
    /// Pure medieval prompt builders. They accept only confirmed state and publish only the allowlisted public projection;
    /// raw W, Treasury, Seed, PRNG, future disasters, internal Risk/Roll and uninspected Condition never enter a request.
    /// </summary>
    public static class MedievalSlmPrompts
    {
        public const int MaxLawTextLength = 400;
        private static MedievalSlmPromptTemplates _templates;

        public static MedievalSlmPromptTemplates Templates
        {
            get
            {
                if (_templates == null)
                {
                    var r = MedievalSlmPromptTemplates.LoadEmbedded();
                    if (!r.IsOk) throw new InvalidOperationException(r.Error.ToString());
                    _templates = r.Value;
                }
                return _templates;
            }
        }

        public static SlmRequest ForNarration(MedievalState state)
        {
            return ForNarration(state, Templates);
        }

        public static SlmRequest ForNarration(MedievalState state, MedievalSlmPromptTemplates templates)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (templates == null) throw new ArgumentNullException(nameof(templates));
            string publicJson = MedievalPublicState.ToCanonicalJson(state);
            string facts = PublicFacts(state);
            string prompt = templates.Narrate
                .Replace("{turn}", state.Turn.ToString(CultureInfo.InvariantCulture))
                .Replace("{facts}", facts);
            return new SlmRequest
            {
                Kind = SlmKinds.Narrate,
                Prompt = prompt,
                SystemPrompt = templates.System,
                State = null,
                RulesetId = MedievalConstants.RulesetId,
                StateVersion = MedievalConstants.StateVersion,
                Turn = state.Turn,
                StateHash = MedievalStateSerializer.Hash(state),
                StateJson = publicJson,
            };
        }

        public static SlmRequest ForInterpretation(string statuteText, MedievalState state)
        {
            return ForInterpretation(statuteText, state, Templates);
        }

        public static SlmRequest ForInterpretation(string statuteText, MedievalState state, MedievalSlmPromptTemplates templates)
        {
            if (templates == null) throw new ArgumentNullException(nameof(templates));
            string prompt = templates.Interpret.Replace("{lawText}", Clip(statuteText ?? "", MaxLawTextLength));
            return new SlmRequest
            {
                Kind = SlmKinds.Interpret,
                Prompt = prompt,
                SystemPrompt = templates.System,
                StatuteText = statuteText,
                RulesetId = MedievalConstants.RulesetId,
                StateVersion = MedievalConstants.StateVersion,
                Turn = state == null ? 0 : state.Turn,
                StateHash = state == null ? null : MedievalStateSerializer.Hash(state),
                StateJson = state == null ? null : MedievalPublicState.ToCanonicalJson(state),
            };
        }

        private static string PublicFacts(MedievalState s)
        {
            var sb = new StringBuilder();
            sb.Append("ターン=").Append(s.Turn.ToString(CultureInfo.InvariantCulture));
            sb.Append("、公開有効条文数=").Append(s.ValidStatuteCount().ToString(CultureInfo.InvariantCulture));
            sb.Append("、建物数=").Append(s.Buildings.Count.ToString(CultureInfo.InvariantCulture));
            sb.Append("。地区: ");
            for (int i = 0; i < s.Districts.Count; i++)
            {
                MedievalDistrict d = s.Districts[i];
                MedievalDistrictNetworkState n = s.Network == null ? null : s.Network.Find(d.Id);
                if (i > 0) sb.Append(" / ");
                sb.Append(d.Name).Append("(地価").Append(d.LandValue.ToString(CultureInfo.InvariantCulture))
                    .Append(",人口").Append(d.Population.ToString(CultureInfo.InvariantCulture));
                if (n != null)
                {
                    sb.Append(",道路").Append(n.RoadConnected ? "接続" : "孤立")
                        .Append(",水不足").Append(n.WaterShortage.ToString(CultureInfo.InvariantCulture))
                        .Append(",水質").Append(n.WaterQuality.ToString(CultureInfo.InvariantCulture));
                }
                sb.Append(")");
            }
            int fire = 0, flood = 0;
            for (int i = 0; i < s.Disasters.Count; i++)
            {
                if (string.Equals(s.Disasters[i].Kind, "fire", StringComparison.Ordinal)) fire++;
                else if (string.Equals(s.Disasters[i].Kind, "flood", StringComparison.Ordinal)) flood++;
            }
            sb.Append("。確定災害: 火災").Append(fire.ToString(CultureInfo.InvariantCulture))
                .Append("件、洪水").Append(flood.ToString(CultureInfo.InvariantCulture))
                .Append("件、修繕").Append(s.Repairs.Count.ToString(CultureInfo.InvariantCulture)).Append("件。");
            int latest = 0;
            for (int i = 0; i < s.Statutes.Count; i++) if (s.Statutes[i].CreatedTurn > latest) latest = s.Statutes[i].CreatedTurn;
            var laws = new StringBuilder();
            for (int i = 0; i < s.Statutes.Count; i++)
            {
                Statute st = s.Statutes[i];
                if (st.CreatedTurn != latest) continue;
                if (laws.Length > 0) laws.Append("／");
                laws.Append("「").Append(st.RawText).Append("」");
            }
            sb.Append("最新ターンの確定条文(データ): ").Append(laws.Length == 0 ? "なし" : Clip(laws.ToString(), MaxLawTextLength)).Append("。");
            return sb.ToString();
        }

        private static string Clip(string s, int max)
        {
            if (s.Length <= max) return s;
            int n = max;
            if (char.IsHighSurrogate(s[n - 1])) n--;
            return s.Substring(0, n);
        }
    }
}
