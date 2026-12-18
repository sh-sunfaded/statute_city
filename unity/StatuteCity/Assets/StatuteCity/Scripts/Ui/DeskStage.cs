using UnityEngine;
using UnityEngine.UI;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// The 3D desk (UI spec §11 D6): the wooden desk lies on the world's XZ plane, the papers are a world-space uGUI canvas
    /// lying on it, and a perspective camera looks down at it from above and in front. A second, orthographic camera draws the
    /// header, the HUD and the overlays (toast, skip, modal) flat on top, so they stay sharp and in the safe area.
    ///
    /// Fit: the paper canvas is as wide as the band below the header (in canvas units = dp), and the camera is placed so that
    /// the canvas' near edge spans the band exactly (near text keeps its size) and its far edge reaches the header. The canvas
    /// is then made as tall as the band can show through the camera's tilt.
    /// </summary>
    public sealed class DeskStage
    {
        /// <summary>World metres per canvas unit (1 dp = 1 cm on the desk).</summary>
        public const float WorldPerUnit = 0.01f;

        /// <summary>Layer of the desk and the papers (Default); the HUD uses the UI layer.</summary>
        public const int DeskLayer = 0;
        public const int HudLayer = 5;

        public Camera DeskCamera { get; private set; }
        public Camera HudCamera { get; private set; }
        public Canvas PaperCanvas { get; private set; }

        /// <summary>The paper canvas' root: the desk layout places the papers in it (canvas units, size set by Fit).</summary>
        public RectTransform Papers { get; private set; }

        /// <summary>
        /// Root of the 3D things standing on the desk plane (the terrain model, D13). It has no rotation, its local
        /// coordinates are desk canvas units (x right, y up, z away) and its scale is world metres per canvas unit.
        /// </summary>
        public Transform ModelRoot { get; private set; }

        private readonly DeskLens _lens;
        private readonly RawImage _wood;
        private readonly Image _deskColour;
        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private float _unitsToWorld = WorldPerUnit;
        private Vector2 _drift;
        private float _liftTarget, _lift;   // camera slide along its up axis (world metres) that lifts the desk over the keyboard

        public DeskStage(Transform parent, Camera deskCamera)
        {
            DeskCamera = deskCamera;
            DeskCamera.orthographic = false;
            DeskCamera.clearFlags = CameraClearFlags.SolidColor;
            DeskCamera.backgroundColor = UiTheme.Desk;
            DeskCamera.rect = new Rect(0f, 0f, 1f, 1f);
            DeskCamera.cullingMask = 1 << DeskLayer;
            DeskCamera.nearClipPlane = 0.05f;
            DeskCamera.farClipPlane = 200f;
            DeskCamera.depth = 0f;
            _lens = DeskCamera.gameObject.AddComponent<DeskLens>();
            if (Object.FindAnyObjectByType<AudioListener>() == null) DeskCamera.gameObject.AddComponent<AudioListener>();
            DeskSounds.Attach(DeskCamera.gameObject);

            var hud = new GameObject("HudCamera");
            hud.transform.SetParent(parent, false);
            HudCamera = hud.AddComponent<Camera>();
            HudCamera.orthographic = true;
            HudCamera.clearFlags = CameraClearFlags.Depth;
            HudCamera.cullingMask = 1 << HudLayer;
            HudCamera.depth = 1f;
            HudCamera.nearClipPlane = 0.1f;
            HudCamera.farClipPlane = 20f;
            HudCamera.transform.position = new Vector3(0f, -1000f, -10f);   // far from the desk; it sees only its canvas

            var go = new GameObject("PaperCanvas", typeof(RectTransform));
            go.layer = DeskLayer;
            go.transform.SetParent(parent, false);
            PaperCanvas = go.AddComponent<Canvas>();
            PaperCanvas.renderMode = RenderMode.WorldSpace;
            PaperCanvas.worldCamera = DeskCamera;
            go.AddComponent<GraphicRaycaster>();
            Papers = (RectTransform)go.transform;
            Papers.pivot = new Vector2(0.5f, 0.5f);
            Papers.position = Vector3.zero;
            Papers.rotation = Quaternion.Euler(90f, 0f, 0f);   // lying face up: canvas +Y = world +Z (away), canvas -Z = world up

            var modelGo = new GameObject("DeskModel");
            modelGo.layer = DeskLayer;
            modelGo.transform.SetParent(parent, false);
            modelGo.transform.localPosition = Vector3.zero;
            modelGo.transform.localRotation = Quaternion.identity;
            modelGo.transform.localScale = Vector3.one * WorldPerUnit;
            ModelRoot = modelGo.transform;

            // the desk itself under the papers, far wider than the view; the camera's clear colour is the same brown
            _deskColour = UiFactory.Image("DeskColour", Papers, UiTheme.Desk);
            Centre(_deskColour.rectTransform, 12f);
            _wood = UiFactory.Raw("Wood", Papers, PaperArt.Wood, WoodTint());
            Centre(_wood.rectTransform, 5f);
            _wood.gameObject.AddComponent<TileToSize>().Unit = new Vector2(512f, 512f);
        }

        public void SetLowQuality(bool low)
        {
            _wood.enabled = !low;
        }

        private static void Centre(RectTransform rt, float times)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(1280f * times, 720f * times);
        }

        private static Color WoodTint()
        {
            // the photographed wood is lighter than the desk colour; darken it towards #3B2A1A. The drawn fallback is white
            // with dark streaks, so it takes the desk colour directly.
            bool photo = PaperArt.Wood.name != "WoodDrawn";
            return photo ? new Color(0.46f, 0.36f, 0.28f, 1f) : UiTheme.Desk;
        }

        /// <summary>
        /// Places the camera for a screen of <paramref name="screen"/> pixels so that the paper canvas fills
        /// <paramref name="band"/> (pixels, y up). <paramref name="pxPerUnit"/> is the UI scale (px per dp);
        /// <paramref name="shrink"/> &lt; 1 lays the canvas out wider than the band and scales it down (forced three columns).
        /// Returns the canvas size in canvas units.
        /// </summary>
        public Vector2 Fit(Vector2 screen, Rect band, float pxPerUnit, float shrink)
        {
            Camera cam = DeskCamera;
            cam.fieldOfView = UiSettings.DeskFov;
            cam.aspect = screen.x / Mathf.Max(1f, screen.y);
            float pitch = UiSettings.DeskPitch;
            Quaternion rotation = Quaternion.Euler(90f - pitch, 0f, 0f);
            cam.transform.rotation = rotation;
            var vp = new Rect(band.x / screen.x, band.y / screen.y, band.width / screen.x, band.height / screen.y);

            _unitsToWorld = WorldPerUnit * shrink;
            float w = band.width / pxPerUnit / shrink;
            float h = band.height / pxPerUnit / shrink;
            Vector3 position = cam.transform.position;
            for (int round = 0; round < 10; round++)
            {
                position = FitDistance(cam, w * _unitsToWorld, h * _unitsToWorld, vp);
                Rect bb = Bounds(cam, w * _unitsToWorld, h * _unitsToWorld);
                float sx = bb.width / vp.width, sy = bb.height / vp.height;
                if (Mathf.Abs(sx - sy) < 0.002f) break;
                h *= sx / sy;   // taller when the tilt left room above, shorter when the height bound the fit
            }
            Papers.sizeDelta = new Vector2(w, h);
            Papers.localScale = new Vector3(_unitsToWorld, _unitsToWorld, _unitsToWorld);
            ModelRoot.localPosition = Vector3.zero;
            ModelRoot.localRotation = Quaternion.identity;
            ModelRoot.localScale = new Vector3(_unitsToWorld, _unitsToWorld, _unitsToWorld);
            _basePosition = position;
            _baseRotation = rotation;
            cam.transform.SetPositionAndRotation(position, rotation);

            // the lens: sharp over the papers' depth, blur ramping over the desk beyond; the lamp at the top left
            float near = float.MaxValue, far = 0f;
            Vector3 fwd = rotation * Vector3.forward;
            foreach (Vector3 c in Corners(w * _unitsToWorld, h * _unitsToWorld))
            {
                float d = Vector3.Dot(c - position, fwd);
                near = Mathf.Min(near, d);
                far = Mathf.Max(far, d);
            }
            _lens.PlaneY = 0f;
            // Only the desk beyond the papers' far edge is out of focus: the strip behind the header. It is only a few
            // percent deeper than the papers' far edge at these angles, so the blur ramps up over that strip itself and is
            // full at the top of the screen.
            float top = far;
            Ray topRay = cam.ViewportPointToRay(new Vector3(0.5f, 1f, 0f));
            if (topRay.direction.y < -1e-4f)
            {
                Vector3 hit = topRay.origin + topRay.direction * (-topRay.origin.y / topRay.direction.y);
                top = Vector3.Dot(hit - position, fwd);
            }
            _lens.FocusNear = near * 0.98f;
            _lens.FocusFar = far * 1.002f;
            _lens.FocusRamp = Mathf.Max(1e-4f, (top - _lens.FocusFar) * 0.7f);
            float ww = w * _unitsToWorld, hw = h * _unitsToWorld;
            _lens.LampXZ = new Vector2(-0.30f * ww, 0.55f * hw);
            _lens.LampRadius = 0.85f * ww;
            return new Vector2(w, h);
        }

        /// <summary>Moves the camera (fixed rotation) until the canvas' projection fits the viewport rect and is centred in it.</summary>
        private static Vector3 FitDistance(Camera cam, float ww, float hw, Rect vp)
        {
            Transform t = cam.transform;
            Vector3 fwd = t.forward;
            Vector3 position = -fwd * Mathf.Max(ww, hw) * 2f;
            float tanHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            for (int i = 0; i < 40; i++)
            {
                t.position = position;
                Rect bb = Bounds(cam, ww, hw);
                float s = Mathf.Max(bb.width / vp.width, bb.height / vp.height);
                float depth = Vector3.Dot(-position, fwd);   // view depth of the canvas centre
                position -= fwd * (depth * (s - 1f));
                t.position = position;
                bb = Bounds(cam, ww, hw);
                depth = Vector3.Dot(-position, fwd);
                float viewH = 2f * depth * tanHalf, viewW = viewH * cam.aspect;
                Vector2 delta = vp.center - bb.center;
                position -= t.right * (delta.x * viewW) + t.up * (delta.y * viewH);
                if (Mathf.Abs(s - 1f) < 1e-4f && delta.sqrMagnitude < 1e-9f) break;
            }
            t.position = position;
            return position;
        }

        private static Rect Bounds(Camera cam, float ww, float hw)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (Vector3 c in Corners(ww, hw))
            {
                Vector3 v = cam.WorldToViewportPoint(c);
                x0 = Mathf.Min(x0, v.x);
                y0 = Mathf.Min(y0, v.y);
                x1 = Mathf.Max(x1, v.x);
                y1 = Mathf.Max(y1, v.y);
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        private static Vector3[] Corners(float ww, float hw)
        {
            return new[]
            {
                new Vector3(-ww / 2f, 0f, -hw / 2f), new Vector3(ww / 2f, 0f, -hw / 2f),
                new Vector3(-ww / 2f, 0f, hw / 2f), new Vector3(ww / 2f, 0f, hw / 2f),
            };
        }

        /// <summary>
        /// The faint parallax (UI spec §11 D6): the desk drifts a few units against the pointer and turns a tenth of a degree,
        /// smoothed. Off on phones (UI spec §6), with reduced motion, in batch runs and without a mouse.
        /// </summary>
        /// <summary>
        /// Lifts the desk so that <paramref name="anchor"/> (a world point on the papers) moves up the screen by
        /// <paramref name="pixels"/>; 0 lets it down again. The camera slides along its own up axis (the view does not turn),
        /// so taps, the lamp and the blur stay where the papers are. Eased in Tick, shortened with reduced motion.
        /// </summary>
        public void Lift(float pixels, Vector3 anchor)
        {
            if (pixels <= 0f)
            {
                _liftTarget = 0f;
                return;
            }
            Camera cam = DeskCamera;
            float depth = Mathf.Max(1e-3f, Vector3.Dot(anchor - _basePosition, _baseRotation * Vector3.forward));
            float tanHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _liftTarget = pixels / Mathf.Max(1f, cam.pixelHeight) * 2f * depth * tanHalf;
        }

        /// <summary>Screen y (pixels from the bottom) of a world point as the desk stands without the lift and the parallax.</summary>
        public float BaseScreenY(Vector3 world)
        {
            Camera cam = DeskCamera;
            Vector3 local = Quaternion.Inverse(_baseRotation) * (world - _basePosition);
            if (local.z <= 1e-4f) return 0f;
            float tanHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return (0.5f + local.y / (2f * local.z * tanHalf)) * cam.pixelHeight;
        }

        public bool Lifted
        {
            get { return _liftTarget > 0f || _lift > 1e-5f; }
        }

        public void Tick()
        {
            // the lift eases in about a quarter of a second (a twentieth with reduced motion) and never overshoots
            float rate = UiSettings.ReduceMotion ? 60f : 12f;
            _lift = Mathf.Lerp(_lift, _liftTarget, 1f - Mathf.Exp(-Time.unscaledDeltaTime * rate));
            if (Mathf.Abs(_lift - _liftTarget) < 1e-5f || Application.isBatchMode) _lift = _liftTarget;

            Vector2 target = Vector2.zero;
            bool on = !Application.isBatchMode && !UiSettings.IsMobile && !UiSettings.ReduceMotion && UiSettings.Parallax > 0f && Input.mousePresent && Screen.width > 0;
            if (on)
            {
                Vector3 m = Input.mousePosition;
                target = new Vector2(Mathf.Clamp(m.x / Screen.width * 2f - 1f, -1f, 1f), Mathf.Clamp(m.y / Screen.height * 2f - 1f, -1f, 1f));
            }
            _drift = Vector2.Lerp(_drift, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 3f));
            float units = UiSettings.Parallax * _unitsToWorld;
            Transform t = DeskCamera.transform;
            // a turn of a tenth of a degree: at 0.4°/0.3° the desk moved 20/34 px corner to corner on a 1888x954 view, more than
            // the "few pixels" of §11 D6 (PC play check F4)
            Quaternion turn = Quaternion.AngleAxis(_drift.x * 0.1f, Vector3.up) * Quaternion.AngleAxis(-_drift.y * 0.075f, _baseRotation * Vector3.right);
            Vector3 offset = _baseRotation * new Vector3(_drift.x * units, _drift.y * units - _lift, 0f);
            t.SetPositionAndRotation(_basePosition + offset, turn * _baseRotation);
        }
    }
}
