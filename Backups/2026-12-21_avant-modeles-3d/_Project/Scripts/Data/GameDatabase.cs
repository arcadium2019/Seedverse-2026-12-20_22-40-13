using System.Collections.Generic;
using Seedverse.Building;
using Seedverse.Creatures;
using Seedverse.Farming;
using Seedverse.Inventory;
using UnityEngine;

namespace Seedverse.Data
{
    /// <summary>Regroupe toutes les données du jeu : objets, recettes, pièces de construction.</summary>
    [CreateAssetMenu(menuName = "Seedverse/Game Database", fileName = "GameDatabase")]
    public class GameDatabase : ScriptableObject
    {
        public List<ItemData> items = new();
        public List<RecipeData> recipes = new();
        public List<BuildPieceData> buildPieces = new();
        public List<CropData> crops = new();
        public List<CreatureData> creatures = new();

        public ItemData FindItem(string id) => items.Find(i => i != null && i.id == id);
        public BuildPieceData FindPiece(string id) => buildPieces.Find(p => p != null && p.id == id);
        public CropData FindCrop(string id) => crops.Find(c => c != null && c.id == id);
        public CropData FindCropBySeed(ItemData seed) => crops.Find(c => c != null && c.seed == seed);
        public CreatureData FindCreature(string id) => creatures.Find(c => c != null && c.id == id);
    }
}
