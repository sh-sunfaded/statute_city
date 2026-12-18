using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StatuteCity.Game.Ui
{
    public sealed class MedievalMapViewStats
    {
        public int TotalGameObjects;
        public int BuildingGameObjects;
        public int RendererCount;
        public int ActiveRendererCount;
        public int NearDistrictMeshes;
        public int FarDistrictMeshes;
        public int TotalVertices;
        public int TotalTriangles;
        public int NearTriangles;
        public int FarTriangles;
        public int BuildingCount;
    }

    public struct MedievalMapScreenRect
    {
        public string Id;
        public string Text;
        public float X;
        public float Y;
        public float Width;
        public float Height;
        public float XMax { get { return X + Width; } }
        public float YMax { get { return Y + Height; } }
        public bool Overlaps(MedievalMapScreenRect o, float tol)
        {
            return X < o.XMax - tol && o.X < XMax - tol && Y < o.YMax - tol && o.Y < YMax - tol;
        }
    }

    /// <summary>
    /// Root of the independent medieval 3D map (plan B). It takes only a public MedievalMapSnapshot (never a raw
    /// MedievalState), builds merged per-district meshes, and exposes display-only camera, layer, label and control
    /// operations for the Editor self-check. It is not registered in BridgeBootstrap or DeskView.
    /// </summary>
    public sealed class MedievalMapView : MonoBehaviour
    {
        private static readonly string[] LayerKeys =
        {
            "medieval.layer.normal", "medieval.layer.roads", "medieval.layer.water",
            "medieval.layer.landvalue", "medieval.layer.risk",
        };
        private static readonly string[] LayerFallbacks = { "Normal", "Roads", "Water", "Land value", "Risk" };
        private static readonly string[] DistrictFallbacks = { "城下", "市場", "職人町", "住宅町", "河岸", "寺町", "農地", "外町" };

        private bool _initialized;
        private Camera _camera;
        private MedievalMapCamera _mapCamera;
        private Transform _sceneRoot;
        private readonly List<MeshRenderer> _nearRenderers = new List<MeshRenderer>();
        private readonly List<MeshRenderer> _farRenderers = new List<MeshRenderer>();
        private readonly List<MeshRenderer> _renderers = new List<MeshRenderer>();
        private MedievalMapMeshSet _meshSet;
        private int _totalTriangles;
        private int _activeNearTriangles;

        private Canvas _canvas;
        private CanvasScaler _scaler;
        private RectTransform _safe;
        private PaperPanel _topPanel, _bottomPanel;
        private TextMeshProUGUI _titleText, _legendText;
        private readonly TextMeshProUGUI[] _districtLabels = new TextMeshProUGUI[MedievalMapLayout.DistrictIds.Length];
        private readonly TextMeshProUGUI[] _districtButtons = new TextMeshProUGUI[MedievalMapLayout.DistrictIds.Length];
        private TextMeshProUGUI _cityButtonText;
        private readonly TextMeshProUGUI[] _cameraButtonTexts = new TextMeshProUGUI[4];
        private readonly TextMeshProUGUI[] _layerButtonTexts = new TextMeshProUGUI[5];
        private readonly Button[] _districtButtonControls = new Button[MedievalMapLayout.DistrictIds.Length];
        private Button _cityButton;
        private readonly Button[] _cameraButtons = new Button[4];
        private readonly Button[] _layerButtons = new Button[5];
        private readonly List<TextMeshProUGUI> _allTexts = new List<TextMeshProUGUI>();
        private readonly List<Button> _allButtons = new List<Button>();
        private MedievalMapLayer _layer = MedievalMapLayer.Normal;
        private string _locale;
        private float _appliedTextScale = -1f;
        private MedievalMapOverlay _currentOverlay;
        private MedievalMapScreenRect _topRect, _bottomRect, _mapAreaRect, _titleRect, _legendRect;
        private readonly MedievalMapScreenRect[] _labelRects = new MedievalMapScreenRect[MedievalMapLayout.DistrictIds.Length];
        private readonly bool[] _labelActive = new bool[MedievalMapLayout.DistrictIds.Length];
        private readonly MedievalMapScreenRect[] _buttonRects = new MedievalMapScreenRect[18];
        private MeshRenderer _overlayRenderer;
        private Mesh _overlayMesh;
        private Material[] _overlayMaterials;
        private readonly bool[] _districtVisible = new bool[MedievalMapLayout.DistrictIds.Length];

        public MedievalMapSnapshot Snapshot { get; private set; }
        public Camera Camera { get { return _camera; } }
        public Camera[] Cameras { get { return _camera == null ? new Camera[0] : new[] { _camera }; } }
        public MedievalMapMeshSet MeshSet { get { return _meshSet; } }
        public MedievalMapCamera MapCamera { get { return _mapCamera; } }
        public MedievalMapLayer Layer { get { return _layer; } }
        public MedievalMapOverlay CurrentOverlay { get { return _currentOverlay; } }
        public bool Initialized { get { return _initialized; } }
        public int BuildingGameObjectsCreated { get { return 0; } }

        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            var camGo = new GameObject("MedievalMapCamera");
            camGo.transform.SetParent(transform, false);
            _camera = camGo.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = MedievalMapLayout.CityOrthoSize;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = UiTheme.Desk;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 1000f;
            _camera.cullingMask = ~0;
            _camera.allowHDR = false;
            _camera.allowMSAA = false;
            _mapCamera = new MedievalMapCamera();
            _mapCamera.Initialize(_camera);
            BuildUi();
            _locale = UiSettings.Locale;
            _appliedTextScale = UiSettings.TextScale;
            RefreshSettings();
        }

        private static void DestroyObject(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }

        private static string Loc(string key, string fallback)
        {
            return UiStrings.Has(key) ? UiStrings.T(key) : fallback;
        }

        private string DistrictDisplayName(string id)
        {
            int idx = MedievalMapLayout.DistrictIndex(id);
            string fallback = idx >= 0 ? DistrictFallbacks[idx] : id;
            if (Snapshot != null)
            {
                for (int i = 0; i < Snapshot.Districts.Count; i++)
                {
                    if (string.Equals(Snapshot.Districts[i].Id, id, StringComparison.Ordinal) && !string.IsNullOrEmpty(Snapshot.Districts[i].Name))
                    {
                        fallback = Snapshot.Districts[i].Name;
                        break;
                    }
                }
            }
            return Loc("medieval.district." + id, fallback);
        }

        // ------------------------------------------------------------------ public display API

        public void ShowSnapshot(MedievalMapSnapshot snapshot)
        {
            if (!_initialized) Initialize();
            Snapshot = snapshot;
            RebuildScene();
            RefreshSettings();
        }

        public void ShowCity()
        {
            _mapCamera.ShowCity();
            AfterCameraChanged();
        }

        public bool SelectDistrict(string districtId)
        {
            if (!_mapCamera.SelectDistrict(districtId)) return false;
            AfterCameraChanged();
            return true;
        }

        public void Pan(float dx, float dz)
        {
            _mapCamera.Pan(dx, dz);
            AfterCameraChanged();
        }

        public void Zoom(float delta)
        {
            _mapCamera.Zoom(delta);
            AfterCameraChanged();
        }

        public void Rotate(float yawDelta, float pitchDelta)
        {
            _mapCamera.Rotate(yawDelta, pitchDelta);
            AfterCameraChanged();
        }

        public void SetLayer(MedievalMapLayer layer)
        {
            _layer = layer;
            RefreshSettings();
        }

        public bool SetDistrictVisible(string districtId, bool visible)
        {
            int idx = MedievalMapLayout.DistrictIndex(districtId);
            if (idx < 0) return false;
            _districtVisible[idx] = visible;
            UpdateLod();
            return true;
        }

        public bool IsDistrictVisible(string districtId)
        {
            int idx = MedievalMapLayout.DistrictIndex(districtId);
            return idx >= 0 && _districtVisible[idx];
        }

        public void RefreshSettings()
        {
            if (!_initialized) return;
            _mapCamera.Apply();
            RefreshOverlay();
            ApplyTexts();
            LayoutUi();
            AfterCameraChanged();
        }

        private void AfterCameraChanged()
        {
            if (!_initialized) return;
            _mapCamera.Apply();
            UpdateDistrictLabels();
            UpdateLod();
        }

        // ------------------------------------------------------------------ scene meshes

        private void RebuildScene()
        {
            if (_sceneRoot != null) DestroyObject(_sceneRoot.gameObject);
            _overlayRenderer = null;
            _overlayMesh = null;
            _overlayMaterials = null;
            var sceneGo = new GameObject("MedievalMapScene");
            sceneGo.transform.SetParent(transform, false);
            _sceneRoot = sceneGo.transform;
            for (int i = 0; i < _districtVisible.Length; i++) _districtVisible[i] = true;
            _nearRenderers.Clear();
            _farRenderers.Clear();
            _renderers.Clear();
            _activeNearTriangles = 0;
            _meshSet = MedievalMapMeshBuilder.BuildScene(Snapshot);
            _totalTriangles = 0;

            _renderers.Add(MakeRenderer("Ground", _meshSet.GroundMesh, _meshSet.GroundMaterials));
            _renderers.Add(MakeRenderer("Roads", _meshSet.RoadMesh, _meshSet.RoadMaterials));
            _renderers.Add(MakeRenderer("Water", _meshSet.WaterMesh, _meshSet.WaterMaterials));
            _renderers.Add(MakeRenderer("Shadows", _meshSet.ShadowMesh, _meshSet.ShadowMaterials));
            for (int i = 0; i < _meshSet.Districts.Count; i++)
            {
                MedievalDistrictMesh dm = _meshSet.Districts[i];
                MeshRenderer near = MakeRenderer("District_" + dm.DistrictId + "_Near", dm.NearMesh, dm.NearMaterials);
                near.gameObject.SetActive(!_mapCamera.FarLod);
                _nearRenderers.Add(near);
                _renderers.Add(near);
                _activeNearTriangles += dm.NearTriangleCount;
                MeshRenderer far = MakeRenderer("District_" + dm.DistrictId + "_Far", dm.FarMesh, dm.FarMaterials);
                far.gameObject.SetActive(_mapCamera.FarLod);
                _farRenderers.Add(far);
                _renderers.Add(far);
            }
            RefreshOverlay();
            UpdateLod();
            _totalTriangles = CountTriangles(_meshSet.GroundMesh) + CountTriangles(_meshSet.RoadMesh)
                + CountTriangles(_meshSet.WaterMesh) + CountTriangles(_meshSet.ShadowMesh)
                + _meshSet.TotalNearTriangles + _meshSet.TotalFarTriangles;
        }

        private MeshRenderer MakeRenderer(string name, Mesh mesh, Material[] materials)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_sceneRoot, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = materials != null && materials.Length > 0 ? materials : new[] { MedievalMapMeshBuilder.OpaqueMaterialFallback };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return mr;
        }

        private static int CountTriangles(Mesh mesh)
        {
            if (mesh == null) return 0;
            int n = 0;
            for (int s = 0; s < mesh.subMeshCount; s++) n += (int)(mesh.GetIndexCount(s) / 3);
            return n;
        }

        private void RefreshOverlay()
        {
            if (_sceneRoot == null || Snapshot == null) return;
            _currentOverlay = MedievalMapLayers.BuildOverlay(Snapshot, _layer);
            string key = _layer.ToString() + "|" + Snapshot.Turn.ToString(CultureInfo.InvariantCulture) + "|" + Snapshot.Buildings.Count.ToString(CultureInfo.InvariantCulture);
            if (_overlayRenderer == null)
            {
                var go = new GameObject("LayerOverlay");
                go.transform.SetParent(_sceneRoot, false);
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { MedievalMapMeshBuilder.OpaqueMaterialFallback };
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                _overlayRenderer = mr;
                _overlayMesh = new Mesh { name = "LayerOverlayMesh", hideFlags = HideFlags.DontSave };
                mf.sharedMesh = _overlayMesh;
            }
            MedievalMapMeshBuilder.BuildOverlayMesh(Snapshot, _currentOverlay, _overlayMesh, out _overlayMaterials);
            _overlayRenderer.sharedMaterials = _overlayMaterials != null && _overlayMaterials.Length > 0
                ? _overlayMaterials : new[] { MedievalMapMeshBuilder.OpaqueMaterialFallback };
            _overlayRenderer.gameObject.SetActive(_currentOverlay != null && _currentOverlay.Markers.Count > 0);
        }

        private void UpdateLod()
        {
            bool far = _mapCamera.FarLod;
            for (int i = 0; i < _nearRenderers.Count; i++)
            {
                bool visible = i < _districtVisible.Length && _districtVisible[i];
                if (_nearRenderers[i] != null) _nearRenderers[i].gameObject.SetActive(visible && !far);
            }
            for (int i = 0; i < _farRenderers.Count; i++)
            {
                bool visible = i < _districtVisible.Length && _districtVisible[i];
                if (_farRenderers[i] != null) _farRenderers[i].gameObject.SetActive(visible && far);
            }
        }

        // ------------------------------------------------------------------ HUD canvas and controls

        private void BuildUi()
        {
            var canvasGo = new GameObject("MedievalMapHud", typeof(RectTransform));
            canvasGo.layer = DeskStage.HudLayer;
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _camera;
            _canvas.planeDistance = 5f;
            _canvas.pixelPerfect = false;
            _scaler = canvasGo.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            _scaler.scaleFactor = UiMetrics.Scale;
            _scaler.referencePixelsPerUnit = 100f;
            canvasGo.AddComponent<GraphicRaycaster>();
            _safe = UiFactory.Rect("Safe", canvasGo.transform);
            UiFactory.Stretch(_safe);

            _topPanel = UiFactory.Paper("MapTopPanel", _safe, 12f, 6f);
            _titleText = UiFactory.Text("MapTitle", _topPanel.Content, UiFonts.SerifBold, 16f, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0.05f);
            _titleText.textWrappingMode = TextWrappingModes.NoWrap;
            _titleText.overflowMode = TextOverflowModes.Ellipsis;
            _legendText = UiFactory.Text("MapLegend", _topPanel.Content, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft, TextAlignmentOptions.TopLeft);
            _legendText.textWrappingMode = TextWrappingModes.Normal;
            _allTexts.Add(_titleText);
            _allTexts.Add(_legendText);

            for (int i = 0; i < MedievalMapLayout.DistrictIds.Length; i++)
            {
                string id = MedievalMapLayout.DistrictIds[i];
                var label = UiFactory.Text("DistrictLabel_" + id, _safe, UiFonts.SerifBold, 14f, UiTheme.Ink, TextAlignmentOptions.Center);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Overflow;
                _districtLabels[i] = label;
                _allTexts.Add(label);
            }

            _bottomPanel = UiFactory.Paper("MapBottomPanel", _safe, 10f, 6f);
            _cityButton = UiFactory.Button("CityButton", _bottomPanel.Content, "", UiFonts.SansMedium, 13f, UiTheme.Ink, UiTheme.WithAlpha(UiTheme.Paper, 0.55f), OnCityClicked, out _cityButtonText);
            _allButtons.Add(_cityButton);
            _allTexts.Add(_cityButtonText);
            for (int i = 0; i < MedievalMapLayout.DistrictIds.Length; i++)
            {
                string id = MedievalMapLayout.DistrictIds[i];
                _districtButtonControls[i] = UiFactory.Button("DistrictButton_" + id, _bottomPanel.Content, "", UiFonts.SansMedium, 13f, UiTheme.Ink,
                    UiTheme.WithAlpha(UiTheme.Paper, 0.55f), () => OnDistrictClicked(id), out _districtButtons[i]);
                _allButtons.Add(_districtButtonControls[i]);
                _allTexts.Add(_districtButtons[i]);
            }
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                _cameraButtons[i] = UiFactory.Button("CameraButton_" + i, _bottomPanel.Content, "", UiFonts.SansMedium, 13f, UiTheme.Ink,
                    UiTheme.WithAlpha(UiTheme.Paper, 0.55f), () => OnCameraControl(idx), out _cameraButtonTexts[i]);
                _allButtons.Add(_cameraButtons[i]);
                _allTexts.Add(_cameraButtonTexts[i]);
            }
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                _layerButtons[i] = UiFactory.Button("LayerButton_" + i, _bottomPanel.Content, "", UiFonts.SansMedium, 13f, UiTheme.Ink,
                    UiTheme.WithAlpha(UiTheme.Paper, 0.55f), () => SetLayer((MedievalMapLayer)idx), out _layerButtonTexts[i]);
                _allButtons.Add(_layerButtons[i]);
                _allTexts.Add(_layerButtonTexts[i]);
            }
        }

        private void OnCityClicked()
        {
            ShowCity();
        }

        private void OnDistrictClicked(string id)
        {
            SelectDistrict(id);
        }

        private void OnCameraControl(int index)
        {
            if (index == 0) Zoom(-12f);
            else if (index == 1) Zoom(12f);
            else if (index == 2) Rotate(-8f, 0f);
            else Rotate(8f, 0f);
        }

        private void ApplyTexts()
        {
            _locale = UiSettings.Locale;
            _titleText.text = Loc("medieval.title", UiSettings.Japanese ? "中世都市地図" : "Medieval City Map");
            string layerName = Loc(LayerKeys[(int)_layer], LayerFallbacks[(int)_layer]);
            _legendText.text = layerName;
            if (_currentOverlay != null && !string.IsNullOrEmpty(_currentOverlay.LegendKey) && UiStrings.Has(_currentOverlay.LegendKey))
            {
                object[] args = new object[_currentOverlay.LegendArgs.Count];
                for (int i = 0; i < args.Length; i++) args[i] = _currentOverlay.LegendArgs[i];
                _legendText.text = UiStrings.T(_currentOverlay.LegendKey, args);
            }
            for (int i = 0; i < 5; i++)
            {
                _layerButtonTexts[i].text = Loc(LayerKeys[i], LayerFallbacks[i]);
            }
            _cityButtonText.text = Loc("medieval.view.city", UiSettings.Japanese ? "全市" : "City");
            for (int i = 0; i < MedievalMapLayout.DistrictIds.Length; i++)
            {
                string id = MedievalMapLayout.DistrictIds[i];
                _districtButtons[i].text = DistrictDisplayName(id);
                _districtLabels[i].text = DistrictDisplayName(id);
            }
            _cameraButtonTexts[0].text = Loc("medieval.camera.zoom_in", UiSettings.Japanese ? "拡大" : "Zoom in");
            _cameraButtonTexts[1].text = Loc("medieval.camera.zoom_out", UiSettings.Japanese ? "縮小" : "Zoom out");
            _cameraButtonTexts[2].text = Loc("medieval.camera.rotate_left", UiSettings.Japanese ? "左回転" : "Rotate left");
            _cameraButtonTexts[3].text = Loc("medieval.camera.rotate_right", UiSettings.Japanese ? "右回転" : "Rotate right");
            float scale = UiSettings.TextScale;
            if (!Mathf.Approximately(_appliedTextScale, scale))
            {
                _appliedTextScale = scale;
                ScaledText.ApplyAll(scale);
            }
        }

        private static float PreferredWidth(TMP_Text text, string value)
        {
            if (text == null) return 60f;
            Vector2 v = text.GetPreferredValues(value, 0f, 0f);
            return v.x > 0f ? v.x : value.Length * text.fontSize * 0.8f;
        }

        private static float PreferredHeight(TMP_Text text, string value, float width)
        {
            if (text == null) return 16f;
            Vector2 v = text.GetPreferredValues(value, width, 0f);
            return v.y > 0f ? v.y : text.fontSize * 1.3f;
        }

        private void LayoutUi()
        {
            if (_safe == null) return;
            float scale = UiMetrics.Scale;
            _scaler.scaleFactor = scale;
            float cw = UiMetrics.ScreenWidth / scale;
            float ch = UiMetrics.ScreenHeight / scale;
            float margin = 12f;
            float padX = 10f, padY = 6f;
            float panelW = cw - margin * 2f;

            // top panel height follows the title and legend at the current text scale/locale
            float contentW = panelW - padX * 2f;
            float titleH = PreferredHeight(_titleText, _titleText.text, contentW);
            float legendH = PreferredHeight(_legendText, _legendText.text, contentW);
            float topH = padY * 2f + titleH + 2f + legendH;
            UiFactory.Place(_topPanel.Root, margin, 8f, panelW, topH);
            _topPanel.Root.gameObject.SetActive(true);
            UiFactory.Place(_titleText.rectTransform, 0f, 0f, contentW, titleH);
            UiFactory.Place(_legendText.rectTransform, 0f, titleH + 2f, contentW, legendH);
            _topRect = new MedievalMapScreenRect { Id = "topPanel", X = margin, Y = 8f, Width = panelW, Height = topH };
            _titleRect = new MedievalMapScreenRect { Id = "text:MapTitle", Text = _titleText.text, X = margin + padX, Y = 8f + padY, Width = contentW, Height = titleH };
            _legendRect = new MedievalMapScreenRect { Id = "text:MapLegend", Text = _legendText.text, X = margin + padX, Y = 8f + padY + titleH + 2f, Width = contentW, Height = legendH };

            // bottom panel: two rows of 48-unit touch controls
            float rowH = 48f, gap = 4f;
            float bottomPad = 6f;
            float bottomH = bottomPad * 2f + rowH * 2f + gap;
            float bottomY = ch - 8f - bottomH;
            _mapAreaRect = new MedievalMapScreenRect { Id = "mapArea", X = margin, Y = 8f + topH + 6f, Width = panelW, Height = Mathf.Max(1f, ch - (8f + topH + 6f) - (bottomH + 8f + 6f)) };
            UiFactory.Place(_bottomPanel.Root, margin, bottomY, panelW, bottomH);
            _bottomPanel.Root.gameObject.SetActive(true);
            _bottomRect = new MedievalMapScreenRect { Id = "bottomPanel", X = margin, Y = bottomY, Width = panelW, Height = bottomH };
            float contentLeft = margin + padX;
            float contentTop = bottomY + bottomPad;
            float bContentW = panelW - 20f;
            float row1W = bContentW;
            float row2W = bContentW;

            // row 1: camera controls and the five information layers
            float[] widths = new float[9];
            float sumW = 0f;
            for (int i = 0; i < 4; i++)
            {
                widths[i] = Mathf.Max(48f, PreferredWidth(_cameraButtonTexts[i], _cameraButtonTexts[i].text) + 18f);
                sumW += widths[i];
            }
            for (int i = 0; i < 5; i++)
            {
                widths[4 + i] = Mathf.Max(48f, PreferredWidth(_layerButtonTexts[i], _layerButtonTexts[i].text) + 18f);
                sumW += widths[4 + i];
            }
            sumW += gap * 8f;
            if (sumW > row1W)
            {
                float avail = row1W - gap * 8f;
                float oldSum = sumW - gap * 8f;
                for (int i = 0; i < 9; i++) widths[i] = avail * (widths[i] / oldSum);
            }
            float x = 0f;
            for (int i = 0; i < 4; i++)
            {
                UiFactory.Place(_cameraButtons[i].GetComponent<RectTransform>(), x, 0f, widths[i], rowH);
                _buttonRects[9 + i] = new MedievalMapScreenRect { Id = "button:" + _cameraButtons[i].gameObject.name, X = contentLeft + x, Y = contentTop, Width = widths[i], Height = rowH };
                x += widths[i] + gap;
            }
            for (int i = 0; i < 5; i++)
            {
                UiFactory.Place(_layerButtons[i].GetComponent<RectTransform>(), x, 0f, widths[4 + i], rowH);
                _buttonRects[13 + i] = new MedievalMapScreenRect { Id = "button:" + _layerButtons[i].gameObject.name, X = contentLeft + x, Y = contentTop, Width = widths[4 + i], Height = rowH };
                x += widths[4 + i] + gap;
            }

            // row 2: city + 8 districts
            float[] dWidths = new float[9];
            string[] dTexts = new string[9];
            dTexts[0] = _cityButtonText.text;
            for (int i = 0; i < 8; i++) dTexts[i + 1] = _districtButtons[i].text;
            float total = 0f;
            for (int i = 0; i < 9; i++)
            {
                TMP_Text t = i == 0 ? _cityButtonText : _districtButtons[i - 1];
                dWidths[i] = Mathf.Max(48f, PreferredWidth(t, dTexts[i]) + 14f);
                total += dWidths[i];
            }
            total += gap * 8f;
            if (total > row2W)
            {
                float avail = row2W - gap * 8f;
                for (int i = 0; i < 9; i++) dWidths[i] = avail * (dWidths[i] / (total - gap * 8f));
            }
            x = 0f;
            float row2Y = rowH + gap;
            UiFactory.Place(_cityButton.GetComponent<RectTransform>(), x, row2Y, dWidths[0], rowH);
            _buttonRects[0] = new MedievalMapScreenRect { Id = "button:CityButton", X = contentLeft + x, Y = contentTop + row2Y, Width = dWidths[0], Height = rowH };
            x += dWidths[0] + gap;
            for (int i = 0; i < 8; i++)
            {
                UiFactory.Place(_districtButtonControls[i].GetComponent<RectTransform>(), x, row2Y, dWidths[i + 1], rowH);
                _buttonRects[1 + i] = new MedievalMapScreenRect { Id = "button:" + _districtButtonControls[i].gameObject.name, X = contentLeft + x, Y = contentTop + row2Y, Width = dWidths[i + 1], Height = rowH };
                x += dWidths[i + 1] + gap;
            }
            UpdateButtonHighlight();
            Canvas.ForceUpdateCanvases();
            UpdateDistrictLabels();
        }

        private void UpdateButtonHighlight()
        {
            for (int i = 0; i < MedievalMapLayout.DistrictIds.Length; i++)
            {
                bool on = string.Equals(_mapCamera.SelectedDistrictId, MedievalMapLayout.DistrictIds[i], StringComparison.Ordinal);
                Color c = on ? UiTheme.Paper : UiTheme.WithAlpha(UiTheme.Paper, 0.55f);
                if (_districtButtonControls[i].targetGraphic != null) _districtButtonControls[i].targetGraphic.color = c;
            }
            if (_cityButton != null && _cityButton.targetGraphic != null)
            {
                _cityButton.targetGraphic.color = !_mapCamera.IsDistrictView ? UiTheme.Paper : UiTheme.WithAlpha(UiTheme.Paper, 0.55f);
            }
            for (int i = 0; i < _layerButtons.Length; i++)
            {
                if (_layerButtons[i] != null && _layerButtons[i].targetGraphic != null)
                {
                    _layerButtons[i].targetGraphic.color = (int)_layer == i ? UiTheme.Paper : UiTheme.WithAlpha(UiTheme.Paper, 0.55f);
                }
            }
        }

        public float CanvasWidth { get { return UiMetrics.ScreenWidth / Mathf.Max(1f, UiMetrics.Scale); } }
        public float CanvasHeight { get { return UiMetrics.ScreenHeight / Mathf.Max(1f, UiMetrics.Scale); } }

        public MedievalMapScreenRect MapAreaRect { get { return _mapAreaRect; } }
        public MedievalMapScreenRect TopPanelRect { get { return _topRect; } }
        public MedievalMapScreenRect BottomPanelRect { get { return _bottomRect; } }

        private static float FontHeight(TMP_Text t)
        {
            return t.fontSize * 1.35f;
        }

        private void UpdateDistrictLabels()
        {
            if (_camera == null || _districtLabels[0] == null) return;
            MedievalMapScreenRect map = MapAreaRect;
            bool districtView = _mapCamera.IsDistrictView;
            for (int i = 0; i < _districtLabels.Length; i++)
            {
                string id = MedievalMapLayout.DistrictIds[i];
                TextMeshProUGUI label = _districtLabels[i];
                bool active = !districtView || string.Equals(_mapCamera.SelectedDistrictId, id, StringComparison.Ordinal);
                label.gameObject.SetActive(active);
                string baseName = DistrictDisplayName(id);
                if (_layer == MedievalMapLayer.LandValue && Snapshot != null)
                {
                    for (int di = 0; di < Snapshot.Districts.Count; di++)
                    {
                        if (string.Equals(Snapshot.Districts[di].Id, id, StringComparison.Ordinal))
                        {
                            baseName = baseName + " " + Snapshot.Districts[di].LandValue.ToString(CultureInfo.InvariantCulture);
                            break;
                        }
                    }
                }
                label.text = baseName;
                if (!active) continue;
                float wx, wz;
                MedievalMapLayout.DistrictCenter(id, out wx, out wz);
                Vector3 world = new Vector3(wx, MedievalMapLayout.DistrictBounds(id).MaxZ + 4f, wz);
                Vector3 vp = _camera.WorldToViewportPoint(world);
                float px = vp.x * CanvasWidth;
                float py = (1f - vp.y) * CanvasHeight;
                float prefW = PreferredWidth(label, label.text) + 12f;
                float prefH = Mathf.Max(FontHeight(label) + 4f, PreferredHeight(label, label.text, 500f) + 4f);
                float x = Mathf.Clamp(px - prefW * 0.5f, map.X + 2f, Mathf.Max(map.X + 2f, map.X + map.Width - prefW - 2f));
                float y = Mathf.Clamp(py - prefH * 0.5f, map.Y + 2f, Mathf.Max(map.Y + 2f, map.Y + map.Height - prefH - 2f));
                RectTransform rt = label.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(x, -y);
                rt.sizeDelta = new Vector2(prefW, prefH);
                _labelActive[i] = true;
                _labelRects[i] = new MedievalMapScreenRect { Id = "label:" + id, Text = label.text, X = x, Y = y, Width = prefW, Height = prefH };
            }
            for (int i = 0; i < _districtLabels.Length; i++)
            {
                string id = MedievalMapLayout.DistrictIds[i];
                bool active = !districtView || string.Equals(_mapCamera.SelectedDistrictId, id, StringComparison.Ordinal);
                if (!active)
                {
                    _labelActive[i] = false;
                    _labelRects[i] = new MedievalMapScreenRect { Id = "label:" + id };
                }
            }
        }

        public List<string> GetVisibleDistrictLabelIds()
        {
            var list = new List<string>();
            if (_districtLabels[0] == null) return list;
            for (int i = 0; i < _districtLabels.Length; i++)
            {
                if (_districtLabels[i] != null && _districtLabels[i].gameObject.activeSelf) list.Add(MedievalMapLayout.DistrictIds[i]);
            }
            return list;
        }

        private MedievalMapScreenRect RectOf(RectTransform rt, string id, string text)
        {
            var rect = new MedievalMapScreenRect { Id = id, Text = text };
            float cw = CanvasWidth, ch = CanvasHeight;
            if (_camera != null)
            {
                Vector3[] corners = new Vector3[4];
                rt.GetWorldCorners(corners);
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                bool any = false;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 vp = _camera.WorldToViewportPoint(corners[i]);
                    float x = vp.x * cw;
                    float y = (1f - vp.y) * ch;
                    if (!any) { minX = maxX = x; minY = maxY = y; any = true; }
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                }
                if (any)
                {
                    rect.X = minX; rect.Y = minY; rect.Width = maxX - minX; rect.Height = maxY - minY;
                    return rect;
                }
            }
            Vector2 pos = rt.anchoredPosition;
            rect.X = -pos.x; rect.Y = pos.y; rect.Width = rt.rect.width; rect.Height = rt.rect.height;
            return rect;
        }

        public List<MedievalMapScreenRect> GetVisibleDistrictLabelRects()
        {
            var list = new List<MedievalMapScreenRect>();
            for (int i = 0; i < _districtLabels.Length; i++)
            {
                if (_labelActive[i] && _districtLabels[i] != null && _districtLabels[i].gameObject.activeSelf)
                    list.Add(_labelRects[i]);
            }
            return list;
        }

        public List<MedievalMapScreenRect> GetVisibleTextRects()
        {
            var list = new List<MedievalMapScreenRect>();
            if (_topRect.Width > 0f && !string.IsNullOrEmpty(_titleText.text)) list.Add(_titleRect);
            if (_topRect.Width > 0f && !string.IsNullOrEmpty(_legendText.text)) list.Add(_legendRect);
            for (int i = 0; i < _districtLabels.Length; i++)
            {
                if (_labelActive[i] && _districtLabels[i] != null && _districtLabels[i].gameObject.activeSelf) list.Add(_labelRects[i]);
            }
            for (int i = 0; i < _allTexts.Count; i++)
            {
                TextMeshProUGUI t = _allTexts[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (ReferenceEquals(t, _titleText) || ReferenceEquals(t, _legendText)) continue;
                if (Array.IndexOf(_districtLabels, t) >= 0) continue;
                if (string.IsNullOrEmpty(t.text)) continue;
                int bi = -1;
                for (int b = 0; b < _allButtons.Count; b++)
                {
                    if (_allButtons[b] != null && _allButtons[b].gameObject.activeInHierarchy && IsChildOf(t.transform, _allButtons[b].transform)) { bi = b; break; }
                }
                if (bi >= 0)
                {
                    MedievalMapScreenRect br = _buttonRects[bi];
                    list.Add(new MedievalMapScreenRect { Id = "text:" + t.gameObject.name, Text = t.text, X = br.X + 4f, Y = br.Y + 4f, Width = Mathf.Max(1f, br.Width - 8f), Height = Mathf.Max(1f, br.Height - 8f) });
                }
            }
            return list;
        }

        private static bool IsChildOf(Transform child, Transform parent)
        {
            Transform t = child;
            while (t != null)
            {
                if (ReferenceEquals(t, parent)) return true;
                t = t.parent;
            }
            return false;
        }

        public List<MedievalMapScreenRect> GetControlRects()
        {
            var list = new List<MedievalMapScreenRect>();
            for (int i = 0; i < _allButtons.Count; i++)
            {
                Button b = _allButtons[i];
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                list.Add(_buttonRects[i]);
            }
            return list;
        }

        /// <summary>Checks that visible text fits its laid-out box at the current text scale and locale.</summary>
        public List<string> GetTextFitIssues()
        {
            var issues = new List<string>();
            CheckTextFit(_titleText, _titleRect, false, "title", issues);
            CheckTextFit(_legendText, _legendRect, true, "legend", issues);
            for (int i = 0; i < _districtLabels.Length; i++)
            {
                if (_labelActive[i] && _districtLabels[i] != null && _districtLabels[i].gameObject.activeSelf)
                    CheckTextFit(_districtLabels[i], _labelRects[i], false, "label:" + MedievalMapLayout.DistrictIds[i], issues);
            }
            for (int i = 0; i < _allButtons.Count; i++)
            {
                Button b = _allButtons[i];
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                TextMeshProUGUI t = b.GetComponentInChildren<TextMeshProUGUI>();
                if (t != null)
                {
                    MedievalMapScreenRect r = _buttonRects[i];
                    CheckTextFit(t, new MedievalMapScreenRect { Id = r.Id, X = r.X + 4f, Y = r.Y + 4f, Width = Mathf.Max(1f, r.Width - 8f), Height = Mathf.Max(1f, r.Height - 8f) }, false, "buttontext:" + b.gameObject.name, issues);
                }
            }
            return issues;
        }

        private static void CheckTextFit(TextMeshProUGUI text, MedievalMapScreenRect rect, bool wrap, string id, List<string> issues)
        {
            if (text == null || string.IsNullOrEmpty(text.text)) return;
            Vector2 pref = text.GetPreferredValues(text.text, wrap ? rect.Width : 0f, 0f);
            if (pref.x > rect.Width + 0.5f) issues.Add(id + " width " + pref.x.ToString("0.0", CultureInfo.InvariantCulture) + " > " + rect.Width.ToString("0.0", CultureInfo.InvariantCulture));
            if (pref.y > rect.Height + 0.5f) issues.Add(id + " height " + pref.y.ToString("0.0", CultureInfo.InvariantCulture) + " > " + rect.Height.ToString("0.0", CultureInfo.InvariantCulture));
        }

        private static void CountTransforms(Transform t, ref int total)
        {
            total++;
            for (int i = 0; i < t.childCount; i++) CountTransforms(t.GetChild(i), ref total);
        }

        public MedievalMapViewStats GetStats()
        {
            var stats = new MedievalMapViewStats();
            int totalGo = 0;
            int buildingGo = 0;
            CountTransforms(transform, ref totalGo);
            for (int i = 0; i < _renderers.Count; i++)
            {
                if (_renderers[i] == null) continue;
                if (_renderers[i].gameObject.activeInHierarchy) stats.ActiveRendererCount++;
                if (_renderers[i].name.StartsWith("Building_", StringComparison.Ordinal)) buildingGo++;
            }
            stats.TotalGameObjects = totalGo;
            stats.BuildingGameObjects = buildingGo + BuildingGameObjectsCreated;
            stats.RendererCount = _renderers.Count;
            stats.NearDistrictMeshes = _nearRenderers.Count;
            stats.FarDistrictMeshes = _farRenderers.Count;
            stats.TotalVertices = _meshSet != null ? _meshSet.TotalVertices : 0;
            stats.TotalTriangles = _totalTriangles;
            stats.NearTriangles = _meshSet != null ? _meshSet.TotalNearTriangles : 0;
            stats.FarTriangles = _meshSet != null ? _meshSet.TotalFarTriangles : 0;
            stats.BuildingCount = _meshSet != null ? _meshSet.TotalBuildings : 0;
            return stats;
        }
    }
}
