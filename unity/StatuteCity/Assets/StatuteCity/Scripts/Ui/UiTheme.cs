using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// Colours and type sizes of the desk UI, copied from the previous game (imperial-decree src/ui/theme.ts and styles.css)
    /// as the UI spec v1.0 §3/§4 asks. Low saturation everywhere; vermilion is the only accent. Sizes are CSS px of the previous
    /// game, used here as canvas units (one unit = one dp on a phone, see UiMetrics.Scale).
    /// </summary>
    public static class UiTheme
    {
        // --- palette (theme.ts) ---
        public static readonly Color Desk = Hex(0x3B2A1A);
        public static readonly Color Paper = Hex(0xE8DCC0);
        public static readonly Color Ink = Hex(0x2B1D0E);
        public static readonly Color Vermilion = Hex(0xA63A2E);
        public static readonly Color Land = Hex(0x7A8B5A);
        public static readonly Color Water = Hex(0x5A7A8B);
        public static readonly Color Warning = Hex(0x7A2A2A);
        public static readonly Color Road = Hex(0x9C8460);

        /// <summary>ink 62% (styles.css --ink-soft).</summary>
        public static readonly Color InkSoft = WithAlpha(Ink, 0.62f);
        /// <summary>ink 18% (styles.css --ink-faint).</summary>
        public static readonly Color InkFaint = WithAlpha(Ink, 0.18f);
        /// <summary>paper-coloured text on the wood (header, notes on the desk).</summary>
        public static readonly Color PaperOnDesk = WithAlpha(Paper, 0.85f);

        // --- categoryTint (theme.ts). Zone colours are a fixed manual palette (decision D3). ---
        public static readonly Color TintHousing = Hex(0xD9C9A3);
        public static readonly Color TintInfrastructure = Hex(0xB8B39A);
        public static readonly Color TintEconomy = Hex(0xC9AD7A);
        public static readonly Color TintAdministration = Vermilion;
        public static readonly Color TintSocial = Hex(0xA9B39A);
        public static readonly Color TintSecurity = Hex(0x8F8A80);

        // --- seal (styles.css .seal-button) ---
        public static readonly Color SealLight = Hex(0xC0574A);
        public static readonly Color SealDark = Hex(0x7E2A21);
        public static readonly Color SealRim = Hex(0x5E1F18);

        // --- type sizes (UI spec §4) ---
        public const float MastheadSize = 13f;      // serif bold, letter spacing 0.25em, 3px double rule below
        public const float HeadlineSize = 23f;      // serif bold, line height 1.35
        public const float SubheadSize = 15f;       // serif bold
        public const float NewsBodySize = 13f;      // serif light, line height 1.7
        public const float NewsFrontBodySize = 14f;
        public const float SectionLabelSize = 10f;  // sans, letter spacing 0.2em, ink-soft
        public const float PanelTitleSize = 12f;    // sans, letter spacing 0.3em
        public const float LedgerLabelSize = 12f;   // sans, ink-soft
        public const float LedgerValueSize = 18f;   // serif bold
        public const float LedgerDeltaSize = 11f;   // sans, ink-soft
        public const float StatuteInputSize = 15f;  // sans (D5), line height 1.7
        public const float SealGlyphSize = 30f;     // serif bold, paper colour
        public const float TitleSize = 22f;         // header title, serif bold, letter spacing 0.2em
        public const float YearSize = 18f;          // header turn, serif
        public const float NoteSize = 12f;          // sans notes
        public const float SmallNoteSize = 11f;
        public const float ZoneNameSize = 15f;      // serif, "small" on the map

        /// <summary>CSS letter-spacing in em to the TMP characterSpacing unit (1/100 em).</summary>
        public static float Em(float em)
        {
            return em * 100f;
        }

        /// <summary>
        /// CSS line-height to the TMP lineSpacing unit (1/100 em added to the font's own line height). Noto CJK's own line
        /// height is about 1.448 em, so line-height 1.7 is +25 and 1.35 is -10.
        /// </summary>
        public static float LineHeight(float cssLineHeight)
        {
            return (cssLineHeight - 1.448f) * 100f;
        }

        public static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        public static Color WithAlpha(Color c, float a)
        {
            return new Color(c.r, c.g, c.b, a);
        }

        /// <summary>Hex string for TMP rich text colour tags.</summary>
        public static string Tag(Color c)
        {
            return "#" + ColorUtility.ToHtmlStringRGBA(c);
        }
    }
}
