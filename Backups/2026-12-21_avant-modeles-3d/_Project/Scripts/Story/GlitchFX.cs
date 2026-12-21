using UnityEngine;

namespace Seedverse.Story
{
    /// <summary>Effet d'écran « bug de la simulation » : bandes magenta et cyan pendant un court instant.</summary>
    public static class GlitchFX
    {
        public static readonly Color Magenta = new(1f, 0.2f, 0.85f);
        public static readonly Color Cyan = new(0.2f, 0.95f, 1f);
        public static float Until { get; private set; }
        public static bool Active => Time.time < Until;

        public static void Trigger(float seconds) => Until = Mathf.Max(Until, Time.time + seconds);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Until = 0f;

        /// <summary>À appeler depuis un OnGUI.</summary>
        public static void Draw()
        {
            if (!Active) return;
            var old = GUI.color;
            int bars = Random.Range(4, 10);
            for (int i = 0; i < bars; i++)
            {
                GUI.color = new Color(Random.value < 0.5f ? Magenta.r : Cyan.r, Random.value < 0.5f ? Magenta.g : Cyan.g, Random.value < 0.5f ? Magenta.b : Cyan.b, Random.Range(0.15f, 0.45f));
                float y = Random.Range(0f, Screen.height);
                float h = Random.Range(2f, 22f);
                float x = Random.Range(-200f, 200f);
                GUI.DrawTexture(new Rect(x, y, Screen.width, h), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }
    }
}
