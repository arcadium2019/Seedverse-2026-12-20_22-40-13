using UnityEngine;

namespace Seedverse.Core
{
    /// <summary>
    /// Cycle jour/nuit : une journée complète dure 20 minutes réelles par défaut.
    /// La nuit reste douce et lisible (bleu-violet), jamais noire.
    /// </summary>
    public class DayNightCycle : MonoBehaviour
    {
        public Light sun;
        [Tooltip("Durée d'une journée complète, en minutes réelles.")]
        public float dayLengthMinutes = 20f;
        [Range(0f, 24f)] public float startHour = 8f;
        [Tooltip("La nuit passe plus vite (x2) pour ne pas être trop longue.")]
        public float nightSpeedMultiplier = 2f;

        public float Hour { get; private set; }
        public int Day { get; private set; } = 1;
        public bool IsNight => Hour >= 20f || Hour < 6f;
        public string ClockText => $"Jour {Day} · {(int)Hour:00}:{(int)((Hour % 1f) * 60f):00}";

        static readonly Color DaySky = new(0.75f, 0.85f, 1f);
        static readonly Color NightSky = new(0.30f, 0.30f, 0.55f);
        static readonly Color DayFog = new(0.80f, 0.88f, 0.98f);
        static readonly Color DuskFog = new(1f, 0.75f, 0.70f);
        static readonly Color NightFog = new(0.22f, 0.22f, 0.40f);
        static readonly Color DaySun = new(1f, 0.95f, 0.85f);
        static readonly Color DuskSun = new(1f, 0.60f, 0.45f);
        static readonly Color NightSun = new(0.55f, 0.60f, 1f);

        void Awake()
        {
            Hour = startHour;
            if (sun == null) sun = RenderSettings.sun;
        }

        void Update()
        {
            float speed = 24f / (dayLengthMinutes * 60f);
            if (IsNight) speed *= nightSpeedMultiplier;
            Advance(Time.deltaTime * speed);
            Apply();
        }

        void Advance(float hours)
        {
            Hour += hours;
            while (Hour >= 24f) { Hour -= 24f; Day++; }
        }

        /// <summary>Saute jusqu'à une heure donnée (dormir). Passe au jour suivant si besoin.</summary>
        public void SkipTo(float hour)
        {
            if (hour <= Hour) Day++;
            Hour = hour;
            Apply();
        }

        public void SetTime(int day, float hour)
        {
            Day = Mathf.Max(1, day);
            Hour = Mathf.Repeat(hour, 24f);
            Apply();
        }

        void Apply()
        {
            // 0 à minuit, 1 à midi
            float daylight = Mathf.Clamp01(Mathf.Sin((Hour - 6f) / 24f * Mathf.PI * 2f) * 1.4f + 0.15f);
            // 1 au lever (6h) et au coucher (19h)
            float dusk = Mathf.Max(0f, 1f - Mathf.Abs(Hour - 6.5f) / 1.5f) + Mathf.Max(0f, 1f - Mathf.Abs(Hour - 19f) / 1.5f);
            dusk = Mathf.Clamp01(dusk);

            if (sun != null)
            {
                float angle = (Hour - 6f) / 24f * 360f;
                sun.transform.rotation = Quaternion.Euler(angle, -30f, 0f);
                if (daylight < 0.15f) sun.transform.rotation = Quaternion.Euler(50f, 150f, 0f); // lune
                sun.color = Color.Lerp(Color.Lerp(NightSun, DaySun, daylight), DuskSun, dusk * 0.7f);
                sun.intensity = Mathf.Lerp(0.35f, 1.3f, daylight);
            }

            RenderSettings.ambientSkyColor = Color.Lerp(NightSky, DaySky, daylight);
            RenderSettings.ambientEquatorColor = Color.Lerp(NightSky * 0.9f, new Color(0.85f, 0.80f, 0.90f), daylight);
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(NightFog, DayFog, daylight), DuskFog, dusk * 0.6f);
            Shader.SetGlobalColor("_SvAmbientSky", RenderSettings.ambientSkyColor);
            Shader.SetGlobalColor("_SvAmbientGround", Color.Lerp(NightSky * 0.7f, new Color(0.62f, 0.64f, 0.56f), daylight));

            var cam = Camera.main;
            var sky = VisualStyle.SkyMaterial;
            if (sky != null)
            {
                // Ciel en dégradé : le haut suit l'ambiance, l'horizon se fond dans le brouillard.
                sky.SetColor("_TopColor", Color.Lerp(new Color(0.12f, 0.12f, 0.30f), new Color(0.50f, 0.70f, 1f), daylight));
                sky.SetColor("_HorizonColor", RenderSettings.fogColor);
                sky.SetColor("_BottomColor", RenderSettings.fogColor * 0.9f);
                sky.SetColor("_SunColor", daylight > 0.15f ? Color.Lerp(DuskSun, new Color(1f, 0.97f, 0.88f), 1f - dusk) : new Color(0.85f, 0.88f, 1f));
                sky.SetFloat("_SunSize", daylight > 0.15f ? 0.02f : 0.012f);
                if (cam != null) cam.clearFlags = CameraClearFlags.Skybox;
            }
            else if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = RenderSettings.fogColor;
            }
        }
    }
}
