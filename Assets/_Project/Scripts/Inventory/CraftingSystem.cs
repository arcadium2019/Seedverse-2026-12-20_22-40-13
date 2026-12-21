using Seedverse.Core;
using Seedverse.Data;
using Seedverse.Sound;
using UnityEngine;

namespace Seedverse.Inventory
{
    /// <summary>Fabrication depuis l'inventaire, sans établi (pour l'instant).</summary>
    public class CraftingSystem : MonoBehaviour
    {
        public GameDatabase database;
        public PlayerInventory inventory;

        void Awake()
        {
            if (inventory == null) inventory = GetComponent<PlayerInventory>();
        }

        public bool CanCraft(RecipeData recipe) => recipe != null && recipe.result != null && inventory.Has(recipe.ingredients);

        public bool Craft(RecipeData recipe)
        {
            if (!CanCraft(recipe)) return false;
            inventory.TryRemoveAll(recipe.ingredients);
            int left = inventory.Add(recipe.result, recipe.resultCount);
            if (left > 0)
            {
                // Pas de place : on rend les ingrédients.
                inventory.TryRemove(recipe.result, recipe.resultCount - left);
                foreach (var ing in recipe.ingredients) inventory.Add(ing.item, ing.amount);
                Notifications.Push("Inventaire plein");
                return false;
            }
            Sfx.Play("craft", 0.7f);
            return true;
        }
    }
}
