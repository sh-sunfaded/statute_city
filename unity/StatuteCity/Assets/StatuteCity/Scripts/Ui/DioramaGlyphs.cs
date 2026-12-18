using System.Collections.Generic;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// The seventeen building symbols of the previous game (imperial-decree src/ui/map/glyphs/buildingGlyphs.ts,
    /// author's own CC0), ported as their 24x24 SVG path definitions. Statute City's terrain model shows five of them as
    /// side textures on its building boxes (Resources/Ui/Glyphs: residential, tenement, market, granary, workshop); the
    /// full table stays here for reference and later kinds.
    /// </summary>
    public static class DioramaGlyphs
    {
        public const float Box = 24f;
        public const float Stroke = 1.6f;

        public static readonly string[] ActiveNames = { "residential", "tenement", "market", "granary", "workshop" };

        public static readonly Dictionary<string, string> Paths = new Dictionary<string, string>
        {
            // Residential: gabled house
            { "residential", "M4 12 L12 5 L20 12 M6 11 V19 H18 V11 M10.5 19 V15 H13.5 V19" },
            // Tenement: long row houses
            { "tenement", "M2 11 L5 7 H19 L22 11 Z M3 11 V18 H21 V11 M8 11 V18 M12 11 V18 M16 11 V18" },
            // Manor: main house inside a wall
            { "manor", "M3 3 H21 V21 H3 Z M7 13 L12 8 L17 13 M8 12 V17 H16 V12 M10.5 21 V19 H13.5 V21" },
            // Road: two shoulder lines
            { "road", "M2 9 H22 M2 15 H22 M6 12 H8 M11 12 H13 M16 12 H18" },
            // Well: frame and stonework
            { "well", "M12 7 A5 5 0 1 1 11.99 7 Z M8 4 V20 M16 4 V20 M4 8 H20 M4 16 H20" },
            // Granary: large gable and loading door
            { "granary", "M3 11 L12 4 L21 11 Z M5 11 V20 H19 V11 M9 20 V15 H15 V20" },
            // Market: square and stalls
            { "market", "M4 4 H20 V20 H4 Z M7 7 H10 V10 H7 Z M14 7 H17 V10 H14 Z M7 14 H10 V17 H7 Z M14 14 H17 V17 H14 Z" },
            // Farm: furrows and sprout
            { "farm", "M3 8 H21 M3 12 H21 M3 16 H21 M3 20 H21 M12 8 V3 M12 5 L9 3.5 M12 5 L15 3.5" },
            // Workshop: sawtooth roof
            { "workshop", "M4 20 V11 L9 7 V11 L14 7 V11 L19 7 V20 Z M8 20 V15 H11 V20" },
            // Office: hall and flag
            { "office", "M5 21 V11 H19 V21 M3 21 H21 M3 11 L12 7 L21 11 M12 7 V2 M12 2 H17 L15.5 3.5 L17 5 H12" },
            // Tax office: small post and coin
            { "taxoffice", "M6 20 V12 H18 V20 M4 12 L12 7 L20 12 M9.5 16 A2.5 2.5 0 1 0 14.5 16 A2.5 2.5 0 1 0 9.5 16 Z" },
            // Courthouse: hall and court
            { "courthouse", "M4 3 H20 V11 H4 Z M8 14 H16 V21 H8 Z M12 11 V14 M7 7 H17" },
            // Clinic: cross sign
            { "clinic", "M5 5 H19 V19 H5 Z M12 8 V16 M8 12 H16" },
            // School: long classroom block and windows
            { "school", "M2 20 V12 H22 V20 Z M2 12 L5 8 H19 L22 12 M6 15 H8 M11 15 H13 M16 15 H18" },
            // Temple: curved roof and gate
            { "temple", "M2 10 Q12 4 22 10 M5 10 V20 H19 V10 M9 20 V14 H15 V20 M12 5 V2" },
            // Watchtower: tower frame
            { "watchtower", "M9 21 L10 9 H14 L15 21 M7 9 H17 L12 3 Z M9.6 15 H14.4 M10 21 L14.2 15 M14 21 L9.8 15" },
            // Jail: lattice
            { "jail", "M4 4 H20 V20 H4 Z M8 4 V20 M12 4 V20 M16 4 V20 M4 12 H20" },
        };
    }
}
