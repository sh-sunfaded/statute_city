using System;
using System.Threading.Tasks;
using StatuteCity.Core;

namespace StatuteCity.Slm
{
    /// <summary>
    /// Provider whose API key can change while the game runs (the settings screen saves a key, or clears it). The key is read
    /// at every request: with a key the Gemini API is called, without one the template provider answers directly, so a missing
    /// key is never an error and never counts as a fallback (W2 spec 2.6).
    /// </summary>
    public sealed class SwitchableGeminiProvider : ISlmProvider
    {
        private readonly Func<string> _keySource;
        private readonly IHttpTransport _http;
        private readonly SlmPromptTemplates _templates;
        private readonly ISlmProvider _template;
        private readonly int _budgetMs;

        public SwitchableGeminiProvider(Func<string> keySource, IHttpTransport http, SlmPromptTemplates templates, ISlmProvider template, int budgetMs = SlmService.DefaultTimeoutMs)
        {
            _keySource = keySource;
            _http = http;
            _templates = templates;
            _template = template;
            _budgetMs = budgetMs;
        }

        /// <summary>True when the next request would call the model.</summary>
        public bool HasKey
        {
            get { return GeminiSlmProvider.HasKey(SafeKey()); }
        }

        public Task<Result<string>> GenerateAsync(SlmRequest request)
        {
            string key = SafeKey();
            if (!GeminiSlmProvider.HasKey(key)) return _template.GenerateAsync(request);
            return new GeminiSlmProvider(key.Trim(), _http, _templates, _budgetMs).GenerateAsync(request);
        }

        private string SafeKey()
        {
            try { return _keySource == null ? null : _keySource(); }
            catch (Exception) { return null; }
        }
    }
}
