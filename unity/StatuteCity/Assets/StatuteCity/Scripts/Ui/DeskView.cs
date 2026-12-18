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
    /// The desk (UI spec v1.0, §11 D6): "documents on a desk and a spread map", built in uGUI at startup. The papers lie on a
    /// 3D wooden desk seen from above and in front by a perspective camera (DeskStage); the header strip 52 with the title and
    /// the top-right HUD (turn, loopholes, ending, settings), the toast and the overlays are drawn flat on top by a second camera.
    /// Layout (2026-12-18): left = documents (statute input), centre = map, right = newspaper and the sixteen-axis ledger.
    /// Narrower than 1280 units: two columns and tabs; narrower than 900: one column and tabs (or a forced layout from settings).
    ///
    /// Both cameras draw for Camera.Render (the bridge's /screenshot), in release builds too. The desk reads the session on
    /// the main thread when its revision changes; the only thing it does to the game is SubmitTurn from the seal, the same
    /// call the bridge makes.
    /// </summary>
    public sealed class DeskView : MonoBehaviour
    {
        private BridgeSession _session;
        private SlmPanel _slm;
        private int _drawnRevision = -1;
        private int _screenSignature;
        private DeskLayoutMode _appliedLayout = (DeskLayoutMode)(-1);
        private float _appliedTextScale = -1f;
        private float _appliedLedgerHeight = -1f;
        private string _appliedLocale;

        private Canvas _canvas;   // the HUD canvas (header, toast, overlays)
        private UnityEngine.UI.CanvasScaler _scaler;
        private DeskStage _stage;
        private RectTransform _safe, _desk, _body, _tabBar;
        private TextMeshProUGUI _hudTurn, _hudLoophole, _hudEnding;
        private TextMeshProUGUI _settingsLabel, _skipHintLabel;
        private DocumentPanel _documents;
        private MapDiorama _map;
        private NewspaperPanel _news;
        private LedgerPanel _ledger;
        private readonly List<PaperPanel> _papers = new List<PaperPanel>();
        private readonly List<Tab> _tabs = new List<Tab>();
        private int _selectedTab;
        private int _columns = 3;
        private float _newsX, _newsW, _rightH;   // the right column in three columns (FitNews)
        private string _shownNarration;
        private GameObject _skipCatcher;
        private TextMeshProUGUI _title;
        private RectTransform _header;
        private float _fakeKeyboardPx;
        private float _imeHeight, _imeCheckedAt = -1f;   // the keyboard's height as Android reports it, polled while typing   // -deskKeyboard PX: batch screenshots of the lifted desk (a keyboard this tall is "up")
        private bool _forceSkipHint;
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
            public string Key;
            public PaperPanel Panel;
            public UnityEngine.UI.Button Button;
            public UnityEngine.UI.Image Back;
            public TextMeshProUGUI Text;
        }

        /// <summary>The desk camera (perspective); <see cref="Cameras"/> lists both cameras in drawing order.</summary>
        public Camera Camera { get; private set; }

        public Camera[] Cameras
        {
            get { return _stage != null ? new[] { _stage.DeskCamera, _stage.HudCamera } : new[] { Camera }; }
        }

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
            _stage = new DeskStage(transform, Camera);
            // A phone defaults to 30 fps; the desk aims at 45+ (UI spec §9). Batch runs keep their own frame rate.
            if (!Application.isBatchMode) Application.targetFrameRate = 60;
            if (Application.isBatchMode) UseVirtualScreen();

            var canvasGo = new GameObject("HudCanvas", typeof(RectTransform));
            canvasGo.layer = DeskStage.HudLayer;
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _stage.HudCamera;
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
            _safe = UiFactory.Rect("SafeArea", root);
            BuildHeader();
            // the papers' layout lives on the desk's canvas
            _desk = _stage.Papers;
            _body = UiFactory.Rect("Body", _desk);
            _tabBar = UiFactory.Rect("Tabs", _desk);
            UiFactory.HStack(_tabBar, 4f, TextAnchor.LowerLeft);
            BuildToast(_safe);
            BuildSkipCatcher(_safe);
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
            // -deskSafeArea x,y,w,h (pixels, origin bottom left): the phone's safe area, e.g. 105,0,2295,1080 for the
            // edge 40 neo in landscape; -deskKeyboard PX: a keyboard of that height is up for the draft (lift screenshots)
            string safe = Arg("-deskSafeArea");
            if (safe != null)
            {
                string[] parts = safe.Split(',');
                var v = new float[4];
                bool ok = parts.Length == 4;
                for (int i = 0; ok && i < 4; i++)
                {
                    ok = float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i]);
                }
                if (ok) UiMetrics.UseVirtualSafeArea(new Rect(v[0], v[1], v[2], v[3]));
            }
            _fakeKeyboardPx = IntArg("-deskKeyboard", 0);
            _virtualTarget = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "VirtualScreen", antiAliasing = 4 };
            _stage.DeskCamera.targetTexture = _virtualTarget;
            _stage.HudCamera.targetTexture = _virtualTarget;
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

        private void BuildHeader()
        {
            var header = UiFactory.Rect("Header", _safe);
            _header = header;
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, DeskConstants.HeaderHeight);
            header.anchoredPosition = Vector2.zero;

            var title = UiFactory.Text("Title", header, UiFonts.SerifBold, UiTheme.TitleSize, UiTheme.Paper, TextAlignmentOptions.MidlineLeft, 0.2f);
            _title = title;
            UiFactory.Stretch(title.rectTransform, DeskConstants.PadX, 0f, 0f, 0f);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.text = UiStrings.T("app.title");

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
            var settings = UiFactory.Button("Settings", hud, UiStrings.T("btn.settings"), UiFonts.SansMedium, 13f, UiTheme.Paper,
                UiTheme.WithAlpha(UiTheme.Paper, 0.12f), () => { if (_slm != null) _slm.ToggleSettings(); }, out _settingsLabel);
            var le = settings.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredWidth = 80f;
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
            _map = new MapDiorama(_body, _stage, data);
            _news = new NewspaperPanel(_body, data);
            _ledger = new LedgerPanel(_body, data.Balance);
            _papers.AddRange(new[] { _documents.Paper, _map.Paper, _news.Paper, _ledger.Paper });
            // each paper lies a few units above the desk, the newspaper on top of the pile
            UiFactory.Raise(_documents.Paper, 6f);
            UiFactory.Raise(_map.Paper, 4f);
            UiFactory.Raise(_news.Paper, 7f);
            UiFactory.Raise(_ledger.Paper, 5f);
            // screenshot aids (batch runs finish every animation at once): -deskStampAt P freezes the stamp at progress P,
            // -deskShowSkipHint shows the D4 skip layer. Presentation only; nothing is submitted.
            string stampAt = Arg("-deskStampAt");
            if (stampAt != null && float.TryParse(stampAt, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float at))
            {
                _documents.PreviewStamp(Mathf.Clamp01(at));
            }
            _forceSkipHint = Arg("-deskShowSkipHint") != null || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-deskShowSkipHint") >= 0;
            // D12: the ledger is not a tab; it lives in the header band only in developer mode
            AddTab("tab.documents", _documents.Paper);
            AddTab("tab.map", _map.Paper);
            AddTab("tab.news", _news.Paper);
            _appliedLocale = UiSettings.Locale;
            _screenSignature = 0;   // lay out on the next frame
        }

        private void AddTab(string key, PaperPanel panel)
        {
            var tab = new Tab { Key = key, Panel = panel };
            int index = _tabs.Count;
            tab.Button = UiFactory.Button("Tab" + key, _tabBar, UiStrings.T(key), UiFonts.SansMedium, 13f, UiTheme.Ink, UiTheme.Paper, () => SelectTab(index), out tab.Text);
            tab.Back = (UnityEngine.UI.Image)tab.Button.targetGraphic;
            var le = tab.Button.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredWidth = 104f;
            le.preferredHeight = 40f;
            _tabs.Add(tab);
        }

        /// <summary>The seal: one SubmitTurn on the session, the same call as the bridge's /law. Returns an error or null.</summary>
        private string Submit(List<string> statutes)
        {
            if (_session == null) return UiStrings.T("error.preparing");
            var r = _session.SubmitTurn(statutes);
            if (r.IsOk) return null;
            if (r.Error != null && r.Error.Code == ErrorCodes.RunEnded) return UiStrings.T("error.run_ended");
            return r.Error != null ? r.Error.Message : UiStrings.T("error.unknown");
        }

        private void Update()
        {
            if (_documents == null) return;
            _stage.Tick();
            float wantedLedger = UiSettings.DeveloperMode ? _ledger.BandHeight : 0f;
            bool ledgerChanged = UiSettings.DeveloperMode && !Mathf.Approximately(_appliedLedgerHeight, wantedLedger);
            if (_screenSignature != UiMetrics.Signature || _appliedLayout != UiSettings.Layout || ledgerChanged) LayoutDesk();
            if (!Mathf.Approximately(_appliedTextScale, UiSettings.TextScale)) ApplyTextScale();
            _documents.Tick();
            Redraw();
            UpdateToast();
            bool skippable = _forceSkipHint || (Tweens.AnySkippable && _session.State.Turn >= UiSettings.RepeatSkipFromTurn);
            _skipCatcher.SetActive(skippable);
            _title.enabled = !skippable;   // the skip hint stands in the title's place meanwhile
            LiftOverKeyboard();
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
                _screenSignature = 0;   // the map sheet's figures may have wrapped differently: refit on the next frame
                _news.OnState(s, report, _drawnRevision, narration, fromModel);
                _ledger.OnState(s);
                FitNews();   // the headline of the new issue may need more room
                _shownNarration = narration;
                UpdateHud(s);
            }
            else if (narration != _shownNarration)
            {
                _shownNarration = narration;
                _news.SetBody(narration, fromModel);
                FitNews();
            }
            if (_slm != null && _slm.TakeToast()) ShowToast(UiStrings.T("toast.offline"));
        }

        private void UpdateHud(GameState s)
        {
            Balance bal = _session.Engine.Data.Balance;
            _hudTurn.text = UiStrings.T("hud.turn", s.Turn, bal.TurnLimit);
            _hudLoophole.text = UiStrings.T("hud.loophole", s.LoopholeCount);
            string ending = s.RunEnded && s.EndingId.HasValue
                ? UiStrings.EndingName(_session.Engine.Data, s.EndingId.Value)
                : UiStrings.T("ending.undecided");
            _hudEnding.text = UiStrings.T("hud.ending", ending);
        }

        private void ApplyLocale()
        {
            _appliedLocale = UiSettings.Locale;
            _title.text = UiStrings.T("app.title");
            if (_settingsLabel != null) _settingsLabel.text = UiStrings.T("btn.settings");
            if (_skipHintLabel != null) _skipHintLabel.text = UiStrings.T("skip.hint");
            foreach (Tab t in _tabs)
            {
                t.Button.name = "Tab" + t.Key;
            }
            RefreshTabs();
            _documents.ApplyLocale();
            _map.ApplyLocale();
            _news.ApplyLocale();
            _ledger.ApplyLocale();
            if (_session != null) UpdateHud(_session.State);
            if (_toast.gameObject.activeSelf) _toastText.text = UiStrings.T("toast.offline");
        }

        // ------------------------------------------------------------------ layout

        private void LayoutDesk()
        {
            _screenSignature = UiMetrics.Signature;
            _appliedLayout = UiSettings.Layout;
            _scaler.scaleFactor = UiMetrics.Scale;
            float scale = UiMetrics.Scale;

            // safe area (UiMetrics keeps notches and system bars out): the HUD canvas uses it directly
            Rect safePx = UiMetrics.SafeAreaPx;
            float sw = UiMetrics.ScreenWidth, sh = UiMetrics.ScreenHeight;
            _safe.anchorMin = new Vector2(safePx.xMin / sw, safePx.yMin / sh);
            _safe.anchorMax = new Vector2(safePx.xMax / sw, safePx.yMax / sh);
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            float w = safePx.width / scale;
            // The automatic choice goes by the screen's width in dp (UI spec §2: "under 1280 two columns, under 900 one"; the
            // edge 40 neo's 960 dp is two columns). The safe area is not counted: on that phone the camera cutout takes 105 px
            // (42 dp) on one side, leaving 918 dp, only just above 900, and a navigation bar on the side (button navigation)
            // would tip it into one column. The papers themselves are still laid out inside the safe area.
            float screenDp = sw / scale;

            DeskLayoutMode mode = UiSettings.Layout;
            int columns = mode == DeskLayoutMode.ThreeColumns ? 3 : mode == DeskLayoutMode.TwoColumns ? 2 : mode == DeskLayoutMode.OneColumn ? 1 :
                screenDp >= DeskConstants.ThreeColumnMin ? 3 : screenDp >= DeskConstants.TwoColumnMin ? 2 : 1;
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[StatuteCity] desk layout: screen {0}x{1}px, safe area {2}, {3:0.##} px/dp, screen {4:0} dp, safe {5:0} dp, {6} column(s) ({7})",
                sw, sh, safePx, scale, screenDp, w, columns, mode));
            // forced three columns on a narrow screen: lay out at 1280 and shrink the whole desk (smaller text)
            float shrink = columns == 3 && w < DeskConstants.ThreeColumnMin && mode == DeskLayoutMode.ThreeColumns ? w / DeskConstants.ThreeColumnMin : 1f;
            _columns = columns;

            // the papers fill the band below the header, inside the safe area with the desk's margins (pixels, y up)
            var band = Rect.MinMaxRect(
                safePx.xMin + DeskConstants.PadX * scale,
                safePx.yMin + DeskConstants.PadBottom * scale,
                safePx.xMax - DeskConstants.PadX * scale,
                safePx.yMax - (DeskConstants.HeaderHeight + DeskConstants.PadTop) * scale);
            Vector2 canvas = _stage.Fit(new Vector2(sw, sh), band, scale, shrink);
            float dw = canvas.x, dh = canvas.y;

            float bodyW = dw;
            bool devMode = UiSettings.DeveloperMode;
            float ledgerH = devMode ? _ledger.BandHeight : 0f;
            float top = 0f;
            if (devMode) top += ledgerH + DeskConstants.Gap;
            bool tabs = columns < 3;
            float tabH = tabs ? 40f : 0f;
            _tabBar.gameObject.SetActive(tabs);
            if (tabs)
            {
                UiFactory.Place(_tabBar, columns == 2 ? bodyW * 0.55f + DeskConstants.Gap : 0f, top, 600f, tabH);
                top += tabH;
            }
            float bodyH = dh - top;
            UiFactory.Place(_body, 0f, top, bodyW, bodyH);

            foreach (PaperPanel p in _papers) p.Root.gameObject.SetActive(false);
            _map.Hide();
            if (devMode)
            {
                // D12: the ledger paper sits right under the header, in a band of its own (above the columns and tabs)
                Show(_ledger.Paper, 0f, -top, bodyW, ledgerH);
                _ledger.Reflow(bodyW, ledgerH);
                _appliedLedgerHeight = ledgerH;
            }
            else
            {
                _ledger.Paper.Root.gameObject.SetActive(false);
                _appliedLedgerHeight = 0f;
            }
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
                _map.ShowColumn(left + DeskConstants.Gap, 0f, center, bodyH, top, dw, dh);
                Show(_news.Paper, left + center + DeskConstants.Gap * 2f, 0f, right, bodyH);
                foreach (Tab t in _tabs) t.Button.gameObject.SetActive(false);
            }
            else if (columns == 2)
            {
                // the map stays open on the left; the other papers share the right with tabs
                float leftW = Mathf.Round(bodyW * 0.55f);
                _map.ShowColumn(0f, -tabH, leftW, bodyH + tabH, top, dw, dh);   // the tab bar is only over the right column
                for (int i = 0; i < _tabs.Count; i++) _tabs[i].Button.gameObject.SetActive(_tabs[i].Panel != _map.Paper);
                if (_tabs[_selectedTab].Panel == _map.Paper) _selectedTab = 0;
                Show(_tabs[_selectedTab].Panel, leftW + DeskConstants.Gap, 0f, bodyW - leftW - DeskConstants.Gap, bodyH);
            }
            else
            {
                foreach (Tab t in _tabs) t.Button.gameObject.SetActive(true);
                if (_tabs[_selectedTab].Panel == _map.Paper) _map.ShowColumn(0f, 0f, bodyW, bodyH, top, dw, dh);
                else Show(_tabs[_selectedTab].Panel, 0f, 0f, bodyW, bodyH);
            }
            RefreshTabs();
        }

        private void FitNews()
        {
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
            DeskSounds.Tab();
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
                _tabs[i].Text.text = (on ? "● " : "") + UiStrings.T(_tabs[i].Key);   // the selected tab is marked by shape too, not by colour only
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
            _stage.SetLowQuality(UiSettings.LowQuality);
            if (_documents != null && !string.Equals(_appliedLocale, UiSettings.Locale)) ApplyLocale();
        }

        private void ApplyTextScale()
        {
            _appliedTextScale = UiSettings.TextScale;
            ScaledText.ApplyAll(_appliedTextScale);
            _documents.ApplyTextScale();
            FitNews();   // larger text wraps the headings to more lines (PC play check F3)
            LayoutDesk();   // the wrapped map sheet and ledger rows need the same reflow
        }

        private void BuildToast(RectTransform root)
        {
            var p = UiFactory.Paper("Toast", root, 14f, 8f);
            _toast = p.Root;
            _toast.anchorMin = _toast.anchorMax = new Vector2(0.5f, 0f);
            _toast.pivot = new Vector2(0.5f, 0f);
            _toast.sizeDelta = new Vector2(360f, 40f);
            _toast.anchoredPosition = new Vector2(0f, 24f);   // inside the safe area, above its bottom edge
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

        /// <summary>
        /// A transparent layer over the desk while a skippable animation runs (D4): a tap completes it. Its hint sits in the
        /// middle of the header strip inside the safe area, on a dark label (device check finding 4: at the screen's bottom
        /// edge it was cut and ran into the "Development Build" mark; PC play check F8: at the bottom centre it covered the map).
        /// </summary>
        private void BuildSkipCatcher(RectTransform parent)
        {
            var img = UiFactory.Image("SkipCatcher", parent, new Color(0f, 0f, 0f, 0f));
            img.raycastTarget = true;
            UiFactory.Stretch(img.rectTransform);
            var b = img.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.transition = UnityEngine.UI.Selectable.Transition.None;
            b.onClick.AddListener(Tweens.CompleteSkippable);
            var label = UiFactory.Image("HintBack", img.transform, new Color(0.10f, 0.07f, 0.04f, 0.72f), PaperArt.Rounded, true);
            // in the header strip, in the title's place (the title hides meanwhile): inside the safe area, clear of the papers
            // (at the bottom it covered the map's legend, PC play check F8) and of the HUD, which never reaches the first 240
            // units (in the middle of the header it ran into the HUD on the phone's 824 dp and at text 1.3)
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0f, 1f);
            label.rectTransform.pivot = new Vector2(0f, 0.5f);
            label.rectTransform.anchoredPosition = new Vector2(DeskConstants.PadX, -DeskConstants.HeaderHeight / 2f);
            var fit = label.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            fit.padding = new RectOffset(14, 14, 5, 6);
            fit.childControlWidth = fit.childControlHeight = true;
            var size = label.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            size.horizontalFit = size.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            _skipHintLabel = UiFactory.Text("Hint", label.transform, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.Paper, TextAlignmentOptions.Center);
            _skipHintLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _skipHintLabel.text = UiStrings.T("skip.hint");
            _skipCatcher = img.gameObject;
            _skipCatcher.SetActive(false);
        }

        /// <summary>
        /// Device check finding 6: the phone's keyboard covered the draft and the seal. While the draft has the focus and the
        /// keyboard is up, the desk is lifted until the lower of the two (the seal and its caption) clears the keyboard by a
        /// margin; it comes down when the keyboard goes. The header and the HUD stay where they are (their own camera).
        /// </summary>
        /// <summary>
        /// Height in pixels of the Android soft keyboard: the IME inset of the window (Android 11+), else the part of the
        /// screen below the window's visible frame. 0 when it is hidden, off Android, or when the query fails.
        /// </summary>
        private static float AndroidImeHeight()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                using (var decor = window.Call<AndroidJavaObject>("getDecorView"))
                {
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    {
                        if (version.GetStatic<int>("SDK_INT") >= 30)
                        {
                            using (var insets = decor.Call<AndroidJavaObject>("getRootWindowInsets"))
                            {
                                if (insets == null) return 0f;
                                using (var type = new AndroidJavaClass("android.view.WindowInsets$Type"))
                                using (var ime = insets.Call<AndroidJavaObject>("getInsets", type.CallStatic<int>("ime")))
                                {
                                    return ime.Get<int>("bottom");
                                }
                            }
                        }
                    }
                    using (var rect = new AndroidJavaObject("android.graphics.Rect"))
                    {
                        decor.Call("getWindowVisibleDisplayFrame", rect);
                        return Mathf.Max(0, decor.Call<int>("getHeight") - rect.Get<int>("bottom"));
                    }
                }
            }
            catch (System.Exception)
            {
                return 0f;
            }
