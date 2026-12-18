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
        public const float NarrationHeight = 88f;
        public const float Margin = 8f;

        private static int _virtualWidth, _virtualHeight;
        private static float _virtualScale;
        private static Rect _virtualSafe;

        /// <summary>
        /// Lays the UI out for a fixed screen instead of the real one. Used in -batchmode, where the player has no window
        /// (Screen reports 640x480) and the camera renders into a texture of this size so /screenshot shows the real layout.
        /// A scale of 0 means the desktop rule (height / 720).
        /// </summary>
        public static void UseVirtualScreen(int width, int height, float scale)
        {
            _virtualWidth = Mathf.Max(1, width);
            _virtualHeight = Mathf.Max(1, height);
            _virtualScale = scale;
            _virtualSafe = new Rect(0f, 0f, _virtualWidth, _virtualHeight);
        }

        /// <summary>
        /// A safe area for the virtual screen (pixels, origin at the bottom left), to mimic a phone's notch and system bars in
        /// batch screenshots (-deskSafeArea x,y,w,h). Clamped to the virtual screen.
        /// </summary>
        public static void UseVirtualSafeArea(Rect safe)
        {
            if (_virtualWidth <= 0) return;
            float x0 = Mathf.Clamp(safe.xMin, 0f, _virtualWidth), x1 = Mathf.Clamp(safe.xMax, x0 + 1f, _virtualWidth);
            float y0 = Mathf.Clamp(safe.yMin, 0f, _virtualHeight), y1 = Mathf.Clamp(safe.yMax, y0 + 1f, _virtualHeight);
            _virtualSafe = Rect.MinMaxRect(x0, y0, x1, y1);
        }

        public static bool HasVirtualScreen
        {
            get { return _virtualWidth > 0; }
        }

        /// <summary>Width of the screen the UI is laid out for, in pixels (the real screen unless a virtual one is set).</summary>
        public static int ScreenWidth
        {
            get { return _virtualWidth > 0 ? _virtualWidth : Screen.width; }
        }

        public static int ScreenHeight
        {
            get { return _virtualHeight > 0 ? _virtualHeight : Screen.height; }
        }

        /// <summary>Pixels per logical unit: dp on a phone (160 dpi = 1), height / 720 elsewhere. Never below 1.</summary>
        public static float Scale
        {
            get
            {
                if (_virtualWidth > 0) return _virtualScale > 0f ? _virtualScale : Mathf.Clamp(_virtualHeight / 720f, 1f, 4f);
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
                if (_virtualWidth > 0) return _virtualSafe;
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
                return new Rect(r.x / s, (ScreenHeight - r.yMax) / s, r.width / s, r.height / s);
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
                return new Rect(r.x / ScreenWidth, (r.y + band) / ScreenHeight, r.width / ScreenWidth, (r.height - band) / ScreenHeight);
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
                    int h = ScreenWidth * 31 + ScreenHeight;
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
