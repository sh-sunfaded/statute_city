using System;
using System.Threading;
using StatuteCity.Bridge;
using StatuteCity.Core;
using StatuteCity.Slm;
using StatuteCity.Game.Ui;
using TMPro;
using UnityEngine;

namespace StatuteCity.Game
{
    /// <summary>
    /// Medieval narration/settings component. It polls its medieval session and asks for advisory narration built only
    /// from MedievalSlmPrompts (public facts + statute text). Settings reuse the existing PlayerPrefs keys and key store.
    /// </summary>
    public sealed class MedievalSlmPanel : MonoBehaviour
    {
        private MedievalBridgeSession _session;
        private SlmService _service;
        private SwitchableGeminiProvider _provider;
        private int _seenRevision = -1;
        private int _busy;
        private string _narration = "";
        private bool _fromModel;
        private bool _open;
        private string _keyInput = "";
        private string _status = "";
        private Font _font;
        private GUIStyle _label, _box, _button, _field, _selected;
        private int _styleHeight;

        private readonly object _gate = new object();
        private string _pendingNarration;
        private bool _pendingFromModel;
        private bool _hasPending;

        public void Bind(MedievalBridgeSession session, SlmService service, SwitchableGeminiProvider provider)
        {
            if (_service != null) _service.OutcomeProduced -= OnOutcome;
            _session = session;
            _service = service;
            _provider = provider;
            _seenRevision = -1;
            _narration = "";
            _fromModel = false;
            if (_service != null) _service.OutcomeProduced += OnOutcome;
        }

        private void OnDestroy()
        {
            if (_service != null) _service.OutcomeProduced -= OnOutcome;
        }

        private void OnOutcome(SlmOutcome o)
        {
            if (o == null) return;
            if (string.Equals(o.Kind, SlmKinds.Narrate, StringComparison.Ordinal))
            {
                lock (_gate)
                {
                    _pendingNarration = o.Text ?? "";
                    _pendingFromModel = string.Equals(o.Source, SlmSources.Primary, StringComparison.Ordinal);
                    _hasPending = true;
                }
            }
        }

        public void SetNarrationForTest(string text, bool fromModel)
        {
            lock (_gate)
            {
                _pendingNarration = text ?? "";
                _pendingFromModel = fromModel;
                _hasPending = true;
            }
            ApplyPending();
        }

        private void ApplyPending()
        {
            lock (_gate)
            {
                if (!_hasPending) return;
                _narration = _pendingNarration ?? "";
                _fromModel = _pendingFromModel;
                _hasPending = false;
            }
        }

        private void Update()
        {
            if (_session == null || _service == null) return;
            ApplyPending();
            if (_session.Revision != _seenRevision)
            {
                _seenRevision = _session.Revision;
                if (Interlocked.CompareExchange(ref _busy, 1, 0) == 0)
                {
                    SlmRequest req = MedievalSlmPrompts.ForNarration(_session.State);
                    _service.RunAsync(req).ContinueWith(_ => Interlocked.Exchange(ref _busy, 0));
                }
            }
        }

        public string Narration
        {
            get { ApplyPending(); return _narration; }
        }

        public bool NarrationFromModel
        {
            get { ApplyPending(); return _fromModel; }
        }

        public bool SettingsOpen { get { return _open; } }

        /// <summary>True when the bound provider would call the model; used by the settings label and self-checks.</summary>
        public bool HasKey
        {
            get { return _provider != null && _provider.HasKey; }
        }

        public void ToggleSettings()
        {
            _open = !_open;
            _status = "";
            if (!_open) _keyInput = "";
        }

