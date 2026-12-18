using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// The desk's sound effects (UI spec §11 D6): the stamp, a paper turning over (a new newspaper issue) and a tab.
    /// Self-made CC0 sounds in Resources/Ui/Sounds (scripts/make-sounds.py, docs/assets.md). Muted by the "効果音" setting.
    /// Missing clips or a missing audio device are silent, never an error.
    /// </summary>
    public static class DeskSounds
    {
        private static AudioSource _source;
        private static AudioClip _stamp, _paper, _tab;
        private static float _stampLandsAt = -1f;   // Time.unscaledTime when the last stamp lands

        /// <summary>Called once by the desk with the object that carries the AudioSource (next to the AudioListener).</summary>
        public static void Attach(GameObject host)
        {
            _source = host.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _stamp = Resources.Load<AudioClip>("Ui/Sounds/stamp");
            _paper = Resources.Load<AudioClip>("Ui/Sounds/paper");
            _tab = Resources.Load<AudioClip>("Ui/Sounds/tab");
        }

        /// <summary>The stamp lands <paramref name="delay"/> seconds after the press.</summary>
        public static void Stamp(float delay)
        {
            _stampLandsAt = Time.unscaledTime + Mathf.Max(0f, delay);
            Play(_stamp, 0.9f, delay);
        }

        /// <summary>
        /// A new newspaper issue. The issue arrives right after the seal is pressed, before the stamp lands, so while a stamp
        /// is coming down the paper waits until just after it: "don", then the page turns (PC play check F7).
        /// </summary>
        public static void Paper()
        {
            float wait = _stampLandsAt + 0.2f - Time.unscaledTime;
            Play(_paper, 0.6f, wait > 0f ? wait : 0f);
        }

        public static void Tab()
        {
            Play(_tab, 0.5f, 0f);
        }

        private static void Play(AudioClip clip, float volume, float delay)
        {
            if (_source == null || clip == null || UiSettings.Mute || Application.isBatchMode) return;
            if (delay <= 0f)
            {
                _source.PlayOneShot(clip, volume);
                return;
            }
            // a delayed one-shot: a second source so the stamp does not cut a paper sound short
            var go = new GameObject("DelayedSound");
            go.transform.SetParent(_source.transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.clip = clip;
            s.volume = volume;
            s.PlayDelayed(delay);
            Object.Destroy(go, delay + clip.length + 0.1f);
        }
    }
}
