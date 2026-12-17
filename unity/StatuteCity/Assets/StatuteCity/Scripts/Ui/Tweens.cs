using System;
using System.Collections.Generic;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// A very small tween runner used instead of DOTween (UI spec §7, 2026-12-18: DOTween cannot be fetched from the Asset
    /// Store without the player's account, so the same timings run here). Runs on unscaled time on the main thread.
    /// A tween can be completed early (decision D4: repeated animations can be skipped from turn 5 on).
    /// </summary>
    public sealed class Tweens : MonoBehaviour
    {
        private static Tweens _instance;
        private readonly List<Tween> _running = new List<Tween>();
        private readonly List<Tween> _step = new List<Tween>();

        /// <summary>True while a skippable tween runs.</summary>
        public static bool AnySkippable
        {
            get
            {
                if (_instance == null) return false;
                foreach (Tween t in _instance._running)
                {
                    if (t.Skippable && !t.Done) return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Starts a tween. <paramref name="apply"/> receives the eased progress 0..1 every frame (and 1 at the end).
        /// A duration of zero or less applies the end state at once.
        /// </summary>
        public static Tween Run(float seconds, Func<float, float> ease, Action<float> apply, Action done = null, bool skippable = false)
        {
            var t = new Tween(seconds, ease ?? Ease.Linear, apply, done, skippable);
            // Batch runs show end states only, so /screenshot never catches a paper half faded in.
            if (seconds <= 0f || !Application.isPlaying || Application.isBatchMode)
            {
                t.Complete();
                return t;
            }
            Instance()._running.Add(t);
            t.Apply(0f);
            return t;
        }

        /// <summary>Completes every skippable tween now (their end state and callbacks run).</summary>
        public static void CompleteSkippable()
        {
            if (_instance == null) return;
            _instance._step.Clear();
            _instance._step.AddRange(_instance._running);
            foreach (Tween t in _instance._step)
            {
                if (t.Skippable) t.Complete();
            }
            _instance._running.RemoveAll(x => x.Done);
        }

        private static Tweens Instance()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("Tweens");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<Tweens>();
            return _instance;
        }

        private void Update()
        {
            if (_running.Count == 0) return;
            float now = Time.unscaledTime;
            _step.Clear();
            _step.AddRange(_running);
            foreach (Tween t in _step)
            {
                if (!t.Done) t.Tick(now);
            }
            _running.RemoveAll(x => x.Done);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }

    public sealed class Tween
    {
        private readonly float _seconds;
        private readonly Func<float, float> _ease;
        private readonly Action<float> _apply;
        private Action _done;
        private float _start = -1f;

        internal Tween(float seconds, Func<float, float> ease, Action<float> apply, Action done, bool skippable)
        {
            _seconds = seconds;
            _ease = ease;
            _apply = apply;
            _done = done;
            Skippable = skippable;
        }

        public bool Done { get; private set; }
        public bool Skippable { get; private set; }

        internal void Tick(float now)
        {
            if (_start < 0f) _start = now;
            float p = Mathf.Clamp01((now - _start) / _seconds);
            Apply(p);
            if (p >= 1f) Finish();
        }

        internal void Apply(float p)
        {
            if (_apply != null) _apply(_ease(p));
        }

        /// <summary>Jumps to the end state and runs the callback once.</summary>
        public void Complete()
        {
            if (Done) return;
            Apply(1f);
            Finish();
        }

        /// <summary>Stops without applying the end state or running the callback.</summary>
        public void Kill()
        {
            Done = true;
            _done = null;
        }

        private void Finish()
        {
            Done = true;
            Action d = _done;
            _done = null;
            if (d != null) d();
        }
    }

    public static class Ease
    {
        public static float Linear(float t)
        {
            return t;
        }

        /// <summary>CSS ease-out.</summary>
        public static float OutCubic(float t)
        {
            float u = 1f - t;
            return 1f - u * u * u;
        }

        /// <summary>A short overshoot, like the previous game's stamp curve cubic-bezier(0.2, 1.5, 0.35, 1).</summary>
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
