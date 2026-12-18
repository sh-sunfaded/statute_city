namespace StatuteCity.Bridge
{
    /// <summary>Settings of the inspection bridge. The server always binds to 127.0.0.1.</summary>
    public sealed class BridgeOptions
    {
        public const string ProtocolVersion = "1";

        /// <summary>Explicit ruleset selection. Null/empty means the legacy 3-zone default.</summary>
        public string RulesetId;

        /// <summary>State version paired with RulesetId. Ignored when RulesetId is empty.</summary>
        public int StateVersion;

        /// <summary>TCP port. 0 picks a free port; the actual port is written to bridge.json.</summary>
        public int Port;

        /// <summary>Bearer token. Null or empty generates a random 256-bit token.</summary>
        public string Token;

        /// <summary>Where to write bridge.json. Null skips writing it.</summary>
        public string BridgeJsonPath;

        /// <summary>Directory for /screenshot output files.</summary>
        public string ScreenshotDirectory = "screenshots";

        /// <summary>Seed of the state the session holds before the first /reset.</summary>
        public int InitialSeed;

        public int MaxHeaderBytes = 16 * 1024;
        public int MaxBodyBytes = 256 * 1024;
        public int MaxStatutesPerTurn = 64;
        public int MaxStatuteLength = 2000;
        public int ReadTimeoutMs = 5000;

        /// <summary>How long a request waits for the game thread before answering 503.</summary>
        public int DispatchTimeoutMs = 10000;

        public int ScreenshotTimeoutMs = 15000;
        public int LogCapacity = 2000;

        /// <summary>
        /// Model behind /narrate and /interpret. Null uses the deterministic template provider only.
        /// A provider that fails, is slower than SlmTimeoutMs or answers outside the schema is replaced by the template answer.
        /// </summary>
        public StatuteCity.Slm.ISlmProvider SlmProvider;

        /// <summary>Longest wait for the model before the template answer is used (design v0.6: a description in 3 to 6 s).</summary>
        public int SlmTimeoutMs = StatuteCity.Slm.SlmService.DefaultTimeoutMs;
    }
}
