using System;
using System.Threading.Tasks;

namespace StatuteCity.Bridge
{
    /// <summary>
    /// Runs game operations on the thread that owns the game state. In Unity this is the main thread
    /// (the queue is drained in Update); headless hosts run them under a lock.
    /// </summary>
    public interface IBridgeDispatcher
    {
        Task<T> Invoke<T>(Func<T> work);
    }

    /// <summary>Dispatcher for hosts without a main loop: runs the work on the calling thread under one lock.</summary>
    public sealed class LockDispatcher : IBridgeDispatcher
    {
        private readonly object _gate = new object();

        public Task<T> Invoke<T>(Func<T> work)
        {
            try
            {
                lock (_gate)
                {
                    return Task.FromResult(work());
                }
            }
            catch (Exception ex)
            {
                return Task.FromException<T>(ex);
            }
        }
    }

    public sealed class ScreenshotResult
    {
        public bool Ok;
        public string Path;
        public int Width;
        public int Height;
        public long Bytes;
        /// <summary>Set when Ok is false. "unavailable" maps to 503, anything else to 500.</summary>
        public string ErrorCode;
        public string Message;

        public const string Unavailable = "screenshot_unavailable";

        public static ScreenshotResult Fail(string code, string message)
        {
            return new ScreenshotResult { Ok = false, ErrorCode = code, Message = message };
        }
    }

    /// <summary>Captures the game screen into a PNG file. Implemented by the Unity layer.</summary>
    public interface IScreenshotProvider
    {
        Task<ScreenshotResult> CaptureAsync(string path);
    }
}
