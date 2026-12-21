using System.Collections.Generic;
using UnityEngine;

namespace Seedverse.Inventory
{
    /// <summary>Recette de fabrication : ingrédients -> résultat.</summary>
    [CreateAssetMenu(menuName = "Seedverse/Recipe", fileName = "NewRecipe")]
    public class RecipeData : ScriptableObject
    {
        public string displayName = "Recette";
        public ItemData result;
        [Min(1)] public int resultCount = 1;
        public List<Ingredient> ingredients = new();
    }
}
