using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace StatuteCity.Game.Ui
{
    public sealed class MedievalMapMetricSample
    {
        public string Scene;
        public string BuildKind;
        public string UnityVersion;
        public string GraphicsDevice;
        public string GraphicsDeviceType;
        public int ProcessorCount;
        public string OperatingSystem;
        public int RenderWidth;
        public int RenderHeight;
        public string VSync;
        public string TargetFrameRate;
        public int WarmupFrames;
        public int MeasuredFrames;
        public string CameraMode;
        public string Layer;
        public string Locale;
        public float TextScale;
        public int TotalGameObjects;
        public int BuildingGameObjects;
        public int RendererCount;
        public int ActiveRendererCount;
        public int BuildingCount;
        public int NearTriangles;
        public int FarTriangles;
        public double AverageFrameMs;
        public double MinFrameMs;
        public double MaxFrameMs;
        public double P95FrameMs;
        public double Fps;
        public List<double> RawFrameMs = new List<double>();
    }

    /// <summary>
    /// Performance and draw-object measurement for the medieval map (plan B task B5). Frame times are measured by
    /// synchronously rendering the view camera into a fixed 1280x720 offscreen texture after a warm-up, recording every
    /// measured frame and the environment. The stopwatch is measurement-only and never affects layout or appearance.
    /// Editor results are recorded as Editor; release-player and mobile figures are not inferred from them.
    /// </summary>
    public static class MedievalMapMetrics
    {
        public static MedievalMapMetricSample Measure(MedievalMapView view, string scene, int warmupFrames, int measuredFrames, int width, int height)
        {
            if (view == null) throw new ArgumentNullException("view");
            if (warmupFrames < 0) warmupFrames = 0;
            if (measuredFrames < 1) measuredFrames = 1;
            if (width < 1) width = 1280;
            if (height < 1) height = 720;
            MedievalMapViewStats stats = view.GetStats();
            var sample = new MedievalMapMetricSample
            {
                Scene = scene ?? "",
                BuildKind = Application.isEditor ? "Editor" : (UnityEngine.Debug.isDebugBuild ? "Development player" : "Release player") + (Application.isBatchMode ? " (batchmode)" : ""),
                UnityVersion = Application.unityVersion,
                GraphicsDevice = SystemInfo.graphicsDeviceName,
                GraphicsDeviceType = SystemInfo.graphicsDeviceType.ToString(),
                ProcessorCount = SystemInfo.processorCount,
                OperatingSystem = SystemInfo.operatingSystem,
                RenderWidth = width,
                RenderHeight = height,
                WarmupFrames = warmupFrames,
                MeasuredFrames = measuredFrames,
                CameraMode = view.MapCamera.IsDistrictView ? "district:" + view.MapCamera.SelectedDistrictId : "city",
                Layer = view.Layer.ToString(),
                Locale = UiSettings.Locale,
                TextScale = UiSettings.TextScale,
                TotalGameObjects = stats.TotalGameObjects,
                BuildingGameObjects = stats.BuildingGameObjects,
                RendererCount = stats.RendererCount,
                ActiveRendererCount = stats.ActiveRendererCount,
                BuildingCount = stats.BuildingCount,
                NearTriangles = stats.NearTriangles,
                FarTriangles = stats.FarTriangles,
            };
            Camera[] cameras = view.Cameras;
            if (cameras == null || cameras.Length == 0 || cameras[0] == null) throw new InvalidOperationException("medieval map view has no camera");

            int oldVsync = QualitySettings.vSyncCount;
            int oldTarget = Application.targetFrameRate;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "MedievalMapMetricsTarget", antiAliasing = 1 };
            rt.Create();
            var prevTargets = new RenderTexture[cameras.Length];
            var prevRects = new Rect[cameras.Length];
            var prevAspects = new float[cameras.Length];
            try
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                sample.VSync = "off during measurement (QualitySettings.vSyncCount=0; previous=" + oldVsync.ToString() + ")";
                sample.TargetFrameRate = "unlimited during measurement (-1; previous=" + oldTarget.ToString() + "); target=60fps";
                for (int i = 0; i < cameras.Length; i++)
                {
                    Camera cam = cameras[i];
                    if (cam == null) continue;
                    prevTargets[i] = cam.targetTexture;
                    prevRects[i] = cam.rect;
                    prevAspects[i] = cam.aspect;
                    cam.targetTexture = rt;
                    cam.rect = new Rect(0f, 0f, 1f, 1f);
                    cam.aspect = (float)width / Mathf.Max(1f, height);
                }
                for (int i = 0; i < warmupFrames; i++) RenderAll(cameras);
                long freq = Stopwatch.Frequency;
                double totalMs = 0.0;
                for (int i = 0; i < measuredFrames; i++)
                {
                    long start = Stopwatch.GetTimestamp();
                    RenderAll(cameras);
                    long end = Stopwatch.GetTimestamp();
                    double ms = (end - start) * 1000.0 / freq;
                    sample.RawFrameMs.Add(ms);
                    totalMs += ms;
                    if (i == 0 || ms < sample.MinFrameMs) sample.MinFrameMs = ms;
                    if (i == 0 || ms > sample.MaxFrameMs) sample.MaxFrameMs = ms;
                }
                sample.AverageFrameMs = totalMs / measuredFrames;
                sample.Fps = sample.AverageFrameMs > 0.0 ? 1000.0 / sample.AverageFrameMs : 0.0;
                var sorted = new List<double>(sample.RawFrameMs);
                sorted.Sort();
                int p95Index = Mathf.Clamp((int)Math.Ceiling(sorted.Count * 0.95) - 1, 0, sorted.Count - 1);
                sample.P95FrameMs = sorted[p95Index];
            }
            finally
            {
                for (int i = 0; i < cameras.Length; i++)
                {
                    Camera cam = cameras[i];
                    if (cam == null) continue;
                    cam.targetTexture = prevTargets[i];
                    cam.rect = prevRects[i];
                    cam.aspect = prevAspects[i];
                }
                QualitySettings.vSyncCount = oldVsync;
                Application.targetFrameRate = oldTarget;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
            return sample;
        }

        private static void RenderAll(Camera[] cameras)
        {
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera cam = cameras[i];
                if (cam == null) continue;
                cam.Render();
            }
            GL.Flush();
        }
    }
}
