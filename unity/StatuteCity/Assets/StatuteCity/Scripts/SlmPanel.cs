using System;
using System.Threading;
using StatuteCity.Bridge;
using StatuteCity.Core;
using StatuteCity.Slm;
using UnityEngine;

namespace StatuteCity.Game
{
    /// <summary>
    /// The player-facing side of the SLM layer (IMGUI): a settings screen for the player's own Gemini API key (W2 spec 2.6),
    /// the latest narration of the city, and the toast shown when the model could not answer and a template sentence was
    /// used instead (W2 spec 2.5: a toast, never an error dialog).
    ///
    /// It only asks the SLM service for a description after the game state changes; the answer is advice for the eye and
    /// never goes back into the game. Nothing here reads or writes the key except SlmKeyStore, and the key is never logged.
    /// IMGUI is not captured by Camera.Render, so /screenshot does not show this panel.
    /// </summary>
    public sealed class SlmPanel : MonoBehaviour
    {
        private const float ToastSeconds = 4f;

        private BridgeSession _session;
        private SlmService _service;
        private CoreData _data;
        private SwitchableGeminiProvider _provider;

        // Written by the service's worker threads, read on the main thread.
        private readonly object _gate = new object();
        private string _narration = "";
        private bool _toastPending;

        private int _seenRevision = -1;
        private bool _dirty;
        private int _busy;
        private float _toastUntil;

        private bool _keyboardUp;
        private TouchScreenKeyboard _keyboard;   // phones only: the system keyboard, opened by us so that its text is always current
        private bool _open;
        private string _keyInput = "";
        private string _status = "";

        private Font _font;
        private bool _japanese;
        private GUIStyle _label, _box, _button, _field, _toast, _narrationStyle;
        private int _styleHeight;

        public void Bind(BridgeSession session, SlmService service, SwitchableGeminiProvider provider)
        {
            if (_service != null) _service.OutcomeProduced -= OnOutcome;
            _session = session;
            _service = service;
            _provider = provider;
            _data = session.Engine.Data;
            _seenRevision = -1;
            _service.OutcomeProduced += OnOutcome;
        }

        private void OnDestroy()
        {
            if (_service != null) _service.OutcomeProduced -= OnOutcome;
        }

        // Called on a worker thread.
        private void OnOutcome(SlmOutcome o)
        {
            lock (_gate)
            {
                if (string.Equals(o.Kind, SlmKinds.Narrate, StringComparison.Ordinal)) _narration = o.Text;
                // A template answer is only worth a notice when the player had set a key (otherwise templates are expected).
                if (string.Equals(o.Source, SlmSources.Fallback, StringComparison.Ordinal) && _provider != null && _provider.HasKey) _toastPending = true;
            }
        }

        private void Update()
        {
            // Decided once per frame (not inside OnGUI) so that the layout does not change between the Layout and Repaint passes.
            if (_keyboard != null)
            {
                _keyInput = _keyboard.text ?? "";   // read every frame, so a tap on Save sees what has been typed so far
                if (_keyboard.status != TouchScreenKeyboard.Status.Visible) _keyboard = null;
            }
            _keyboardUp = _open && TouchScreenKeyboard.isSupported && TouchScreenKeyboard.visible;
            if (_session == null || _service == null) return;
            lock (_gate)
            {
                if (_toastPending)
                {
                    _toastPending = false;
                    _toastUntil = Time.realtimeSinceStartup + ToastSeconds;
                }
            }
            if (_session.Revision != _seenRevision)
            {
                _seenRevision = _session.Revision;
                _dirty = true;
            }
            if (_dirty && Interlocked.CompareExchange(ref _busy, 1, 0) == 0)
            {
                _dirty = false;
                SlmRequest req = SlmPrompts.ForNarration(_session.State, _data);   // a private snapshot, built on the main thread
                _service.RunAsync(req).ContinueWith(_ => Interlocked.Exchange(ref _busy, 0));
            }
        }

        private void OnGUI()
        {
            if (_session == null) return;
            EnsureStyles();
            float s = UiMetrics.Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            Rect safe = UiMetrics.SafeAreaLogical;   // logical units, origin at the top left

            string narration;
            lock (_gate) narration = _narration;
            float stripTop = safe.yMax - UiMetrics.NarrationHeight - UiMetrics.Margin;
            if (narration.Length > 0)
            {
                GUI.Box(new Rect(safe.x + UiMetrics.Margin, stripTop, safe.width - UiMetrics.Margin * 2f, UiMetrics.NarrationHeight), narration, _narrationStyle);
            }

            // 48 x 96 logical units is about the smallest comfortable touch target.
            if (GUI.Button(new Rect(safe.xMax - 104f, safe.y + UiMetrics.Margin, 96f, 48f), T("設定", "Settings"), _button)) { _open = !_open; _status = ""; }
            if (_open) DrawSettings(safe);
            if (Time.realtimeSinceStartup < _toastUntil)
            {
                float tw = Mathf.Min(440f, safe.width - 32f);
                var tr = new Rect(safe.center.x - tw / 2f, stripTop - 52f, tw, 44f);
                Solid(tr);
                GUI.Box(tr, T("助言: オフラインのため定型文", "Advice: offline, template text shown"), _toast);
            }
        }

