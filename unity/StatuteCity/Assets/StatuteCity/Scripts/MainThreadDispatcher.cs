using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using StatuteCity.Bridge;
using UnityEngine;

namespace StatuteCity.Game
{
    /// <summary>Runs bridge requests on the Unity main thread. The queue is drained in Update.</summary>
    public sealed class MainThreadDispatcher : MonoBehaviour, IBridgeDispatcher
    {
        private readonly ConcurrentQueue<Action> _queue = new ConcurrentQueue<Action>();

        public Task<T> Invoke<T>(Func<T> work)
        {
            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            _queue.Enqueue(() =>
            {
                try { tcs.SetResult(work()); }
                catch (Exception ex) { tcs.SetException(ex); }
            });
            return tcs.Task;
        }

        private void Update()
        {
            // Bounded per frame so a flood of requests cannot freeze rendering.
            for (int i = 0; i < 64 && _queue.TryDequeue(out Action a); i++) a();
        }
    }
}
