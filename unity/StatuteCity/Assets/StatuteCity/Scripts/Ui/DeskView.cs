using System.Collections.Generic;
using StatuteCity.Bridge;
using StatuteCity.Core;
using StatuteCity.Slm;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// The desk (UI spec v1.0): "documents on a desk and a spread map", built in uGUI at startup. It replaces CityView's
    /// own meshes. Layout (2026-12-18): header strip 52 with the title and the top-right HUD (turn, loopholes, ending,
    /// settings); left = documents (statute input), centre = map, right = newspaper and the sixteen-axis ledger.
    /// Narrower than 1280 units: two columns and tabs; narrower than 1100: one column and tabs (or a forced layout from settings).
    ///
    /// The canvas is Screen Space - Camera so that Camera.Render (the bridge's /screenshot) captures it, in release builds too.
    /// It reads the session on the main thread when its revision changes; the only thing it does to the game is SubmitTurn
    /// from the seal, the same call the bridge makes.
    /// </summary>
    public sealed class DeskView : MonoBehaviour
    {
        private BridgeSession _session;
        private SlmPanel _slm;
        private int _drawnRevision = -1;
        private int _screenSignature;
        private DeskLayoutMode _appliedLayout = (DeskLayoutMode)(-1);
        private float _appliedTextScale = -1f;

        private Canvas _canvas;
        private UnityEngine.UI.CanvasScaler _scaler;
        private RectTransform _safe, _desk, _body, _tabBar;
        private UnityEngine.UI.RawImage _wood;
        private TextMeshProUGUI _hudTurn, _hudLoophole, _hudEnding;
        private DocumentPanel _documents;
        private MapPanel _map;
        private NewspaperPanel _news;
        private LedgerPanel _ledger;
        private readonly List<PaperPanel> _papers = new List<PaperPanel>();
        private readonly List<Tab> _tabs = new List<Tab>();
        private int _selectedTab;
        private int _columns = 3;
        private string _shownNarration;
        private GameObject _skipCatcher;
        private GameObject _modalBlocker;
        private RectTransform _toast;
        private TextMeshProUGUI _toastText;
        private float _toastUntil;

        // performance guard (deskConstants LOW_FPS_*)
        private float _fpsWindowStart;
        private int _fpsFrames;
        private float _lowFpsSeconds;

        private sealed class Tab
        {
            public string Label;
            public PaperPanel Panel;
            public UnityEngine.UI.Button Button;
            public UnityEngine.UI.Image Back;
            public TextMeshProUGUI Text;
        }

        public Camera Camera { get; private set; }

        public void Bind(BridgeSession session, SlmPanel slm)
        {
            _session = session;
            _slm = slm;
            _drawnRevision = -1;
            BuildPanels();
        }

        private void Awake()
        {
            Camera = Camera.main;
            if (Camera == null)
            {
                var go = new GameObject("Camera");
                Camera = go.AddComponent<Camera>();
                go.tag = "MainCamera";
            }
            Camera.orthographic = true;
            Camera.transform.position = new Vector3(0f, 0f, -10f);
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = UiTheme.Desk;
            Camera.rect = new Rect(0f, 0f, 1f, 1f);   // the whole screen: the canvas keeps the safe area itself
            Camera.cullingMask = 1 << 5;             // UI layer
            // A phone defaults to 30 fps; the desk aims at 45+ (UI spec §9). Batch runs keep their own frame rate.
            if (!Application.isBatchMode) Application.targetFrameRate = 60;
            if (Application.isBatchMode) UseVirtualScreen();

            var canvasGo = new GameObject("DeskCanvas", typeof(RectTransform));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = Camera;
            _canvas.planeDistance = 5f;
            _canvas.pixelPerfect = false;
            _scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            _scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
            _scaler.scaleFactor = UiMetrics.Scale;   // one canvas unit = one dp on a phone (UiMetrics)
            _scaler.referencePixelsPerUnit = 100f;
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.transform.SetParent(transform, false);
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            var root = (RectTransform)canvasGo.transform;
            // the wooden desk under everything, edge to edge (outside the safe area too)
            var deskColour = UiFactory.Image("DeskColour", root, UiTheme.Desk);
            UiFactory.Stretch(deskColour.rectTransform);
            _wood = UiFactory.Raw("Wood", root, PaperArt.Wood, WoodTint());
            UiFactory.Stretch(_wood.rectTransform);
            _wood.gameObject.AddComponent<TileToSize>().Unit = new Vector2(512f, 512f);
            var light = UiFactory.Raw("Light", root, PaperArt.Vignette, Color.white);
            UiFactory.Stretch(light.rectTransform);

            _safe = UiFactory.Rect("SafeArea", root);
            _desk = UiFactory.Rect("Desk", _safe);
            BuildHeader();
            _body = UiFactory.Rect("Body", _desk);
            _tabBar = UiFactory.Rect("Tabs", _desk);
            UiFactory.HStack(_tabBar, 4f, TextAnchor.LowerLeft);
            BuildToast(root);
            BuildSkipCatcher(root);
            // while the (IMGUI) settings dialog is open, taps must not reach the desk underneath (the seal above all)
            var blocker = UiFactory.Image("ModalBlocker", root, new Color(0f, 0f, 0f, 0.35f));
            blocker.raycastTarget = true;
            UiFactory.Stretch(blocker.rectTransform);
            _modalBlocker = blocker.gameObject;
            _modalBlocker.SetActive(false);

            UiSettings.Changed += OnSettingsChanged;
        }

        private void OnDestroy()
        {
            UiSettings.Changed -= OnSettingsChanged;
            if (_virtualTarget != null) _virtualTarget.Release();
        }

        private RenderTexture _virtualTarget;

        /// <summary>
        /// -batchmode has no window (Screen says 640x480), so the desk is laid out for a fixed screen and the camera renders
        /// into a texture of that size; /screenshot then shows what a player would see. -deskWidth / -deskHeight / -deskScale
        /// choose the screen (default 1280x720 at scale 1; e.g. 2400 1080 2.5 for the 20:9 phone).
        /// </summary>
        private void UseVirtualScreen()
        {
            int w = IntArg("-deskWidth", 1280), h = IntArg("-deskHeight", 720);
            float scale = 0f;
            string sc = Arg("-deskScale");
            if (sc != null) float.TryParse(sc, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out scale);
            UiMetrics.UseVirtualScreen(w, h, scale);
            _virtualTarget = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "VirtualScreen" };
            Camera.targetTexture = _virtualTarget;
        }

        private static string Arg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, System.StringComparison.Ordinal)) return args[i + 1];
            }
            return null;
        }

        private static int IntArg(string name, int fallback)
        {
            string v = Arg(name);
            return v != null && int.TryParse(v, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n) && n > 0 ? n : fallback;
        }

        private static Color WoodTint()
        {
            // the photographed wood is lighter than the desk colour; darken it towards #3B2A1A. The drawn fallback is white
            // with dark streaks, so it takes the desk colour directly.
            bool photo = PaperArt.Wood.name != "WoodDrawn";
            return photo ? new Color(0.42f, 0.33f, 0.26f, 1f) : UiTheme.Desk;
        }

        private void BuildHeader()
        {
            var header = UiFactory.Rect("Header", _desk);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, DeskConstants.HeaderHeight);
            header.anchoredPosition = Vector2.zero;

            var title = UiFactory.Text("Title", header, UiFonts.SerifBold, UiTheme.TitleSize, UiTheme.Paper, TextAlignmentOptions.MidlineLeft, 0.2f);
            UiFactory.Stretch(title.rectTransform, DeskConstants.PadX, 0f, 0f, 0f);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.text = "Statute City";

            // the HUD at the top right (W2 §9: turn / loopholes / ending)
            var hud = UiFactory.Rect("Hud", header);
            hud.anchorMin = new Vector2(0f, 0f);
            hud.anchorMax = new Vector2(1f, 1f);
            hud.offsetMin = new Vector2(240f, 0f);
            hud.offsetMax = new Vector2(-DeskConstants.PadX, 0f);
            UiFactory.HStack(hud, 18f, TextAnchor.MiddleRight);
            _hudTurn = HudText(hud, UiFonts.SerifRegular, UiTheme.YearSize);
            _hudLoophole = HudText(hud, UiFonts.SansRegular, 13f);
            _hudEnding = HudText(hud, UiFonts.SansRegular, 13f);
            var settings = UiFactory.Button("Settings", hud, "設定", UiFonts.SansMedium, 13f, UiTheme.Paper,
                UiTheme.WithAlpha(UiTheme.Paper, 0.12f), () => { if (_slm != null) _slm.ToggleSettings(); }, out _);
            var le = settings.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredWidth = 72f;
            le.preferredHeight = 40f;
            le.flexibleHeight = 0f;
        }

        private static TextMeshProUGUI HudText(RectTransform parent, TMP_FontAsset font, float size)
        {
            var t = UiFactory.Text("Hud", parent, font, size, UiTheme.Paper, TextAlignmentOptions.MidlineRight);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        private void BuildPanels()
        {
            if (_documents != null) return;
            CoreData data = _session.Engine.Data;
            _documents = new DocumentPanel(_body, _session.Engine, Submit, () => _session.State.Turn);
            _map = new MapPanel(_body, data.Balance);
            _news = new NewspaperPanel(_body, data);
            _ledger = new LedgerPanel(_body, data.Balance);
            _papers.AddRange(new[] { _documents.Paper, _map.Paper, _news.Paper, _ledger.Paper });
            AddTab("書類", _documents.Paper);
            AddTab("地図", _map.Paper);
            AddTab("新聞", _news.Paper);
            AddTab("台帳", _ledger.Paper);
            _screenSignature = 0;   // lay out on the next frame
        }

        private void AddTab(string label, PaperPanel panel)
        {
            var tab = new Tab { Label = label, Panel = panel };
            int index = _tabs.Count;
            tab.Button = UiFactory.Button("Tab" + label, _tabBar, label, UiFonts.SansMedium, 13f, UiTheme.Ink, UiTheme.Paper, () => SelectTab(index), out tab.Text);
            tab.Back = (UnityEngine.UI.Image)tab.Button.targetGraphic;
            var le = tab.Button.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredWidth = 84f;
            le.preferredHeight = 40f;
            _tabs.Add(tab);
        }

        /// <summary>The seal: one SubmitTurn on the session, the same call as the bridge's /law. Returns an error or null.</summary>
        private string Submit(List<string> statutes)
        {
            if (_session == null) return "準備中";
            var r = _session.SubmitTurn(statutes);
            if (r.IsOk) return null;
            if (r.Error != null && r.Error.Code == ErrorCodes.RunEnded) return "任期が終わっています";
            return r.Error != null ? r.Error.Message : "不明なエラー";
        }

        private void Update()
        {
            if (_documents == null) return;
            if (_screenSignature != UiMetrics.Signature || _appliedLayout != UiSettings.Layout) LayoutDesk();
            if (!Mathf.Approximately(_appliedTextScale, UiSettings.TextScale)) ApplyTextScale();
            _documents.Tick();
            Redraw();
            UpdateToast();
            _skipCatcher.SetActive(Tweens.AnySkippable && _session.State.Turn >= UiSettings.RepeatSkipFromTurn);
            _modalBlocker.SetActive(_slm != null && _slm.SettingsOpen);
            GuardPerformance();
        }

        private void Redraw()
        {
            string narration = _slm != null ? _slm.Narration : "";
            bool fromModel = _slm != null && _slm.NarrationFromModel;
            if (_session.Revision != _drawnRevision)
            {
                _drawnRevision = _session.Revision;
                GameState s = _session.State;
                TurnReport report = _session.LastReport;
                _documents.OnState(s);
                _map.OnState(s, report);
                _news.OnState(s, report, _drawnRevision, narration, fromModel);
                _ledger.OnState(s);
                _shownNarration = narration;
                Balance bal = _session.Engine.Data.Balance;
                _hudTurn.text = "ターン " + s.Turn + "/" + bal.TurnLimit;
                _hudLoophole.text = "脱法 " + s.LoopholeCount + " 回";
                _hudEnding.text = s.RunEnded && s.EndingId.HasValue ? "結末: " + SlmPrompts.EndingName(_session.Engine.Data, s.EndingId.Value) : "結末: 未定";
            }
            else if (narration != _shownNarration)
            {
                _shownNarration = narration;
                _news.SetBody(narration, fromModel);
            }
            if (_slm != null && _slm.TakeToast()) ShowToast("助言: オフラインのため定型文");
        }

        // ------------------------------------------------------------------ layout

        private void LayoutDesk()
        {
            _screenSignature = UiMetrics.Signature;
            _appliedLayout = UiSettings.Layout;
            _scaler.scaleFactor = UiMetrics.Scale;
            float scale = UiMetrics.Scale;

            // safe area in canvas units (UiMetrics keeps notches and system bars out)
            Rect safePx = UiMetrics.SafeAreaPx;
            float sw = UiMetrics.ScreenWidth, sh = UiMetrics.ScreenHeight;
            _safe.anchorMin = new Vector2(safePx.xMin / sw, safePx.yMin / sh);
            _safe.anchorMax = new Vector2(safePx.xMax / sw, safePx.yMax / sh);
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            float w = safePx.width / scale, h = safePx.height / scale;

            DeskLayoutMode mode = UiSettings.Layout;
            int columns = mode == DeskLayoutMode.ThreeColumns ? 3 : mode == DeskLayoutMode.TwoColumns ? 2 : mode == DeskLayoutMode.OneColumn ? 1 :
                w >= DeskConstants.ThreeColumnMin ? 3 : w >= DeskConstants.TwoColumnMin ? 2 : 1;
            // forced three columns on a narrow screen: lay out at 1280 and shrink the whole desk (smaller text)
            float shrink = columns == 3 && w < DeskConstants.ThreeColumnMin && mode == DeskLayoutMode.ThreeColumns ? w / DeskConstants.ThreeColumnMin : 1f;
            float dw = w / shrink, dh = h / shrink;
            _desk.anchorMin = _desk.anchorMax = new Vector2(0f, 1f);
            _desk.pivot = new Vector2(0f, 1f);
            _desk.anchoredPosition = Vector2.zero;
            _desk.sizeDelta = new Vector2(dw, dh);
            _desk.localScale = new Vector3(shrink, shrink, 1f);
            _columns = columns;

            float top = DeskConstants.HeaderHeight + DeskConstants.PadTop;
            float bodyW = dw - DeskConstants.PadX * 2f;
            bool tabs = columns < 3;
            float tabH = tabs ? 40f : 0f;
            _tabBar.gameObject.SetActive(tabs);
            if (tabs)
            {
                UiFactory.Place(_tabBar, DeskConstants.PadX + (columns == 2 ? bodyW * 0.55f + DeskConstants.Gap : 0f), top, 600f, tabH);
                top += tabH;
            }
            float bodyH = dh - top - DeskConstants.PadBottom;
            UiFactory.Place(_body, DeskConstants.PadX, top, bodyW, bodyH);

            foreach (PaperPanel p in _papers) p.Root.gameObject.SetActive(false);
            if (columns == 3)
            {
                float right = Mathf.Clamp(bodyW * 0.30f, DeskConstants.RightMin, DeskConstants.RightMax);
                float left = Mathf.Clamp(bodyW * 0.26f, DeskConstants.LeftMin, DeskConstants.LeftMax);
                float center = bodyW - left - right - DeskConstants.Gap * 2f;
                if (center < DeskConstants.CenterMin)
                {
                    float lack = DeskConstants.CenterMin - center;
                    float fromLeft = Mathf.Min(lack, left - DeskConstants.LeftMin);
                    left -= fromLeft;
                    lack -= fromLeft;
                    right -= Mathf.Min(lack, right - DeskConstants.RightMin);
                    center = bodyW - left - right - DeskConstants.Gap * 2f;
                }
                Show(_documents.Paper, 0f, 0f, left, bodyH);
                Show(_map.Paper, left + DeskConstants.Gap, 0f, center, bodyH);
                float rx = left + center + DeskConstants.Gap * 2f;
                float newsH = Mathf.Round((bodyH - DeskConstants.Gap) * 0.38f);
                Show(_news.Paper, rx, 0f, right, newsH);
                Show(_ledger.Paper, rx, newsH + DeskConstants.Gap, right, bodyH - newsH - DeskConstants.Gap);
                foreach (Tab t in _tabs) t.Button.gameObject.SetActive(false);
            }
            else if (columns == 2)
            {
                // the map stays open on the left; the other papers share the right with tabs
                float leftW = Mathf.Round(bodyW * 0.55f);
                Show(_map.Paper, 0f, -tabH, leftW, bodyH + tabH);   // the tab bar is only over the right column
                for (int i = 0; i < _tabs.Count; i++) _tabs[i].Button.gameObject.SetActive(_tabs[i].Panel != _map.Paper);
                if (_tabs[_selectedTab].Panel == _map.Paper) _selectedTab = 0;
                Show(_tabs[_selectedTab].Panel, leftW + DeskConstants.Gap, 0f, bodyW - leftW - DeskConstants.Gap, bodyH);
            }
            else
            {
                foreach (Tab t in _tabs) t.Button.gameObject.SetActive(true);
                Show(_tabs[_selectedTab].Panel, 0f, 0f, bodyW, bodyH);
            }
            RefreshTabs();
        }

        private static void Show(PaperPanel p, float x, float y, float w, float h)
        {
            p.Root.gameObject.SetActive(true);
            UiFactory.Place(p.Root, x, y, w, h);
        }

        private void SelectTab(int index)
        {
            if (index == _selectedTab) return;
            _selectedTab = index;
            LayoutDesk();
            // bring the paper to hand: paper-fade (focus 350 ms, 120 ms with reduced motion)
            PaperPanel p = _tabs[index].Panel;
            float rise = UiSettings.ReduceMotion ? 0f : DeskConstants.FadeRise;
            Tweens.Run(UiSettings.FocusSeconds, Ease.OutCubic, q =>
            {
                p.Group.alpha = q;
                p.Sheet.anchoredPosition = new Vector2(0f, -rise * (1f - q));
            });
        }

        private void RefreshTabs()
        {
            for (int i = 0; i < _tabs.Count; i++)
            {
                bool on = i == _selectedTab;
                _tabs[i].Back.color = on ? UiTheme.Paper : UiTheme.WithAlpha(UiTheme.Paper, 0.45f);
                _tabs[i].Text.color = on ? UiTheme.Ink : UiTheme.InkSoft;
                _tabs[i].Text.text = (on ? "● " : "") + _tabs[i].Label;   // the selected tab is marked by shape too, not by colour only
            }
        }

        // ------------------------------------------------------------------ settings, toast, skip, performance

        private void OnSettingsChanged()
        {
            _screenSignature = 0;
            foreach (PaperPanel p in _papers)
            {
                foreach (var s in p.Shadows) s.enabled = !UiSettings.LowQuality;
            }
            if (UiSettings.LowQuality) _wood.enabled = false;
        }

        private void ApplyTextScale()
        {
            _appliedTextScale = UiSettings.TextScale;
            ScaledText.ApplyAll(_appliedTextScale);
            _documents.ApplyTextScale();
        }

        private void BuildToast(RectTransform root)
        {
            var p = UiFactory.Paper("Toast", root, 14f, 8f);
            _toast = p.Root;
            _toast.anchorMin = _toast.anchorMax = new Vector2(0.5f, 0f);
            _toast.pivot = new Vector2(0.5f, 0f);
            _toast.sizeDelta = new Vector2(360f, 40f);
            _toast.anchoredPosition = new Vector2(0f, 24f);
            _toastText = UiFactory.Text("Text", p.Content, UiFonts.SansRegular, UiTheme.NoteSize + 1f, UiTheme.Ink, TextAlignmentOptions.Center);
            UiFactory.Stretch(_toastText.rectTransform);
            _toast.gameObject.SetActive(false);
        }

        private void ShowToast(string text)
        {
            _toastText.text = text;
            _toastUntil = Time.realtimeSinceStartup + DeskConstants.ToastSeconds;
            _toast.gameObject.SetActive(true);
            _toast.SetAsLastSibling();
        }

        private void UpdateToast()
        {
            if (_toast.gameObject.activeSelf && Time.realtimeSinceStartup >= _toastUntil) _toast.gameObject.SetActive(false);
        }

        /// <summary>A transparent layer over the desk while a skippable animation runs (D4): a tap completes it.</summary>
        private void BuildSkipCatcher(RectTransform root)
        {
            var img = UiFactory.Image("SkipCatcher", root, new Color(0f, 0f, 0f, 0f));
            img.raycastTarget = true;
            UiFactory.Stretch(img.rectTransform);
            var b = img.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.transition = UnityEngine.UI.Selectable.Transition.None;
            b.onClick.AddListener(Tweens.CompleteSkippable);
            var hint = UiFactory.Text("Hint", img.transform, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.PaperOnDesk, TextAlignmentOptions.BottomRight);
            UiFactory.Stretch(hint.rectTransform, 0f, 0f, DeskConstants.PadX, 6f);
            hint.text = "タップで演出を省略";
            _skipCatcher = img.gameObject;
            _skipCatcher.SetActive(false);
        }

        /// <summary>Below 45 fps for 3 s (one-second samples): shadows and the wood texture off (UI spec §6). Not in batch runs.</summary>
        private void GuardPerformance()
        {
            if (Application.isBatchMode || UiSettings.LowQuality) return;
            _fpsFrames++;
            float now = Time.unscaledTime;
            if (_fpsWindowStart <= 0f) { _fpsWindowStart = now; _fpsFrames = 0; return; }
            float span = now - _fpsWindowStart;
            if (span < DeskConstants.FpsSampleSeconds) return;
            float fps = _fpsFrames / span;
            _fpsWindowStart = now;
            _fpsFrames = 0;
            _lowFpsSeconds = fps < DeskConstants.LowFpsThreshold ? _lowFpsSeconds + span : 0f;
            if (_lowFpsSeconds >= DeskConstants.LowFpsWindowSeconds)
            {
                Debug.Log("[StatuteCity] frame rate stayed below " + DeskConstants.LowFpsThreshold + " fps; shadows and the wood texture are turned off");
                UiSettings.EnterLowQuality();
            }
        }
    }
}
