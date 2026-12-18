using System;
using System.Globalization;
using StatuteCity.Bridge;
using StatuteCity.Core;
using StatuteCity.Game;
using StatuteCity.Slm;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// Explicit medieval desk entry. It is created only when the bootstrap selects ruleset medieval-city-v1/stateVersion 2.
    /// The legacy DeskView stays untouched. All panels consume the allowlisted public projection and the public map snapshot;
    /// raw W, Treasury, Seed, PRNG, Risk/Roll, future events and uninspected Condition never reach panels or labels.
    /// </summary>
    public sealed class MedievalDeskView : MonoBehaviour
    {
        private const int OverlayLayer = 31;

        private MedievalBridgeSession _session;
        private MedievalSlmPanel _slm;
        private MedievalMapView _map;
        private MedievalDocumentPanel _documents;
        private MedievalNewspaperPanel _newspaper;
        private MedievalLedgerPanel _ledger;
        private Camera _hudCamera;
        private Camera _virtualHudCamera;
        private Canvas _canvas;
        private RectTransform _safe;
        private CanvasScaler _scaler;
        private TextMeshProUGUI _hudTurn;
        private UnityEngine.UI.Button _settingsButton;
        private TextMeshProUGUI _settingsButtonText;
        private UnityEngine.UI.Image _modalBlocker;
        private int _drawnRevision = -1;
        private float _appliedScale = -1f;
        private string _appliedLocale;
        private string _shownNarration = "";
        private bool _shownFromModel;
        private bool _built;
        private RenderTexture _virtualTarget;

        public MedievalMapView MapView { get { return _map; } }
        public MedievalDocumentPanel Documents { get { return _documents; } }
        public MedievalNewspaperPanel Newspaper { get { return _newspaper; } }
        public MedievalLedgerPanel Ledger { get { return _ledger; } }
        public MedievalSlmPanel Slm { get { return _slm; } }
        public MedievalBridgeSession Session { get { return _session; } }
        public bool LedgerVisible { get { return _ledger != null && _ledger.Visible; } }
        public JsonValue LastPublicState { get; private set; }

        public Camera[] Cameras
        {
            get
            {
                if (_map == null || _map.Camera == null) return _hudCamera == null ? new Camera[0] : new[] { _hudCamera };
                return _hudCamera == null ? _map.Cameras : new[] { _map.Camera, _hudCamera };
            }
        }

        public void Bind(MedievalBridgeSession session, MedievalSlmPanel slm)
        {
            _session = session;
            _slm = slm;
            _drawnRevision = -1;
            if (!_built) Build();
            RefreshFromSession();
            SyncModal();
        }

        /// <summary>Compatibility overload. The panel is already bound by its owner; this method never re-binds it.</summary>
        public void Bind(MedievalBridgeSession session, SlmService service, MedievalSlmPanel slm)
        {
            Bind(session, slm);
        }

        private void EnsureVirtualScreen()
        {
            if (!Application.isBatchMode) return;
            int w = IntArg("-deskWidth", 1280), h = IntArg("-deskHeight", 720);
            float scale = 0f;
            string sc = Arg("-deskScale");
            if (sc != null) float.TryParse(sc, NumberStyles.Float, CultureInfo.InvariantCulture, out scale);
            UiMetrics.UseVirtualScreen(w, h, scale);
        }

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.Ordinal)) return args[i + 1];
            return null;
        }

        private static int IntArg(string name, int fallback)
        {
            string v = Arg(name);
            return v != null && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0 ? n : fallback;
        }

        private void Build()
        {
            _built = true;
            EnsureVirtualScreen();
            if (Application.isBatchMode)
            {
                int w = IntArg("-deskWidth", 1280), h = IntArg("-deskHeight", 720);
                _virtualTarget = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "MedievalVirtualScreen", antiAliasing = 4 };
            }
            var mapGo = new GameObject("MedievalMap");
            mapGo.transform.SetParent(transform, false);
            _map = mapGo.AddComponent<MedievalMapView>();
            _map.Initialize();
            if (_map.Camera != null) _map.Camera.cullingMask &= ~(1 << OverlayLayer);

            var camGo = new GameObject("MedievalHudCamera");
            camGo.transform.SetParent(transform, false);
            _hudCamera = camGo.AddComponent<Camera>();
            _hudCamera.orthographic = true;
            _hudCamera.clearFlags = CameraClearFlags.Depth;
            _hudCamera.cullingMask = 1 << OverlayLayer;
            _hudCamera.depth = (_map.Camera == null ? 0f : _map.Camera.depth) + 1f;
            _hudCamera.nearClipPlane = 0.1f;
            _hudCamera.farClipPlane = 20f;
            _hudCamera.transform.position = new Vector3(0f, -1000f, -10f);
            if (_virtualTarget != null) _hudCamera.targetTexture = _virtualTarget;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.transform.SetParent(transform, false);
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            var canvasGo = new GameObject("MedievalDeskCanvas", typeof(RectTransform));
            canvasGo.layer = OverlayLayer;
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _hudCamera;
            _canvas.planeDistance = 5f;
            _canvas.pixelPerfect = false;
            _canvas.sortingOrder = 10;
            _scaler = canvasGo.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            _scaler.scaleFactor = UiMetrics.Scale;
            _scaler.referencePixelsPerUnit = 100f;
            canvasGo.AddComponent<GraphicRaycaster>();

            _safe = UiFactory.Rect("SafeArea", canvasGo.transform);
            UiFactory.Stretch(_safe);

            _hudTurn = UiFactory.Text("MedievalHud", _safe, UiFonts.SerifBold, 14f, UiTheme.Paper, TextAlignmentOptions.TopLeft);
            _hudTurn.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _hudTurn.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _hudTurn.rectTransform.pivot = new Vector2(0.5f, 1f);
            _hudTurn.rectTransform.sizeDelta = new Vector2(360f, 24f);
            _hudTurn.rectTransform.anchoredPosition = new Vector2(0f, -4f);
            _hudTurn.textWrappingMode = TextWrappingModes.NoWrap;

            _documents = new MedievalDocumentPanel(_safe, _session == null ? null : _session.Data, SubmitStatutes, CurrentTurn);
            _newspaper = new MedievalNewspaperPanel(_safe);
            _ledger = new MedievalLedgerPanel(_safe);

            _modalBlocker = UiFactory.Image("MedievalModalBlocker", _safe, new Color(0f, 0f, 0f, 0.35f));
            _modalBlocker.raycastTarget = true;
            UiFactory.Stretch(_modalBlocker.rectTransform);
            _modalBlocker.gameObject.SetActive(false);

            _settingsButton = UiFactory.Button("MedievalSettingsButton", _safe, "", UiFonts.SansMedium, 13f, UiTheme.Ink,
                UiTheme.WithAlpha(UiTheme.Paper, 0.85f), OnSettingsClicked, out _settingsButtonText);
            _settingsButtonText.text = UiStrings.T("btn.settings");
            LayoutPanels();
            UiSettings.Changed += OnSettingsChanged;
        }

        private int CurrentTurn()
        {
            return _session == null ? 0 : _session.State.Turn;
        }

        private string SubmitStatutes(System.Collections.Generic.List<string> statutes)
        {
            if (_session == null) return "session is not ready";
            var r = _session.SubmitTurn(statutes);
            if (!r.IsOk) return r.Error.Message;
            RefreshFromSession();
            return null;
        }

        public string SubmitForTest(System.Collections.Generic.List<string> statutes)
        {
            return SubmitStatutes(statutes);
        }

        private void LayoutPanels()
        {
            if (_safe == null) return;
            float scale = Mathf.Max(0.01f, UiMetrics.Scale);
            if (_scaler != null) _scaler.scaleFactor = scale;
            float cw = UiMetrics.ScreenWidth / scale;
            float ch = UiMetrics.ScreenHeight / scale;
            float margin = 12f;
            float top = 76f;
            float bottom = 124f;
            float colW = Mathf.Min(300f, (cw - margin * 4f) / 3f);
            float colH = Mathf.Max(200f, ch - top - bottom);
            UiFactory.Place(_documents.Paper.Root, margin, top, colW, colH);
            UiFactory.Place(_newspaper.Paper.Root, cw - margin - colW, top, colW, colH);
            UiFactory.Place(_ledger.Paper.Root, margin + colW + margin, top, colW, Mathf.Min(360f, colH));
            if (_settingsButton != null) UiFactory.Place(_settingsButton.GetComponent<RectTransform>(), cw - margin - 120f, 8f, 120f, 44f);
        }

        private void OnSettingsClicked()
        {
            if (_slm != null) _slm.ToggleSettings();
            SyncModal();
        }

        private void SyncModal()
        {
            if (_modalBlocker != null) _modalBlocker.gameObject.SetActive(_slm != null && _slm.SettingsOpen);
        }

        private void RefreshFromSession()
        {
            if (_session == null || _map == null) return;
            MedievalState state = _session.State;
            MedievalMapSnapshot snapshot = MedievalMapLayers.CaptureSnapshot(state);
            _map.ShowSnapshot(snapshot);
            JsonValue pub = MedievalPublicState.ToJsonValue(state);
            LastPublicState = pub;
            JsonValue rep = _session.LastReport == null ? null : MedievalPublicState.ReportJson(_session.LastReport);
            _documents.OnPublicState(pub, rep);
            string narration = _slm == null ? "" : _slm.Narration;
            bool fromModel = _slm != null && _slm.NarrationFromModel;
            _shownNarration = narration;
            _shownFromModel = fromModel;
            _newspaper.OnPublicState(pub, rep, narration, fromModel);
            _ledger.OnPublicState(pub);
            _hudTurn.text = MedievalUiText.FormatCount("medieval.hud", "Turn {0} | Loopholes {1}", state.Turn, state.LoopholeCount);
            _drawnRevision = _session.Revision;
            _appliedScale = UiSettings.TextScale;
            _appliedLocale = UiSettings.Locale;
        }

        private void Update()
        {
            if (_session == null || _map == null) return;
            if (_documents != null) _documents.Tick();
            if (_session.Revision != _drawnRevision) RefreshFromSession();
            string narration = _slm == null ? "" : _slm.Narration;
            bool fromModel = _slm != null && _slm.NarrationFromModel;
            if (!string.Equals(narration, _shownNarration, StringComparison.Ordinal) || fromModel != _shownFromModel)
            {
                _shownNarration = narration;
                _shownFromModel = fromModel;
                _newspaper.SetNarration(narration, fromModel);
            }
            if (_appliedLocale != UiSettings.Locale || !Mathf.Approximately(_appliedScale, UiSettings.TextScale)) ApplySettings();
            _ledger.RefreshVisibility();
            SyncModal();
        }

        private void OnSettingsChanged()
        {
            if (this == null) return;
            ApplySettings();
        }

        private void OnDestroy()
        {
            UiSettings.Changed -= OnSettingsChanged;
            if (_virtualTarget != null) _virtualTarget.Release();
        }

        private void ApplySettings()
        {
            if (!_built || _safe == null || _documents == null || _documents.Paper == null || _documents.Paper.Root == null
                || _newspaper == null || _newspaper.Paper == null || _newspaper.Paper.Root == null
                || _ledger == null || _ledger.Paper == null || _ledger.Paper.Root == null) return;
            _appliedLocale = UiSettings.Locale;
            _appliedScale = UiSettings.TextScale;
            ScaledText.ApplyAll(UiSettings.TextScale);
            if (_map != null) _map.RefreshSettings();
            if (_documents != null) { _documents.ApplyLocale(); _documents.ApplyTextScale(); }
            if (_newspaper != null) { _newspaper.ApplyLocale(); _newspaper.ApplyTextScale(); }
            if (_ledger != null) { _ledger.ApplyLocale(); _ledger.ApplyTextScale(); _ledger.RefreshVisibility(); }
            if (_settingsButtonText != null) _settingsButtonText.text = UiStrings.T("btn.settings");
            LayoutPanels();
            SyncModal();
            if (_safe != null)
            {
                float cw = _safe.rect.width;
                float ch = _safe.rect.height;
                if (cw > 0f && ch > 0f)
                {
                    float colW = Mathf.Min(300f, (cw - 48f) / 3f);
                    UiFactory.Place(_documents.Paper.Root, 12f, 76f, colW, Mathf.Max(200f, ch - 200f));
                    UiFactory.Place(_newspaper.Paper.Root, cw - 12f - colW, 76f, colW, Mathf.Max(200f, ch - 200f));
                }
            }
            _ledger.RefreshVisibility();
        }
    }
}
