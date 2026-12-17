using System;
using System.Diagnostics;
using System.Threading.Tasks;
using StatuteCity.Core;

namespace StatuteCity.Slm
{
    /// <summary>
    /// The only way the game talks to the model. It runs the primary provider off the caller's thread with a timeout,
    /// validates the answer against the schema, falls back to the deterministic provider on error, timeout or invalid
    /// output, and records what the player was shown. It never throws and never touches game state.
    /// </summary>
    public sealed class SlmService
    {
        public const int DefaultTimeoutMs = 6000;

        private readonly ISlmProvider _primary;
        private readonly ISlmProvider _fallback;
        private readonly int _timeoutMs;

        public SlmLog Log { get; }

        /// <summary>
        /// Raised after every answer, from whatever thread finished the request (not the game thread). The UI uses it to show
        /// the narration and the "offline, template text" notice. A handler that throws is ignored.
        /// </summary>
        public event Action<SlmOutcome> OutcomeProduced;

        public SlmService(ISlmProvider primary, ISlmProvider fallback, int timeoutMs = DefaultTimeoutMs, SlmLog log = null)
        {
            _primary = primary;
            _fallback = fallback;
            _timeoutMs = timeoutMs;
            Log = log ?? new SlmLog();
        }

        private static string CombineDetail(string detail, string diagnostics)
        {
            if (string.IsNullOrEmpty(detail)) return diagnostics;
            return string.IsNullOrEmpty(diagnostics) ? detail : detail + "; " + diagnostics;
        }

        public async Task<Result<SlmOutcome>> RunAsync(SlmRequest request)
        {
            if (request == null) return Result<SlmOutcome>.Fail(ErrorCodes.InvalidInput, "request is null");
            var sw = Stopwatch.StartNew();
            string reason = null;
            string text = null;
            string detail = null;
            try
            {
                // Task.Run so that a provider that blocks synchronously still cannot hold the caller past the timeout.
                Task<Result<string>> t = Task.Run(() => _primary.GenerateAsync(request));
                Task done = await Task.WhenAny(t, Task.Delay(_timeoutMs)).ConfigureAwait(false);
                if (done != t)
                {
                    reason = SlmFallbackReasons.Timeout;
                    detail = "no answer within " + _timeoutMs.ToString(System.Globalization.CultureInfo.InvariantCulture) + " ms";
                }
                else
                {
                    Result<string> r = await t.ConfigureAwait(false);
                    if (!r.IsOk)
                    {
                        reason = SlmFallbackReasons.Error;
                        detail = r.Error.Message;
                    }
                    else
                    {
                        Result<string> v = SlmValidator.Validate(request.Kind, r.Value);
                        if (v.IsOk) text = v.Value;
                        else { reason = SlmFallbackReasons.Invalid; detail = v.Error.Message; }
                    }
                }
            }
            catch (Exception)
            {
                reason = SlmFallbackReasons.Error;
            }

            string source = SlmSources.Primary;
            if (text == null && reason == SlmFallbackReasons.Invalid && string.Equals(request.Kind, SlmKinds.Interpret, StringComparison.Ordinal))
            {
                // W2 spec 2.4: a hint that fails validation becomes "no effect" instead of the template's guess.
                source = SlmSources.Fallback;
                text = SlmValidator.ToText(SlmValidator.NeutralHint());
            }
            if (text == null)
            {
                source = SlmSources.Fallback;
                Result<string> f = await _fallback.GenerateAsync(request).ConfigureAwait(false);
                if (!f.IsOk) return Result<SlmOutcome>.Fail(f.Error);
                Result<string> v = SlmValidator.Validate(request.Kind, f.Value);
                if (!v.IsOk) return Result<SlmOutcome>.Fail(ErrorCodes.Internal, "the fallback provider answered outside the schema: " + v.Error.Message);
                text = v.Value;
            }

            var outcome = new SlmOutcome
            {
                Kind = request.Kind,
                Key = request.Key,
                Text = text,
                Source = source,
                FallbackReason = reason,
                Detail = CombineDetail(detail, request.Diagnostics),
                ElapsedMs = sw.ElapsedMilliseconds,
            };
            Log.Add(new SlmLogEntry { Key = outcome.Key, Kind = outcome.Kind, Text = outcome.Text, Source = outcome.Source });
            Action<SlmOutcome> handler = OutcomeProduced;
            if (handler != null)
            {
                try { handler(outcome); }
                catch (Exception) { }
            }
            return Result<SlmOutcome>.Ok(outcome);
        }
    }
}
