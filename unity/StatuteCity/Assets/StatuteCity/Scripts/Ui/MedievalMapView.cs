using System.Collections.Generic;
using UnityEngine;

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

    /// <summary>
    /// Root of the independent medieval 3D map (plan B). It takes only a public MedievalMapSnapshot (never a raw
    /// MedievalState), builds merged per-district meshes, and exposes display-only camera and layer operations for the
    /// Editor self-check. It is not registered in BridgeBootstrap or DeskView.
    /// </summary>
    public sealed class MedievalMapView : MonoBehaviour
    {
        private bool _initialized;
        private Camera _camera;
        private Transform _sceneRoot;
        private readonly List<MeshRenderer> _nearRenderers = new List<MeshRenderer>();
        private readonly List<MeshRenderer> _farRenderers = new List<MeshRenderer>();
        private readonly List<MeshRenderer> _renderers = new List<MeshRenderer>();
        private MedievalMapMeshSet _meshSet;
        private int _totalTriangles;
        private int _activeNearTriangles;
        private int _activeFarTriangles;

        public MedievalMapSnapshot Snapshot { get; private set; }
        public Camera Camera { get { return _camera; } }
        public Camera[] Cameras { get { return _camera == null ? new Camera[0] : new[] { _camera }; } }
        public MedievalMapMeshSet MeshSet { get { return _meshSet; } }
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
            ApplyDefaultCityCamera();
        }

        private void ApplyDefaultCityCamera()
        {
            if (_camera == null) return;
            _camera.orthographic = true;
            _camera.orthographicSize = MedievalMapLayout.CityOrthoSize;
            _camera.aspect = (float)UiMetrics.ScreenWidth / Mathf.Max(1f, UiMetrics.ScreenHeight);
            Quaternion rot = Quaternion.Euler(MedievalMapLayout.CityPitchDeg, MedievalMapLayout.CityYawDeg, 0f);
            _camera.transform.rotation = rot;
            _camera.transform.position = new Vector3(0f, 0f, 0f) - rot * Vector3.forward * 300f;
        }

        private static void DestroyObject(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }

        public void ShowSnapshot(MedievalMapSnapshot snapshot)
        {
            if (!_initialized) Initialize();
            Snapshot = snapshot;
            if (_sceneRoot != null) DestroyObject(_sceneRoot.gameObject);
            var sceneGo = new GameObject("MedievalMapScene");
            sceneGo.transform.SetParent(transform, false);
            _sceneRoot = sceneGo.transform;
            _nearRenderers.Clear();
            _farRenderers.Clear();
            _renderers.Clear();
            _activeNearTriangles = 0;
            _activeFarTriangles = 0;
            _meshSet = MedievalMapMeshBuilder.BuildScene(snapshot);
            _totalTriangles = 0;

            _renderers.Add(MakeRenderer("Ground", _meshSet.GroundMesh, _meshSet.GroundMaterials));
            _renderers.Add(MakeRenderer("Roads", _meshSet.RoadMesh, _meshSet.RoadMaterials));
            _renderers.Add(MakeRenderer("Water", _meshSet.WaterMesh, _meshSet.WaterMaterials));
            _renderers.Add(MakeRenderer("Shadows", _meshSet.ShadowMesh, _meshSet.ShadowMaterials));
            for (int i = 0; i < _meshSet.Districts.Count; i++)
            {
                MedievalDistrictMesh dm = _meshSet.Districts[i];
                MeshRenderer near = MakeRenderer("District_" + dm.DistrictId + "_Near", dm.NearMesh, dm.NearMaterials);
                near.gameObject.SetActive(true);
                _nearRenderers.Add(near);
                _renderers.Add(near);
                _activeNearTriangles += dm.NearTriangleCount;
                MeshRenderer far = MakeRenderer("District_" + dm.DistrictId + "_Far", dm.FarMesh, dm.FarMaterials);
                far.gameObject.SetActive(false);
                _farRenderers.Add(far);
                _renderers.Add(far);
            }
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
                if (_renderers[i].name.StartsWith("Building_", System.StringComparison.Ordinal)) buildingGo++;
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
