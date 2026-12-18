using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// The desk camera's image effect (Resources/Ui/Shaders/DeskLens.shader): depth of field ("奥行きのぼかし", UI spec §11 D6)
    /// and the warm pool of a desk lamp. Built-in render pipeline, OnRenderImage, so Camera.Render (the bridge's /screenshot)
    /// shows it too. The papers stay sharp: the sharp range covers the paper canvas from its nearest to its farthest edge and
    /// only the desk beyond it blurs. Without the shader (it failed to load) the image passes through unchanged.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class DeskLens : MonoBehaviour
    {
        /// <summary>Height of the desk plane (world y).</summary>
        public float PlaneY;
        /// <summary>View depths of the nearest and farthest point of the papers: no blur in between.</summary>
        public float FocusNear = 1f, FocusFar = 2f;
        /// <summary>View depth over which the blur ramps up beyond the sharp range.</summary>
        public float FocusRamp = 1f;
        /// <summary>Lamp position on the desk (x, z) and the radius of its pool (world units).</summary>
        public Vector2 LampXZ;
        public float LampRadius = 10f;

        private static readonly Color LampColor = new Color(0.30f, 0.22f, 0.12f);   // warm (2700 K-ish) light added in the pool
        private static readonly Color Ambient = new Color(0.80f, 0.79f, 0.78f);     // the rest of the room
        private static readonly Vector3[] Corners = new Vector3[4];

        private Camera _camera;
        private Material _material;
        private bool _missing;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private Material Material
        {
            get
            {
                if (_material != null || _missing) return _material;
                Shader shader = Shader.Find("Hidden/StatuteCity/DeskLens");
                if (shader == null || !shader.isSupported)
                {
                    _missing = true;
                    Debug.LogWarning("[StatuteCity] DeskLens shader unavailable: no depth of field or lamp light");
                    return null;
                }
                _material = new Material(shader) { hideFlags = HideFlags.DontSave };
                return _material;
            }
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            Material m = Material;
            if (m == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            // view rays through the corners at a view depth of 1 (bottom-left, top-left, top-right, bottom-right)
            _camera.CalculateFrustumCorners(new Rect(0f, 0f, 1f, 1f), 1f, Camera.MonoOrStereoscopicEye.Mono, Corners);
            Vector3 bl = _camera.transform.TransformVector(Corners[0]);
            Vector3 tl = _camera.transform.TransformVector(Corners[1]);
            Vector3 br = _camera.transform.TransformVector(Corners[3]);
            Vector3 pos = _camera.transform.position;
            m.SetVector("_CamPos", new Vector4(pos.x, pos.y, pos.z, PlaneY));
            m.SetVector("_RayBL", bl);
            m.SetVector("_RayRight", br - bl);
            m.SetVector("_RayUp", tl - bl);
            m.SetVector("_LampPos", new Vector4(LampXZ.x, 0f, LampXZ.y, LampRadius));
            m.SetColor("_LampColor", UiSettings.LowQuality ? Color.black : LampColor);
            m.SetColor("_Ambient", UiSettings.LowQuality ? Color.white : Ambient);

            bool dof = UiSettings.DepthOfFieldActive;
            m.SetVector("_Focus", new Vector4(FocusNear, FocusFar, 1f / Mathf.Max(1e-4f, FocusRamp), dof ? 1f : 0f));
            if (!dof)
            {
                m.SetTexture("_BlurTex", Texture2D.blackTexture);
                Graphics.Blit(source, destination, m, 3);
                return;
            }

            int w = Mathf.Max(1, source.width / 2), h = Mathf.Max(1, source.height / 2);
            RenderTexture half = RenderTexture.GetTemporary(w, h, 0, source.format);
            RenderTexture tmp = RenderTexture.GetTemporary(w, h, 0, source.format);
            half.filterMode = FilterMode.Bilinear;
            tmp.filterMode = FilterMode.Bilinear;
            Graphics.Blit(source, half, m, 0);
            // two rounds of a 9-tap Gaussian at half size: a soft lens blur on the desk beyond the papers
            for (int round = 0; round < 2; round++)
            {
                float step = 2f + 2f * round;   // 2 then 4 texels at half size: clearly soft on the far desk
                m.SetVector("_BlurStep", new Vector4(step / w, 0f, 0f, 0f));
                Graphics.Blit(half, tmp, m, 1);
                m.SetVector("_BlurStep", new Vector4(0f, step / h, 0f, 0f));
                Graphics.Blit(tmp, half, m, 2);
            }
            m.SetTexture("_BlurTex", half);
            Graphics.Blit(source, destination, m, 3);
            RenderTexture.ReleaseTemporary(tmp);
            RenderTexture.ReleaseTemporary(half);
        }
    }
}
