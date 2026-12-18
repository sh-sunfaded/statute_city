using System;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>Desk arrangement: automatic by width (spec §2), or forced for trying out on a device.</summary>
    public enum DeskLayoutMode
    {
        Auto = 0,
        ThreeColumns = 1,   // three columns kept on a narrow screen by shrinking the whole desk (the "smaller text" option)
        TwoColumns = 2,
        OneColumn = 3,
    }

    /// <summary>
    /// Player settings of the desk UI (PlayerPrefs) and the UI tuning file (Resources/Ui/ui-tuning.json).
    /// Presentation only: nothing here reaches the deterministic core. Main thread only.
    /// </summary>
    public static class UiSettings
    {
        private const string ReduceMotionKey = "ui.reduce_motion";
        private const string TextScaleKey = "ui.text_scale";
        private const string LayoutKey = "ui.layout";
        private const string DofKey = "ui.depth_of_field";
        private const string MuteKey = "ui.mute";
        private const string LocaleKey = "ui.locale";
        private const string DeveloperModeKey = "ui.developer_mode";
        public const string DefaultLocale = "en";

        private static bool _loaded;
        private static bool _reduceMotion;
        private static int _textScaleIndex;
        private static DeskLayoutMode _layout;
        private static bool _dof;
        private static bool _mute;
        private static string _locale = DefaultLocale;
        private static bool _developerMode;
        private static Tuning _tuning;

        /// <summary>Raised after any setting changes.</summary>
        public static event Action Changed;

        /// <summary>Set by the performance guard when the frame rate stayed low (shadows and textures off).</summary>
        public static bool LowQuality { get; private set; }

        public static bool ReduceMotion
        {
            get { Load(); return _reduceMotion; }
            set { Load(); if (_reduceMotion == value) return; _reduceMotion = value; PlayerPrefs.SetInt(ReduceMotionKey, value ? 1 : 0); Save(); }
        }

        /// <summary>0, 1, 2 for the text scales 1 / 1.15 / 1.3.</summary>
        public static int TextScaleIndex
        {
            get { Load(); return _textScaleIndex; }
            set
            {
                Load();
                int v = Mathf.Clamp(value, 0, DeskConstants.TextScales.Length - 1);
                if (_textScaleIndex == v) return;
                _textScaleIndex = v;
                PlayerPrefs.SetInt(TextScaleKey, v);
                Save();
            }
        }

        public static float TextScale
        {
            get { return DeskConstants.TextScales[TextScaleIndex]; }
        }

        public static DeskLayoutMode Layout
        {
            get { Load(); return _layout; }
            set { Load(); if (_layout == value) return; _layout = value; PlayerPrefs.SetInt(LayoutKey, (int)value); Save(); }
        }

        /// <summary>"奥行きのぼかし" (depth of field). On by default on PC (UI spec §11 D9; a mobile default comes later).</summary>
        public static bool DepthOfField
        {
            get { Load(); return _dof; }
            set { Load(); if (_dof == value) return; _dof = value; PlayerPrefs.SetInt(DofKey, value ? 1 : 0); Save(); }
        }

        /// <summary>Depth of field as drawn: off with reduced motion and in low quality.</summary>
        public static bool DepthOfFieldActive
        {
            get { return DepthOfField && !ReduceMotion && !LowQuality; }
        }

        /// <summary>Sound effects muted.</summary>
        public static bool Mute
        {
            get { Load(); return _mute; }
            set { Load(); if (_mute == value) return; _mute = value; PlayerPrefs.SetInt(MuteKey, value ? 1 : 0); Save(); }
        }

        /// <summary>
        /// UI language: "en" or "ja" (D10, UI spec §14). English unless the player has chosen otherwise: a missing key
        /// defaults to English (v1.8), a saved choice wins. Changing it takes effect immediately and raises Changed.
        /// </summary>
        public static string Locale
        {
            get { Load(); return _locale; }
            set
            {
                Load();
                string v = NormalizeLocale(value);
                if (_locale == v) return;
                _locale = v;
                PlayerPrefs.SetString(LocaleKey, v);
                Save();
            }
        }

        public static bool Japanese
        {
            get { return Locale == "ja"; }
        }

        private static string NormalizeLocale(string value)
        {
            return string.Equals(value, "ja", StringComparison.OrdinalIgnoreCase) ? "ja" : DefaultLocale;
        }

        /// <summary>
        /// Developer mode (D12, UI spec §15): the sixteen-axis ledger is shown under the header only while this is on.
        /// Off by default; saved in PlayerPrefs.
        /// </summary>
        public static bool DeveloperMode
        {
            get { Load(); return _developerMode; }
            set { Load(); if (_developerMode == value) return; _developerMode = value; PlayerPrefs.SetInt(DeveloperModeKey, value ? 1 : 0); Save(); }
        }

        /// <summary>The camera's angle from straight down, in degrees (ui-tuning.json deskPitch).</summary>
        public static float DeskPitch
        {
            get { return Mathf.Clamp(LoadTuning().deskPitch, 0f, 60f); }
        }

        /// <summary>The camera's vertical field of view, in degrees (ui-tuning.json deskFov).</summary>
        public static float DeskFov
        {
            get { return Mathf.Clamp(LoadTuning().deskFov, 10f, 70f); }
        }

        /// <summary>How far the desk drifts with the pointer, in canvas units (ui-tuning.json parallax).</summary>
        public static float Parallax
        {
            get { return Mathf.Clamp(LoadTuning().parallax, 0f, 12f); }
        }

        public static float FadeSeconds
        {
            get { return ReduceMotion ? DeskConstants.ReducedFadeSeconds : DeskConstants.FadeSeconds; }
        }

        public static float StampSeconds
        {
            get { return ReduceMotion ? DeskConstants.ReducedStampSeconds : DeskConstants.StampSeconds; }
        }

        public static float FocusSeconds
        {
            get { return ReduceMotion ? DeskConstants.ReducedFadeSeconds : DeskConstants.FocusSeconds; }
        }

        /// <summary>From this turn on, repeated animations can be skipped with a tap (decision D4).</summary>
        public static int RepeatSkipFromTurn
        {
            get { return LoadTuning().repeatSkipFromTurn; }
        }

        /// <summary>Soft limit per statute line, shown as the remaining count (UI only).</summary>
        public static int StatuteCharLimit
        {
            get { return LoadTuning().statuteCharLimit; }
        }

        /// <summary>
        /// The depth of field before the player chooses: off on phones, where a full-screen blur costs too much frame time
        /// (UI spec §11 D6 and research loop 10), on for PC and the editor. ui-tuning.json: depthOfField / depthOfFieldMobile.
        /// -uiMobile makes a PC run (batch screenshots) take the phone's default.
        /// </summary>
        public static bool DepthOfFieldDefault
        {
            get { return IsMobile ? LoadTuning().depthOfFieldMobile : LoadTuning().depthOfField; }
        }

        /// <summary>A phone or tablet (Android, iOS), or a run with -uiMobile.</summary>
        public static bool IsMobile
        {
            get { return Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs(), "-uiMobile") >= 0; }
        }

        public static void EnterLowQuality()
        {
            if (LowQuality) return;
            LowQuality = true;
            if (Changed != null) Changed();
        }

        private static void Save()
        {
            PlayerPrefs.Save();
            if (Changed != null) Changed();
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _reduceMotion = PlayerPrefs.GetInt(ReduceMotionKey, 0) != 0;
            _textScaleIndex = Mathf.Clamp(PlayerPrefs.GetInt(TextScaleKey, 0), 0, DeskConstants.TextScales.Length - 1);
            int layout = PlayerPrefs.GetInt(LayoutKey, 0);
            _layout = layout >= 0 && layout <= 3 ? (DeskLayoutMode)layout : DeskLayoutMode.Auto;
            _dof = PlayerPrefs.GetInt(DofKey, DepthOfFieldDefault ? 1 : 0) != 0;
            _mute = PlayerPrefs.GetInt(MuteKey, 0) != 0;
            _locale = NormalizeLocale(PlayerPrefs.GetString(LocaleKey, DefaultLocale));
            _developerMode = PlayerPrefs.GetInt(DeveloperModeKey, 0) != 0;
            // Command-line overrides for screenshot checks (not saved): -uiTextScale 0|1|2, -uiLayout 0..3, -uiReduceMotion,
            // -uiDof 0|1, -uiMute, -uiLocale ja|en, -uiDeveloperMode
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-uiReduceMotion") _reduceMotion = true;
                if (args[i] == "-uiMute") _mute = true;
                if (args[i] == "-uiDeveloperMode") _developerMode = true;
                if (args[i] == "-uiLocale" && i + 1 < args.Length) _locale = NormalizeLocale(args[i + 1]);
                if (i + 1 >= args.Length || !int.TryParse(args[i + 1], out int v)) continue;
                if (args[i] == "-uiTextScale") _textScaleIndex = Mathf.Clamp(v, 0, DeskConstants.TextScales.Length - 1);
                if (args[i] == "-uiLayout" && v >= 0 && v <= 3) _layout = (DeskLayoutMode)v;
                if (args[i] == "-uiDof") _dof = v != 0;
                if (args[i] == "-uiDeveloperMode") _developerMode = v != 0;
            }
        }

        private static Tuning LoadTuning()
        {
            if (_tuning != null) return _tuning;
            _tuning = new Tuning();
            var asset = Resources.Load<TextAsset>("Ui/ui-tuning");
            if (asset != null)
            {
                try
                {
                    JsonUtility.FromJsonOverwrite(asset.text, _tuning);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[StatuteCity] ui-tuning.json could not be read, defaults used: " + ex.Message);
                    _tuning = new Tuning();
                }
            }
            // command-line overrides for comparing camera angles in screenshots (not saved): -deskPitch DEG, -deskFov DEG
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (!float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) continue;
                if (args[i] == "-deskPitch") _tuning.deskPitch = v;
                if (args[i] == "-deskFov") _tuning.deskFov = v;
            }
            if (_tuning.repeatSkipFromTurn < 1) _tuning.repeatSkipFromTurn = 1;
            if (_tuning.statuteCharLimit < 1) _tuning.statuteCharLimit = 50;
            return _tuning;
        }

        [Serializable]
        private sealed class Tuning
        {
            // Field names match the JSON keys (JsonUtility).
            public int repeatSkipFromTurn = 5;
            public int statuteCharLimit = 50;
            public float deskPitch = 16f;
            public float deskFov = 22f;
            public float parallax = 3f;
            public bool depthOfField = true;
            public bool depthOfFieldMobile = false;
        }
    }
}