        private void OnGUI()
        {
            if (_session == null || !_open) return;
            EnsureStyles();
            float s = UiMetrics.Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            Rect safe = UiMetrics.SafeAreaLogical;
            float w = Mathf.Min(620f, safe.width - 32f);
            float h = Mathf.Min(460f, safe.height - 64f);
            var r = new Rect(safe.center.x - w / 2f, safe.y + UiMetrics.Margin + 52f, w, Mathf.Max(220f, h));
            Color old = GUI.color;
            GUI.color = new Color(0.231f, 0.165f, 0.102f, 1f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Box(r, UiStrings.T("settings.title"), _box);
            GUILayout.BeginArea(new Rect(r.x + 16f, r.y + 36f, r.width - 32f, r.height - 44f));
            GUILayout.Label(UiStrings.T("settings.api_key"), _label, GUILayout.Height(24f));
            _keyInput = GUILayout.PasswordField(_keyInput, '*', 200, _field, GUILayout.Height(40f));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(UiStrings.T("settings.save"), _button, GUILayout.Height(40f)))
            {
                if (string.IsNullOrWhiteSpace(_keyInput)) _status = UiStrings.T("settings.key_empty");
                else { SlmKeyStore.Set(_keyInput); _keyInput = ""; _status = UiStrings.T("settings.saved"); }
            }
            if (GUILayout.Button(UiStrings.T("settings.clear"), _button, GUILayout.Height(40f)))
            {
                SlmKeyStore.Set(""); _keyInput = ""; _status = UiStrings.T("settings.cleared");
            }
            if (GUILayout.Button(UiStrings.T("settings.close"), _button, GUILayout.Height(40f))) { _open = false; _keyInput = ""; }
            GUILayout.EndHorizontal();
            GUILayout.Label(UiStrings.T("settings.key_label") + (HasKey ? UiStrings.T("settings.key_set") : UiStrings.T("settings.key_unset")), _label);
            if (_status.Length > 0) GUILayout.Label(_status, _label);
            DrawDisplaySettings();
            GUILayout.EndArea();
        }

        private void DrawDisplaySettings()
        {
            GUILayout.BeginHorizontal();
            bool reduce = UiSettings.ReduceMotion;
            string onOff = reduce ? UiStrings.T("settings.on") : UiStrings.T("settings.off");
            if (GUILayout.Button(UiStrings.T("settings.reduce_motion") + onOff, reduce ? _selected : _button, GUILayout.Height(40f)))
                UiSettings.ReduceMotion = !reduce;
            GUILayout.Label(UiStrings.T("settings.text"), _label, GUILayout.Width(40f));
            for (int i = 0; i < 3; i++)
            {
                bool on = UiSettings.TextScaleIndex == i;
                string[] scales = { "1", "1.15", "1.3" };
                if (GUILayout.Button((on ? "● " : "") + scales[i], on ? _selected : _button, GUILayout.Height(40f))) UiSettings.TextScaleIndex = i;
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            bool dev = UiSettings.DeveloperMode;
            if (GUILayout.Button(UiStrings.T("settings.devmode") + (dev ? UiStrings.T("settings.on") : UiStrings.T("settings.off")), dev ? _selected : _button, GUILayout.Height(40f)))
                UiSettings.DeveloperMode = !dev;
            bool ja = UiSettings.Japanese;
            if (GUILayout.Button((ja ? "● " : "") + UiStrings.T("settings.lang.ja"), ja ? _selected : _button, GUILayout.Height(40f))) UiSettings.Locale = "ja";
            if (GUILayout.Button((!ja ? "● " : "") + UiStrings.T("settings.lang.en"), !ja ? _selected : _button, GUILayout.Height(40f))) UiSettings.Locale = "en";
            GUILayout.EndHorizontal();
        }

        private void EnsureStyles()
        {
            if (_font == null)
            {
                TMP_FontAsset sans = UiFonts.SansRegular;
                _font = sans != null ? sans.sourceFontFile : null;
                if (_font == null) _font = Font.CreateDynamicFontFromOSFont(new[] { "Noto Sans JP", "Noto Sans CJK JP", "Droid Sans Fallback" }, 16);
                _styleHeight = -1;
            }
            int sig = UiMetrics.Signature;
            if (_styleHeight == sig && _label != null) return;
            _styleHeight = sig;
            _label = new GUIStyle(GUI.skin.label) { font = _font, fontSize = 15, wordWrap = true };
            _box = new GUIStyle(GUI.skin.box) { font = _font, fontSize = 16, alignment = TextAnchor.UpperCenter };
            _button = new GUIStyle(GUI.skin.button) { font = _font, fontSize = 15 };
            _field = new GUIStyle(GUI.skin.textField) { font = _font, fontSize = 16, alignment = TextAnchor.MiddleLeft };
            _selected = new GUIStyle(_button) { fontStyle = FontStyle.Bold };
            _selected.normal.textColor = new Color(0.91f, 0.86f, 0.75f);
        }
    }
}
