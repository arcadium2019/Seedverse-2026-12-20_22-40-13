using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Seedverse.Core
{
    /// <summary>Crée et partage les matériaux URP par couleur (un seul matériau par couleur).</summary>
    public static class MaterialLibrary
    {
        static readonly Dictionary<(Color, float, bool, bool), Material> _cache = new();

        public static Material Get(Color color, float smoothness = 0.05f) => GetInternal(color, smoothness, false, true);
        /// <summary>Sans contour toon (terrain, eau, grandes surfaces).</summary>
        public static Material GetNoOutline(Color color, float smoothness = 0.05f) => GetInternal(color, smoothness, false, false);
        public static Material GetTransparent(Color color) => GetInternal(color, 0f, true, false);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _cache.Clear();

        static Material GetInternal(Color color, float smoothness, bool transparent, bool outline)
        {
            var key = (color, smoothness, transparent, outline);
            if (_cache.TryGetValue(key, out var m) && m != null) return m;

            if (!transparent && VisualStyle.ToonShader != null)
            {
                m = new Material(VisualStyle.ToonShader) { color = color };
                m.SetColor("_BaseColor", color);
                m.SetFloat("_OutlineWidth", outline ? 0.025f : 0f);
                // Contour : version sombre et violacée de la couleur de l'objet.
                m.SetColor("_OutlineColor", Color.Lerp(color * 0.45f, new Color(0.25f, 0.18f, 0.35f), 0.5f));
                _cache[key] = m;
                return m;
            }

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            m = new Material(shader) { color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);

            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }

            _cache[key] = m;
            return m;
        }
    }
}