        private void DrawSettings(Rect safe)
        {
            // Anchored to the top of the safe area: the on-screen keyboard comes up from the bottom and must not cover the field.
            // While the keyboard is up (it takes most of a landscape phone screen) only the field and the buttons are shown,
            // in the strip above the keyboard, so that the player can see what is being typed.
            float w = Mathf.Min(520f, safe.width - 32f);
            float h = Mathf.Min(300f, safe.height - UiMetrics.NarrationHeight - 80f);
            var r = new Rect(safe.center.x - w / 2f, safe.y + UiMetrics.Margin + 56f, w, Mathf.Max(220f, h));
            if (_keyboardUp) r = new Rect(safe.center.x - w / 2f, safe.y + 2f, w, 128f);
            Solid(r);
            GUI.Box(r, _keyboardUp ? "" : T("設定", "Settings"), _box);
            GUILayout.BeginArea(_keyboardUp ? new Rect(r.x + 12f, r.y + 8f, r.width - 24f, r.height - 12f) : new Rect(r.x + 16f, r.y + 36f, r.width - 32f, r.height - 44f));
            float fieldH = _keyboardUp ? 36f : 44f;   // the strip above the keyboard is about 130 logical units high
            float buttonH = _keyboardUp ? 36f : 48f;
            GUILayout.Label(T("Gemini の API キー (自分のキー)", "Gemini API key (your own)"), _label, GUILayout.Height(_keyboardUp ? 26f : 26f));
            if (UsesSystemKeyboard)
            {
                // IMGUI text fields on a phone only hand their text back when the keyboard is dismissed. A button that shows the
                // masked text and opens the keyboard itself keeps the text current while it is up.
                string shown = _keyInput.Length == 0 ? T("タップして入力", "Tap to type") : new string('*', Mathf.Min(_keyInput.Length, 60));
                if (GUILayout.Button(shown, _field, GUILayout.Height(fieldH))) OpenKeyboard();
            }
            else
            {
                _keyInput = GUILayout.PasswordField(_keyInput, '*', 200, _field, GUILayout.Height(fieldH));
            }
            GUILayout.Space(_keyboardUp ? 2f : 6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(T("保存", "Save"), _button, GUILayout.Height(buttonH)))
            {
                if (string.IsNullOrWhiteSpace(_keyInput)) _status = T("キーが空です。消すときは「削除」を押してください。", "The key is empty. Use Clear to remove it.");
                else
                {
                    SlmKeyStore.Set(_keyInput);
                    CloseKeyboard();
                    _keyInput = "";   // the typed key is dropped from memory as soon as it is saved
                    _status = T("保存しました。次の描写から使います。", "Saved. It is used from the next description.");
                }
            }
            if (GUILayout.Button(T("削除", "Clear"), _button, GUILayout.Height(buttonH)))
            {
                SlmKeyStore.Set("");
                CloseKeyboard();
                _keyInput = "";
                _status = T("削除しました。定型文で動きます。", "Cleared. Template text is used.");
            }
            if (GUILayout.Button(T("閉じる", "Close"), _button, GUILayout.Height(buttonH))) { _open = false; CloseKeyboard(); _keyInput = ""; }
            GUILayout.EndHorizontal();
            if (_keyboardUp) { GUILayout.EndArea(); return; }
            GUILayout.Space(6f);
            GUILayout.Label(T("キー: ", "Key: ") + (_provider != null && _provider.HasKey ? T("設定済み", "set") : T("未設定 (定型文で動作)", "not set (template text)")), _label);
            if (_status.Length > 0) GUILayout.Label(_status, _label);
            GUILayout.Label(T("キーはこの端末の PlayerPrefs にだけ保存され、ゲームの記録やログには残りません。", "The key is kept only in this device's PlayerPrefs, never in game records or logs."), _label);
            GUILayout.EndArea();
        }

        /// <summary>IMGUI boxes are translucent; panels that sit over the scene need a solid background.</summary>
        private static void Solid(Rect r)
        {
            Color old = GUI.color;
            GUI.color = new Color(0.07f, 0.08f, 0.11f, 1f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static bool UsesSystemKeyboard
        {
            get { return Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer; }
        }

        private void OpenKeyboard()
        {
            TouchScreenKeyboard.hideInput = true;   // the field above the keyboard is ours, not the system's
            _keyboard = TouchScreenKeyboard.Open(_keyInput, TouchScreenKeyboardType.Default, false, false, true, false, "", 200);
        }

        private void CloseKeyboard()
        {
            if (_keyboard != null) _keyboard.active = false;
            _keyboard = null;
        }

        private string T(string japanese, string english)
        {
            return _japanese ? japanese : english;
        }

        private void EnsureStyles()
        {
            if (_font == null)
            {
                // The built-in font has no Japanese glyphs, so ask the OS for one and fall back to English when it has none.
                _font = Font.CreateDynamicFontFromOSFont(new[] { "Noto Sans CJK JP", "Noto Sans JP", "Droid Sans Fallback", "Yu Gothic UI", "Meiryo", "Hiragino Sans", "MS Gothic" }, 16);
                _font.RequestCharactersInTexture("設定助言", 16);
                _japanese = _font.HasCharacter('設') && _font.HasCharacter('助');
                _styleHeight = -1;
            }
            int sig = UiMetrics.Signature;
            if (_styleHeight == sig && _label != null) return;
            _styleHeight = sig;
            _label = new GUIStyle(GUI.skin.label) { font = _font, fontSize = 15, wordWrap = true };
            _box = new GUIStyle(GUI.skin.box) { font = _font, fontSize = 16, alignment = TextAnchor.UpperCenter };
            _button = new GUIStyle(GUI.skin.button) { font = _font, fontSize = 15 };
            _field = new GUIStyle(GUI.skin.textField) { font = _font, fontSize = 16, alignment = TextAnchor.MiddleLeft };
            _toast = new GUIStyle(GUI.skin.box) { font = _font, fontSize = 16, alignment = TextAnchor.MiddleCenter };
            _narrationStyle = new GUIStyle(GUI.skin.box) { font = _font, fontSize = 15, wordWrap = true, alignment = TextAnchor.MiddleLeft };
        }
    }
}
