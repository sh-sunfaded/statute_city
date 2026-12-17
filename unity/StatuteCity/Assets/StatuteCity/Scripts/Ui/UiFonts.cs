using TMPro;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// The TextMeshPro font assets of the desk (Noto Serif JP / Noto Sans JP, SIL OFL 1.1). They are dynamic SDF assets made
    /// in the editor by StatuteCity.EditorTools.UiAssetSetup and kept in Resources/Ui/Fonts; glyphs are added on demand.
    /// When an asset is missing the TMP default font is used (Latin only) and a warning is logged once.
    /// </summary>
    public static class UiFonts
    {
        private static TMP_FontAsset _serifLight, _serifRegular, _serifBold, _sansRegular, _sansMedium;
        private static bool _warned;

        /// <summary>News body (weight 300).</summary>
        public static TMP_FontAsset SerifLight { get { return Get(ref _serifLight, "NotoSerifJP-Light SDF"); } }
        /// <summary>Map zone names and quiet serif text.</summary>
        public static TMP_FontAsset SerifRegular { get { return Get(ref _serifRegular, "NotoSerifJP-Regular SDF"); } }
        /// <summary>Masthead, headline, ledger values, seal glyph, title.</summary>
        public static TMP_FontAsset SerifBold { get { return Get(ref _serifBold, "NotoSerifJP-Bold SDF"); } }
        /// <summary>Labels, notes, statute input (D5).</summary>
        public static TMP_FontAsset SansRegular { get { return Get(ref _sansRegular, "NotoSansJP-Regular SDF"); } }
        /// <summary>Buttons and tabs.</summary>
        public static TMP_FontAsset SansMedium { get { return Get(ref _sansMedium, "NotoSansJP-Medium SDF"); } }

        private static TMP_FontAsset Get(ref TMP_FontAsset slot, string name)
        {
            if (slot != null) return slot;
            slot = Resources.Load<TMP_FontAsset>("Ui/Fonts/" + name);
            if (slot == null)
            {
                if (!_warned)
                {
                    _warned = true;
                    Debug.LogWarning("[StatuteCity] font asset missing (run StatuteCity.EditorTools.UiAssetSetup.Run): Ui/Fonts/" + name);
                }
                slot = TMP_Settings.defaultFontAsset;
            }
            return slot;
        }
    }
}
