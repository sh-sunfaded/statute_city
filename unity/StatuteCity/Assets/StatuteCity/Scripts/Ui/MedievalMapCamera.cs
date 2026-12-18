using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// Display-only camera controller for the medieval map (plan B task B3). Pan, zoom and rotation are clamped to the
    /// approved limits and to the current map or district bounds. It changes only camera presentation, never the core
    /// state or the public snapshot.
    /// </summary>
    public sealed class MedievalMapCamera
    {
        public const float MinPitchDeg = MedievalMapLayout.MinPitchDeg;
        public const float MaxPitchDeg = MedievalMapLayout.MaxPitchDeg;
        public const float MinYawDeg = MedievalMapLayout.MinYawDeg;
        public const float MaxYawDeg = MedievalMapLayout.MaxYawDeg;
        public const float MinOrthoSize = MedievalMapLayout.MinOrthoSize;
        public const float MaxOrthoSize = MedievalMapLayout.MaxOrthoSize;
        public const float CameraDistance = 300f;

        private Camera _camera;

        public float FocusX { get; private set; }
        public float FocusZ { get; private set; }
        public float OrthographicSize { get; private set; }
        public float YawDeg { get; private set; }
        public float PitchDeg { get; private set; }
        public string SelectedDistrictId { get; private set; }
        public bool IsDistrictView { get { return !string.IsNullOrEmpty(SelectedDistrictId); } }
        public bool FarLod { get { return OrthographicSize >= MedievalMapLayout.FarLodOrthoSize; } }
        public float Distance { get { return CameraDistance; } }

        public MedievalMapBounds CurrentBounds
        {
            get { return IsDistrictView ? MedievalMapLayout.DistrictBounds(SelectedDistrictId) : MedievalMapLayout.CityBounds; }
        }

        public void Initialize(Camera camera)
        {
            _camera = camera;
            ShowCity();
        }

        public void ShowCity()
        {
            SelectedDistrictId = null;
            FocusX = 0f;
            FocusZ = 0f;
            OrthographicSize = MedievalMapLayout.CityOrthoSize;
            YawDeg = MedievalMapLayout.CityYawDeg;
            PitchDeg = MedievalMapLayout.CityPitchDeg;
            ClampAndApply();
        }

        public bool SelectDistrict(string districtId)
        {
            if (MedievalMapLayout.DistrictIndex(districtId) < 0) return false;
            SelectedDistrictId = districtId;
            MedievalMapBounds b = MedievalMapLayout.DistrictBounds(districtId);
            FocusX = b.CenterX;
            FocusZ = b.CenterZ;
            OrthographicSize = MedievalMapLayout.DistrictOrthoSize;
            ClampAndApply();
            return true;
        }

        public void Pan(float dx, float dz)
        {
            FocusX += dx;
            FocusZ += dz;
            ClampAndApply();
        }

        /// <summary>Positive delta zooms out (larger orthographic size), negative zooms in; clamped to the approved limits.</summary>
        public void Zoom(float delta)
        {
            OrthographicSize += delta;
            ClampAndApply();
        }

        public void Rotate(float yawDelta, float pitchDelta)
        {
            YawDeg += yawDelta;
            PitchDeg += pitchDelta;
            ClampAndApply();
        }

        private void ClampAndApply()
        {
            MedievalMapBounds b = CurrentBounds;
            FocusX = Mathf.Clamp(FocusX, b.MinX, b.MaxX);
            FocusZ = Mathf.Clamp(FocusZ, b.MinZ, b.MaxZ);
            OrthographicSize = Mathf.Clamp(OrthographicSize, MinOrthoSize, MaxOrthoSize);
            YawDeg = Mathf.Clamp(YawDeg, MinYawDeg, MaxYawDeg);
            PitchDeg = Mathf.Clamp(PitchDeg, MinPitchDeg, MaxPitchDeg);
            Apply();
        }

        public void Apply()
        {
            if (_camera == null) return;
            _camera.orthographic = true;
            _camera.orthographicSize = OrthographicSize;
            _camera.aspect = (float)UiMetrics.ScreenWidth / Mathf.Max(1f, UiMetrics.ScreenHeight);
            Quaternion rot = Quaternion.Euler(PitchDeg, YawDeg, 0f);
            Vector3 focus = new Vector3(FocusX, 0f, FocusZ);
            _camera.transform.rotation = rot;
            _camera.transform.position = focus - rot * Vector3.forward * CameraDistance;
        }
    }
}
