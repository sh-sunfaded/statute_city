using System;
using System.IO;
using System.Threading.Tasks;
using StatuteCity.Bridge;
using UnityEngine;
using UnityEngine.Rendering;

namespace StatuteCity.Game
{
    /// <summary>
    /// Renders the cameras (in order: the 3D desk, then the flat HUD on top) into a RenderTexture on the main thread and
    /// writes a PNG. Camera.Render is synchronous,
    /// so this does not depend on WaitForEndOfFrame (which is unreliable in -batchmode). Needs a graphics device:
    /// with -nographics it answers "screenshot_unavailable" (HTTP 503).
    /// The desk's canvas (Screen Space - Camera) is laid out for UiMetrics' screen, so by default the capture has that size
    /// (in -batchmode the virtual screen of DeskView, 1280x720 unless -deskWidth / -deskHeight say otherwise).
    /// </summary>
    public sealed class UnityScreenshotProvider : IScreenshotProvider
    {
        private readonly IBridgeDispatcher _main;
        private readonly Func<Camera[]> _cameras;
        private readonly int _width;
        private readonly int _height;

        /// <param name="width">Capture width; 0 = UiMetrics.ScreenWidth (the default, matching the canvas layout).</param>
        /// <param name="height">Capture height; 0 = the screen's height.</param>
        public UnityScreenshotProvider(IBridgeDispatcher main, Func<Camera> camera, int width = 0, int height = 0)
            : this(main, () => new[] { camera() }, width, height)
        {
        }

        /// <param name="cameras">The cameras to draw, first to last (each clears what its own clear flags say).</param>
        public UnityScreenshotProvider(IBridgeDispatcher main, Func<Camera[]> cameras, int width = 0, int height = 0)
        {
            _main = main;
            _cameras = cameras;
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
            Camera[] cams = _cameras();
            if (cams == null || cams.Length == 0 || cams[0] == null) return ScreenshotResult.Fail("capture_failed", "no camera");

            int width = _width > 0 ? _width : UiMetrics.ScreenWidth;
            int height = _height > 0 ? _height : UiMetrics.ScreenHeight;
            // drawn with 4x MSAA (tilted paper edges), then resolved into a plain texture for ReadPixels
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            var resolved = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var prevTargets = new RenderTexture[cams.Length];
            var prevRects = new Rect[cams.Length];
            RenderTexture prevActive = RenderTexture.active;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                for (int i = 0; i < cams.Length; i++)
                {
                    Camera cam = cams[i];
                    if (cam == null) continue;
                    prevTargets[i] = cam.targetTexture;
                    prevRects[i] = cam.rect;   // a capture shows the whole picture
                    cam.targetTexture = rt;
                    cam.rect = new Rect(0f, 0f, 1f, 1f);
                    cam.Render();
                }
                Graphics.Blit(rt, resolved);
                RenderTexture.active = resolved;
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
                for (int i = 0; i < cams.Length; i++)
                {
                    if (cams[i] == null) continue;
                    cams[i].targetTexture = prevTargets[i];
                    cams[i].rect = prevRects[i];
                }
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(resolved);
                UnityEngine.Object.Destroy(tex);
            }
        }
    }
}
