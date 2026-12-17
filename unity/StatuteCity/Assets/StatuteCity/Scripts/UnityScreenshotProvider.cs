using System;
using System.IO;
using System.Threading.Tasks;
using StatuteCity.Bridge;
using UnityEngine;
using UnityEngine.Rendering;

namespace StatuteCity.Game
{
    /// <summary>
    /// Renders the camera into a RenderTexture on the main thread and writes a PNG. Camera.Render is synchronous,
    /// so this does not depend on WaitForEndOfFrame (which is unreliable in -batchmode). Needs a graphics device:
    /// with -nographics it answers "screenshot_unavailable" (HTTP 503).
    /// The desk's canvas (Screen Space - Camera) is laid out for UiMetrics' screen, so by default the capture has that size
    /// (in -batchmode the virtual screen of DeskView, 1280x720 unless -deskWidth / -deskHeight say otherwise).
    /// </summary>
    public sealed class UnityScreenshotProvider : IScreenshotProvider
    {
        private readonly IBridgeDispatcher _main;
        private readonly Func<Camera> _camera;
        private readonly int _width;
        private readonly int _height;

        /// <param name="width">Capture width; 0 = UiMetrics.ScreenWidth (the default, matching the canvas layout).</param>
        /// <param name="height">Capture height; 0 = the screen's height.</param>
        public UnityScreenshotProvider(IBridgeDispatcher main, Func<Camera> camera, int width = 0, int height = 0)
        {
            _main = main;
            _camera = camera;
            _width = width;
            _height = height;
        }

        public Task<ScreenshotResult> CaptureAsync(string path)
        {
            return _main.Invoke(() => CaptureNow(path));
        }

        private ScreenshotResult CaptureNow(string path)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                return ScreenshotResult.Fail(ScreenshotResult.Unavailable, "no graphics device (started with -nographics?)");
            }
            Camera cam = _camera();
            if (cam == null) return ScreenshotResult.Fail("capture_failed", "no camera");

            int width = _width > 0 ? _width : UiMetrics.ScreenWidth;
            int height = _height > 0 ? _height : UiMetrics.ScreenHeight;
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevTarget = cam.targetTexture;
            Rect prevRect = cam.rect;   // a capture shows the whole picture
            RenderTexture prevActive = RenderTexture.active;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.rect = new Rect(0f, 0f, 1f, 1f);
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();
                File.WriteAllBytes(path, png);
                return new ScreenshotResult { Ok = true, Path = path, Width = width, Height = height, Bytes = png.LongLength };
            }
            catch (Exception ex)
            {
                return ScreenshotResult.Fail("capture_failed", ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                cam.rect = prevRect;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.Destroy(tex);
            }
        }
    }
}
