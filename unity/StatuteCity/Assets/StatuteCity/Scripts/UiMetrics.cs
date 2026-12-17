using UnityEngine;

namespace StatuteCity.Game
{
    /// <summary>
    /// Screen measurements shared by the world view (CityView) and the IMGUI panel (SlmPanel), so both agree on the safe area
    /// (notches, rounded corners, system bars), on one UI scale, and on the strip at the bottom reserved for the narration.
    /// The game is landscape-only on phones (ProjectSettings), so the layout assumes a wide screen but still fits other shapes.
    /// Main thread only.
    /// </summary>
    public static class UiMetrics
    {
        /// <summary>Height of the narration strip in logical units (one logical unit = one dp on a phone).</summary>
        public const float NarrationHeight = 64f;
        public const float Margin = 8f;

        /// <summary>Pixels per logical unit: dp on a phone (160 dpi = 1), height / 720 elsewhere. Never below 1.</summary>
        public static float Scale
        {
            get
            {
                bool phone = Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer;
                float s = phone && Screen.dpi > 0f ? Screen.dpi / 160f : Screen.height / 720f;
                return Mathf.Clamp(s, 1f, 4f);
            }
        }

        /// <summary>Safe area in pixels, origin at the bottom left (Unity screen space). Falls back to the whole screen.</summary>
        public static Rect SafeAreaPx
        {
            get
            {
                Rect r = Screen.safeArea;
                if (r.width <= 0f || r.height <= 0f) r = new Rect(0f, 0f, Screen.width, Screen.height);
                return r;
            }
        }

        /// <summary>Safe area in logical units for IMGUI (origin at the top left, y downwards).</summary>
        public static Rect SafeAreaLogical
        {
            get
            {
                Rect r = SafeAreaPx;
                float s = Scale;
                return new Rect(r.x / s, (Screen.height - r.yMax) / s, r.width / s, r.height / s);
            }
        }

        /// <summary>Pixels at the bottom of the safe area kept free for the narration strip.</summary>
        public static float BottomBandPx
        {
            get { return (NarrationHeight + Margin * 2f) * Scale; }
        }

        /// <summary>Part of the screen the world view may use: the safe area minus the narration strip, in normalized screen coordinates.</summary>
        public static Rect WorldViewport
        {
            get
            {
                Rect r = SafeAreaPx;
                float band = BottomBandPx;
                if (band > r.height * 0.4f) band = r.height * 0.4f;   // a tiny window still shows something
                return new Rect(r.x / Screen.width, (r.y + band) / Screen.height, r.width / Screen.width, (r.height - band) / Screen.height);
            }
        }

        /// <summary>A value that changes whenever the screen shape, the safe area or the scale does (cheap change detection).</summary>
        public static int Signature
        {
            get
            {
                Rect r = SafeAreaPx;
                unchecked
                {
                    int h = Screen.width * 31 + Screen.height;
                    h = h * 31 + (int)r.x;
                    h = h * 31 + (int)r.y;
                    h = h * 31 + (int)r.width;
                    h = h * 31 + (int)r.height;
                    h = h * 31 + (int)(Scale * 100f);
                    return h;
                }
            }
        }
    }
}
