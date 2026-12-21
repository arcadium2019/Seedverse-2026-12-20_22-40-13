using System.Collections.Generic;
using UnityEngine;

namespace Seedverse.Sound
{
    /// <summary>Joue les bruitages courts : Play (dans les oreilles du joueur) ou PlayAt (quelque part dans le monde).</summary>
    public static class Sfx
    {
        const int Voices = 16;
        const float MinRepeat = 0.05f; // deux fois le même son au même instant = juste plus fort, donc un seul

        static AudioSource[] _pool;
        static int _next;
        static readonly Dictionary<string, float> _lastPlayed = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _pool = null; _next = 0; _lastPlayed.Clear(); }

        public static void Play(string name, float volume = 1f, float pitchJitter = 0.04f)
        {
            var source = Prepare(name, volume, 1f, pitchJitter);
            if (source == null) return;
            source.spatialBlend = 0f;
            source.Play();
        }

        public static void PlayAt(string name, Vector3 position, float volume = 1f, float pitch = 1f, float maxDistance = 22f)
        {
            var source = Prepare(name, volume, pitch, 0.04f);
            if (source == null) return;
            source.transform.position = position;
            source.spatialBlend = 1f;
            source.maxDistance = maxDistance;
            source.Play();
        }

        static AudioSource Prepare(string name, float volume, float pitch, float jitter)
        {
            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(name, out float last) && now - last < MinRepeat) return null;
            var clip = AudioLibrary.Sfx(name);
            if (clip == null) return null;
            _lastPlayed[name] = now;

            var source = NextSource();
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch * Random.Range(1f - jitter, 1f + jitter);
            return source;
        }

        static AudioSource NextSource()
        {
            if (_pool == null || _pool[0] == null)
            {
                var root = new GameObject("Bruitages").transform;
                _pool = new AudioSource[Voices];
                for (int i = 0; i < Voices; i++)
                {
                    var go = new GameObject("Voix " + i);
                    go.transform.SetParent(root, false);
                    var s = _pool[i] = go.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.dopplerLevel = 0f;
                    s.rolloffMode = AudioRolloffMode.Linear;
                    s.minDistance = 2f;
                }
            }
            // Une voix libre, sinon la plus ancienne.
            for (int i = 0; i < Voices; i++)
            {
                _next = (_next + 1) % Voices;
                if (!_pool[_next].isPlaying) break;
            }
            return _pool[_next];
        }
    }
}
