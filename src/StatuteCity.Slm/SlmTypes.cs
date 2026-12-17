using System.Threading.Tasks;
using StatuteCity.Core;

namespace StatuteCity.Slm
{
    /// <summary>What a request asks the model for.</summary>
    public static class SlmKinds
    {
        /// <summary>A short description of the city's current situation (free text).</summary>
        public const string Narrate = "narrate";
        /// <summary>A structured hint for one statute: which axis it moves and in which direction (closed schema).</summary>
        public const string Interpret = "interpret";
    }

    /// <summary>Where the text of an outcome came from.</summary>
    public static class SlmSources
    {
        public const string Primary = "primary";
        public const string Fallback = "fallback";
    }

    /// <summary>Why the fallback was used instead of the primary provider.</summary>
    public static class SlmFallbackReasons
    {
        public const string Error = "error";
        public const string Timeout = "timeout";
        public const string Invalid = "invalid";
    }

    /// <summary>
    /// One question for a provider. Prompt is a pure function of the context, and Key is the SHA-256 of kind and
    /// prompt, so the same situation always has the same key (the replay log is looked up by it).
    /// </summary>
    public sealed class SlmRequest
    {
        public string Kind;
        public string Prompt;
        /// <summary>System instruction sent with the prompt by providers that have one (not part of Key). Null when there is none.</summary>
        public string SystemPrompt;
        /// <summary>Snapshot for narration (a private clone). Null for interpretation.</summary>
        public GameState State;
        /// <summary>Statute text for interpretation. Null for narration.</summary>
        public string StatuteText;
        /// <summary>
        /// Set by a provider: a short, non-secret note about the call (HTTP status, finish reason, token counts). It is only
        /// shown to the developer (bridge answers); it never reaches the player or the replay log and never contains the key.
        /// </summary>
        public string Diagnostics;

        public string Key
        {
            get { return StateSerializer.Sha256Hex(Kind + "\n" + Prompt); }
        }
    }

    /// <summary>
    /// A text generator. Implementations may be slow (on-device model) and may fail; they must not touch game state.
    /// The task may complete with a failed Result but should not throw (the service guards against it anyway).
    /// </summary>
    public interface ISlmProvider
    {
        Task<Result<string>> GenerateAsync(SlmRequest request);
    }

    /// <summary>Validated answer to a request, plus how it was obtained. Timing is informational only.</summary>
    public sealed class SlmOutcome
    {
        public string Kind;
        public string Key;
        public string Text;
        public string Source;
        public string FallbackReason;
        /// <summary>Why the fallback was used, or how the model call went (see SlmRequest.Diagnostics). Developer information only.</summary>
        public string Detail;
        public long ElapsedMs;
    }

    /// <summary>Closed-schema interpretation hint. Axis is -1 (with direction "none") when the statute moves nothing.</summary>
    public sealed class InterpretationHint
    {
        public int Axis;
        public string Direction;   // "up" | "down" | "none"
    }
}
