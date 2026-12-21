using System.Collections.Generic;
using UnityEngine;

namespace Seedverse.Core
{
    /// <summary>Petits messages temporaires à l'écran (« +3 Bois », « Inventaire plein »).</summary>
    public static class Notifications
    {
        public struct Entry { public string text; public float time; }
        public const float Duration = 3f;
        static readonly List<Entry> _entries = new();
        public static IReadOnlyList<Entry> Entries => _entries;

        public static void Push(string text)
        {
            _entries.Add(new Entry { text = text, time = Time.time });
            if (_entries.Count > 6) _entries.RemoveAt(0);
        }

        public static void Cleanup() => _entries.RemoveAll(e => Time.time - e.time > Duration);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _entries.Clear();
    }
}