#else
            return 0f;
#endif
        }

        private void LiftOverKeyboard()
        {
            float keyboard = 0f;
            if (_fakeKeyboardPx > 0f)
            {
                keyboard = _fakeKeyboardPx;
            }
            else if (_documents.InputFocused && TouchScreenKeyboard.isSupported)
            {
                // TouchScreenKeyboard.area stays empty on the edge 40 neo (GameActivity), so ask Android for the IME's inset
                // (polled a few times a second while typing); a keyboard that reports nothing is assumed to cover half
                if (Time.unscaledTime - _imeCheckedAt > 0.2f)
                {
                    _imeCheckedAt = Time.unscaledTime;
                    _imeHeight = Mathf.Max(TouchScreenKeyboard.area.height, AndroidImeHeight());
                }
                if (_imeHeight > 0f) keyboard = _imeHeight;
                else if (TouchScreenKeyboard.visible) keyboard = Screen.height * 0.5f;
            }
            if (keyboard <= 0f || !_documents.Paper.Root.gameObject.activeInHierarchy)
            {
                _stage.Lift(0f, Vector3.zero);
                _header.gameObject.SetActive(true);
                _documents.SetCompact(false);
                return;
            }
            _documents.SetCompact(true);
            // The papers may rise into the header strip: the header (title, HUD) steps aside while the keyboard is up, so the
            // draft is not drawn under it. The draft's top stays on screen; if the screen above the keyboard cannot hold both
            // the draft and the seal, the draft wins (the caret is there; the seal comes back when the keyboard goes).
            float scale = UiMetrics.Scale;
            Vector3 anchor = _documents.KeyboardAnchor(_stage.BaseScreenY);
            float need = keyboard + 8f * scale - _stage.BaseScreenY(anchor);
            float room = UiMetrics.SafeAreaPx.yMax - 6f * scale - _stage.BaseScreenY(_documents.DraftTop(_stage.BaseScreenY));
            float lift = Mathf.Clamp(need, 0f, Mathf.Max(0f, Mathf.Min(keyboard, room)));
            _stage.Lift(lift, anchor);
            _header.gameObject.SetActive(lift <= 0f);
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
            if (span > DeskConstants.FpsSampleSeconds * 2f)
            {
                // a pause (the app in the background, the editor's Pause/Step) or a long hitch, not a slow frame rate:
                // start a new sample instead of counting it (PC play check F5)
                _fpsWindowStart = now;
                _fpsFrames = 0;
                return;
            }
            float fps = _fpsFrames / span;
            _fpsWindowStart = now;
            _fpsFrames = 0;
            _lowFpsSeconds = fps < DeskConstants.LowFpsThreshold ? _lowFpsSeconds + span : 0f;
            if (_lowFpsSeconds >= DeskConstants.LowFpsWindowSeconds)
            {
                Debug.Log("[StatuteCity] frame rate stayed below " + DeskConstants.LowFpsThreshold + " fps; shadows, the wood texture, the lamp and the depth of field are turned off");
                UiSettings.EnterLowQuality();
            }
        }
    }
}
