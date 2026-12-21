using Seedverse.Core;
using UnityEditor;
using UnityEngine;

namespace Seedverse.EditorTools
{
    /// <summary>Menu Seedverse > Rendu : activer ou couper le style toon (pris en compte au prochain Play).</summary>
    public static class VisualStyleMenu
    {
        const string MenuPath = "Seedverse/Rendu : style toon";

        [MenuItem(MenuPath)]
        static void Toggle()
        {
            bool on = !VisualStyle.UseToon;
            PlayerPrefs.SetInt(VisualStyle.PrefKey, on ? 1 : 0);
            PlayerPrefs.Save();
            Debug.Log(on ? "Seedverse : style toon activé (au prochain Play)." : "Seedverse : style toon coupé, rendu d'origine (au prochain Play).");
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, VisualStyle.UseToon);
            return true;
        }
    }
}
