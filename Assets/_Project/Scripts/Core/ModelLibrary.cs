using System;
using System.Collections.Generic;
using UnityEngine;

namespace Seedverse.Core
{
    /// <summary>
    /// Charge les modèles 3D (Assets/_Project/Resources/Models, fabriqués par Art/Blender/build_models.py).
    /// Rien à relier dans la scène : le nom du fichier suffit. Les couleurs viennent du jeu, d'après
    /// le nom de chaque matériau Blender.
    /// </summary>
    public static class ModelLibrary
    {
        static readonly HashSet<string> _missing = new();
        /// <summary>Petits détails : un contour les transformerait en gros pâtés noirs.</summary>
        static readonly HashSet<string> NoOutline = new() { "Eye", "White", "Pink", "Metal", "Berry", "Sprig" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _missing.Clear();

        /// <summary>Renvoie null si le modèle est absent : l'appelant garde alors ses formes simples.</summary>
        public static GameObject Instantiate(string modelName, Transform parent, Func<string, Color> palette, bool outline = true)
        {
            var prefab = Resources.Load<GameObject>("Models/" + modelName);
            if (prefab == null)
            {
                if (_missing.Add(modelName)) Debug.LogWarning($"Seedverse : modèle « {modelName} » introuvable, formes simples utilisées.");
                return null;
            }

            var go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = modelName;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string material = mats[i] != null ? mats[i].name : "Main";
                    var color = palette(material);
                    mats[i] = outline && !NoOutline.Contains(material) ? MaterialLibrary.Get(color) : MaterialLibrary.GetNoOutline(color);
                }
                r.sharedMaterials = mats;
            }
            return go;
        }

        /// <summary>Même teinte, plus sombre (k &lt; 1) ou plus claire.</summary>
        public static Color Shade(Color c, float k) => new(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);
    }
}
