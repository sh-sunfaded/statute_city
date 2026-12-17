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
            float s = Mathf.Max(1f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s;
            float h = Screen.height / s;

            string narration;
            lock (_gate) narration = _narration;
            if (narration.Length > 0) GUI.Box(new Rect(10f, h - 70f, w - 20f, 60f), narration, _narrationStyle);

            if (GUI.Button(new Rect(w - 100f, 8f, 92f, 30f), T("設定", "Settings"), _button)) { _open = !_open; _status = ""; }
            if (_open) DrawSettings(w, h);
            if (Time.realtimeSinceStartup < _toastUntil)
            {
                GUI.Box(new Rect(w / 2f - 220f, h - 130f, 440f, 40f), T("助言: オフラインのため定型文", "Advice: offline, template text shown"), _toast);
            }
        }

        private void DrawSettings(float w, float h)
        {
            var r = new Rect(w / 2f - 230f, h / 2f - 150f, 460f, 300f);
            GUI.Box(r, T("設定", "Settings"), _box);
            GUILayout.BeginArea(new Rect(r.x + 16f, r.y + 36f, r.width - 32f, r.height - 48f));
            GUILayout.Label(T("Gemini の API キー (自分のキー)", "Gemini API key (your own)"), _label);
            _keyInput = GUILayout.PasswordField(_keyInput, '*', 200, _field);
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(T("保存", "Save"), _button, GUILayout.Height(32f)))
            {
                if (string.IsNullOrWhiteSpace(_keyInput)) _status = T("キーが空です。消すときは「削除」を押してください。", "The key is empty. Use Clear to remove it.");
                else
                {
                    SlmKeyStore.Set(_keyInput);
                    _keyInput = "";   // the typed key is dropped from memory as soon as it is saved
                    _status = T("保存しました。次の描写から使います。", "Saved. It is used from the next description.");
                }
            }
            if (GUILayout.Button(T("削除", "Clear"), _button, GUILayout.Height(32f)))
            {
                SlmKeyStore.Set("");
                _keyInput = "";
                _status = T("削除しました。定型文で動きます。", "Cleared. Template text is used.");
            }
            if (GUILayout.Button(T("閉じる", "Close"), _button, GUILayout.Height(32f))) { _open = false; _keyInput = ""; }
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            GUILayout.Label(T("キー: ", "Key: ") + (_provider != null && _provider.HasKey ? T("設定済み", "set") : T("未設定 (定型文で動作)", "not set (template text)")), _label);
            if (_status.Length > 0) GUILayout.Label(_status, _label);
            GUILayout.Label(T("キーはこの端末の PlayerPrefs にだけ保存され、ゲームの記録やログには残りません。", "The key is kept only in this device's PlayerPrefs, never in game records or logs."), _label);
            GUILayout.EndArea();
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
            if (_styleHeight == Screen.height && _label != null) return;
            _styleHeight = Screen.height;
            _label = new GUIStyle(GUI.skin.label) { font = _font, fontSize = 15, wordWrap = true };
            _box = new GUIStyle(GUI.skin.box) { font = _font, fontSize = 16, alignment = TextAnchor.UpperCenter };
            _button = new GUIStyle(GUI.skin.button) { font = _font, fontSize = 15 };
            _field = new GUIStyle(GUI.skin.textField) { font = _font, fontSize = 16 };
            _toast = new GUIStyle(GUI.skin.box) { font = _font, fontSize = 16, alignment = TextAnchor.MiddleCenter };
            _narrationStyle = new GUIStyle(GUI.skin.box) { font = _font, fontSize = 15, wordWrap = true, alignment = TextAnchor.MiddleLeft };
        }
    }
}
