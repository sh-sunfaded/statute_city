namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// Presentation constants of the desk, copied from the previous game (imperial-decree src/ui/desk/deskConstants.ts and
    /// styles.css .desk-grid) per UI spec v1.0 §6. Not balance values: nothing here reaches the deterministic core.
    /// Lengths are canvas units (dp on a phone).
    /// </summary>
    public static class DeskConstants
    {
        /// <summary>Header strip (title, HUD, settings). deskConstants HEADER_HEIGHT_PX.</summary>
        public const float HeaderHeight = 52f;

        /// <summary>Gap between columns and between papers in a column (.desk-grid gap).</summary>
        public const float Gap = 22f;
        /// <summary>Desk padding (.desk: 16px 24px 32px), trimmed at the bottom for a phone in landscape.</summary>
        public const float PadX = 24f;
        public const float PadTop = 4f;
        public const float PadBottom = 16f;

        // Column widths (.desk-grid, columns swapped on 2026-12-18: documents left, newspaper and ledger right).
        public const float LeftMin = 280f;
        public const float LeftMax = 400f;
        public const float CenterMin = 420f;
        public const float RightMin = 320f;
        public const float RightMax = 380f;

        /// <summary>Below this safe-area width the desk uses two columns and tabs; below TwoColumnMin one column (spec §2, I-39).</summary>
        public const float ThreeColumnMin = 1280f;
        /// <summary>
        /// 900 (was 1100): a landscape phone (about 960 units) gets two columns and tabs, the default the edge 40 neo device check
        /// chose once its findings 2 and 5 were fixed (UI spec §11 D7, prototype v1.2; see docs/ui-desk.md).
        /// </summary>
        public const float TwoColumnMin = 900f;

        /// <summary>Panel open / bring-to-hand transition (FOCUS_TRANSITION_MS).</summary>
        public const float FocusSeconds = 0.35f;
        /// <summary>paper-fade (--fade-ms).</summary>
        public const float FadeSeconds = 0.4f;
        /// <summary>Stamp (STAMP_ANIMATION_MS).</summary>
        public const float StampSeconds = 1.0f;
        /// <summary>"Reduce motion" replacements (REDUCED_FADE_MS, REDUCED_STAMP_MS).</summary>
        public const float ReducedFadeSeconds = 0.12f;
        public const float ReducedStampSeconds = 0.2f;
        /// <summary>paper-fade moves the paper up by 4px while it fades in.</summary>
        public const float FadeRise = 4f;

        /// <summary>Text scales (TEXT_SCALES).</summary>
        public static readonly float[] TextScales = { 1f, 1.15f, 1.3f };

        /// <summary>Automatic performance adjustment (LOW_FPS_THRESHOLD, LOW_FPS_WINDOW_MS, FPS_SAMPLE_WINDOW_MS).</summary>
        public const float LowFpsThreshold = 45f;
        public const float LowFpsWindowSeconds = 3f;
        public const float FpsSampleSeconds = 1f;

        /// <summary>Newspaper tilt (.newspaper rotate(-0.6deg)) and map tilt (.map-canvas rotate(0.4deg)).</summary>
        public const float NewspaperTiltDeg = -0.6f;
        public const float MapTiltDeg = 0.4f;

        /// <summary>Seal button (.seal-button): 72px circle; the press sinks 3px, the rim shadow is 4px.</summary>
        public const float SealSize = 72f;

        /// <summary>Smallest touch target (about 48dp).</summary>
        public const float TouchTarget = 48f;

        /// <summary>Toast duration (W2 spec 2.5, unchanged).</summary>
        public const float ToastSeconds = 4f;
    }
}
