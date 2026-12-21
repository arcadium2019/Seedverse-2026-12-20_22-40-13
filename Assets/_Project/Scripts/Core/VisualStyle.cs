using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Seedverse.Core
{
    /// <summary>
    /// Style visuel « doux » : shader toon, ciel en dégradé et post-traitement léger.
    /// Interrupteur dans le menu Seedverse > Rendu (pris en compte au prochain Play).
    /// </summary>
    public static class VisualStyle
    {
        public const string PrefKey = "Seedverse.ToonStyle";
        public static bool UseToon => PlayerPrefs.GetInt(PrefKey, 1) == 1;

        public static Shader ToonShader { get; private set; }
        public static Material SkyMaterial { get; private set; }
        static bool _applied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _applied = false; ToonShader = null; SkyMaterial = null; }

        /// <summary>Appelé au début de la génération de l'île.</summary>
        public static void Apply()
        {
            if (_applied) return;
            _applied = true;

            Shader.SetGlobalColor("_SvAmbientSky", new Color(0.75f, 0.85f, 1f));
            Shader.SetGlobalColor("_SvAmbientGround", new Color(0.60f, 0.62f, 0.55f));
            if (!UseToon) return;

            var toon = Shader.Find("Seedverse/Toon");
            if (toon != null && toon.isSupported) ToonShader = toon;
            else Debug.LogWarning("Seedverse : shader toon introuvable, rendu standard utilisé.");

            var sky = Shader.Find("Seedverse/SkyGradient");
            if (sky != null && sky.isSupported)
            {
                SkyMaterial = new Material(sky);
                RenderSettings.skybox = SkyMaterial;
            }

            SetupPostProcessing();
        }

        static void SetupPostProcessing()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null) data.renderPostProcessing = true;
            }

            var go = new GameObject("Style visuel (post-traitement)");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.55f);
            bloom.threshold.Override(0.95f);
            bloom.scatter.Override(0.7f);

            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(12f);
            color.postExposure.Override(0.1f);
            color.contrast.Override(-4f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.5f);

            volume.profile = profile;
        }
    }
}
