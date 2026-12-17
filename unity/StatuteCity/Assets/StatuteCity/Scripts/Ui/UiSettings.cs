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

        private static bool _loaded;
        private static bool _reduceMotion;
        private static int _textScaleIndex;
        private static DeskLayoutMode _layout;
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
            // Command-line overrides for screenshot checks (not saved): -uiTextScale 0|1|2, -uiLayout 0..3, -uiReduceMotion
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-uiReduceMotion") _reduceMotion = true;
                if (i + 1 >= args.Length || !int.TryParse(args[i + 1], out int v)) continue;
                if (args[i] == "-uiTextScale") _textScaleIndex = Mathf.Clamp(v, 0, DeskConstants.TextScales.Length - 1);
                if (args[i] == "-uiLayout" && v >= 0 && v <= 3) _layout = (DeskLayoutMode)v;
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
            if (_tuning.repeatSkipFromTurn < 1) _tuning.repeatSkipFromTurn = 1;
            if (_tuning.statuteCharLimit < 1) _tuning.statuteCharLimit = 200;
            return _tuning;
        }

        [Serializable]
        private sealed class Tuning
        {
            // Field names match the JSON keys (JsonUtility).
            public int repeatSkipFromTurn = 5;
            public int statuteCharLimit = 200;
        }
    }
}
