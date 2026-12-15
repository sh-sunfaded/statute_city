using StatuteCity.Bridge;
using StatuteCity.Core;
using UnityEngine;

namespace StatuteCity.Game
{
    /// <summary>
    /// Minimal camera-rendered view for screenshot checks: three zone tiles (brightness follows the indicator)
    /// and sixteen weight bars (green positive, red negative). Uses meshes and TextMesh instead of OnGUI so that
    /// Camera.Render captures it. Labels are ASCII because the built-in font has no Japanese glyphs.
    /// Reads the session only on the main thread, and only when its revision changes.
    /// </summary>
    public sealed class CityView : MonoBehaviour
    {
        private BridgeSession _session;
        private int _drawnRevision = -1;
        private long[] _baseIndicators;
        private Material _material;
        private Font _font;
        private readonly Transform[] _bars = new Transform[Constants.AxisCount];
        private readonly Renderer[] _barRenderers = new Renderer[Constants.AxisCount];
        private readonly Renderer[] _zones = new Renderer[Constants.ZoneCount];
        private readonly TextMesh[] _zoneLabels = new TextMesh[Constants.ZoneCount];
        private TextMesh _status;

        public Camera Camera { get; private set; }

        public void Bind(BridgeSession session)
        {
            _session = session;
            _drawnRevision = -1;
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
            Camera.orthographicSize = 5.4f;
            Camera.transform.position = new Vector3(0f, 0f, -10f);
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.08f, 0.09f, 0.12f);

            // Sprites/Default is in the always-included shader list of the built-in render pipeline.
            _material = new Material(Shader.Find("Sprites/Default"));
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            for (int z = 0; z < Constants.ZoneCount; z++)
            {
                var q = Quad("Zone" + z, new Vector3(-6f + z * 3.2f, 2.3f, 0f), new Vector3(2.8f, 2.8f, 1f));
                _zones[z] = q.GetComponent<Renderer>();
                _zoneLabels[z] = Label(new Vector3(-6f + z * 3.2f, 0.5f, 0f), 0.12f);
            }
            for (int a = 0; a < Constants.AxisCount; a++)
            {
                float x = -7.2f + a * 0.96f;
                var bar = Quad("Axis" + a, new Vector3(x, -3f, 0f), new Vector3(0.7f, 0.01f, 1f));
                _bars[a] = bar.transform;
                _barRenderers[a] = bar.GetComponent<Renderer>();
                Label(new Vector3(x, -4.9f, 0f), 0.08f).text = (a + 1).ToString();
            }
            _status = Label(new Vector3(4.2f, 3.5f, 0f), 0.1f);
            _status.anchor = TextAnchor.UpperLeft;
        }

        private void Update()
        {
            if (_session == null || _session.Revision == _drawnRevision) return;
            _drawnRevision = _session.Revision;
            GameState s = _session.State;
            if (_baseIndicators == null || s.Turn == Constants.FirstTurn)
            {
                _baseIndicators = new long[s.Zones.Length];
                for (int z = 0; z < s.Zones.Length; z++) _baseIndicators[z] = s.Zones[z].Indicator;
            }
            for (int z = 0; z < s.Zones.Length; z++)
            {
                float ratio = _baseIndicators[z] <= 0 ? 0f : (float)s.Zones[z].Indicator / _baseIndicators[z];
                float v = Mathf.Clamp01(0.25f + 0.5f * ratio);
                _zones[z].material.color = new Color(v * 0.6f, v * 0.75f, v);
                _zoneLabels[z].text = s.Zones[z].Role + "\n" + s.Zones[z].Indicator;
            }
            for (int a = 0; a < Constants.AxisCount; a++)
            {
                float h = s.W[a] / 1000f * 2.5f; // presentation only: floats never flow back into the core
                _bars[a].localScale = new Vector3(0.7f, Mathf.Max(0.01f, Mathf.Abs(h)), 1f);
                _bars[a].localPosition = new Vector3(_bars[a].localPosition.x, -3f + h / 2f, 0f);
                _barRenderers[a].material.color = s.W[a] >= 0 ? new Color(0.3f, 0.8f, 0.4f) : new Color(0.9f, 0.3f, 0.3f);
            }
            _status.text = "seed " + s.Seed + "\nturn " + s.Turn + "\nstatutes " + s.ValidStatuteCount() + "/" + s.Statutes.Count +
                           "\nloopholes " + s.LoopholeCount + (s.RunEnded ? "\nENDED: ending " + s.EndingId : "");
        }

        private GameObject Quad(string name, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().material = _material;
            return go;
        }

        private TextMesh Label(Vector3 pos, float size)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var t = go.AddComponent<TextMesh>();
            t.font = _font;
            t.GetComponent<MeshRenderer>().sharedMaterial = _font.material;
            t.fontSize = 48;
            t.characterSize = size;
            t.anchor = TextAnchor.MiddleCenter;
            t.color = Color.white;
            return t;
        }
    }
}
