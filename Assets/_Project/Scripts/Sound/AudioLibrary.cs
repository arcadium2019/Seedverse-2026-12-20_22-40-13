using System.Collections.Generic;
using UnityEngine;

namespace Seedverse.Sound
{
    /// <summary>
    /// Charge les sons (Assets/_Project/Resources/Audio, fabriqués par Art/Audio/build_audio.py).
    /// Rien à relier dans la scène : le nom du fichier suffit. « hit_wood » choisit au hasard parmi hit_wood0, hit_wood1...
    /// </summary>
    public static class AudioLibrary
    {
        static readonly Dictionary<string, AudioClip[]> _sfx = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _sfx.Clear();

        /// <summary>Renvoie null si le son est absent : le jeu continue simplement sans lui.</summary>
        public static AudioClip Sfx(string name)
        {
            if (!_sfx.TryGetValue(name, out var clips))
            {
                var found = new List<AudioClip>();
                var single = Resources.Load<AudioClip>("Audio/Sfx/" + name);
                if (single != null) found.Add(single);
                else
                    for (int i = 0; Resources.Load<AudioClip>($"Audio/Sfx/{name}{i}") is AudioClip c && c != null; i++) found.Add(c);
                if (found.Count == 0) Debug.LogWarning($"Seedverse : son « {name} » introuvable.");
                _sfx[name] = clips = found.ToArray();
            }
            return clips.Length == 0 ? null : clips[Random.Range(0, clips.Length)];
        }

        public static AudioClip Loop(string path)
        {
            var clip = Resources.Load<AudioClip>("Audio/" + path);
            if (clip == null) Debug.LogWarning($"Seedverse : son « {path} » introuvable.");
            return clip;
        }
    }
}
