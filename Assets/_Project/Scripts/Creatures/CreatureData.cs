using Seedverse.Inventory;
using Seedverse.World;
using UnityEngine;

namespace Seedverse.Creatures
{
    public enum CreatureShape { Moumou, Picoti }

    /// <summary>Une espèce de créature. Éditable sans code.</summary>
    [CreateAssetMenu(menuName = "Seedverse/Creature", fileName = "NewCreature")]
    public class CreatureData : ScriptableObject
    {
        public string id = "creature";
        public string displayName = "Créature";
        public CreatureShape shape = CreatureShape.Moumou;
        public Color color = Color.white;
        public Color accentColor = Color.gray;

        [Header("Apprivoisement")]
        public ItemData favoriteFood;
        [Min(1)] public int feedsToTame = 3;

        [Header("Production")]
        public ItemData product;
        [Tooltip("Minutes réelles entre deux productions quand elle est contente (2 fois plus lent sinon).")]
        public float productMinutes = 4f;
        [Tooltip("Le produit tombe par terre (œufs) au lieu d'être récolté sur l'animal (laine).")]
        public bool dropsProductOnGround = false;
        [Tooltip("Minutes réelles de bonne humeur après un repas.")]
        public float happyMinutes = 10f;

        [Header("Reproduction")]
        [Tooltip("Minutes réelles avant de pouvoir se reproduire à nouveau.")]
        public float breedCooldownMinutes = 6f;
        [Tooltip("Minutes réelles pour qu'un bébé devienne adulte.")]
        public float growUpMinutes = 10f;
        [Tooltip("Nombre maximum d'animaux apprivoisés de cette espèce autour d'un même enclos.")]
        public int maxPerPen = 8;

        [Header("Apparition")]
        public Biome spawnBiome = Biome.Prairie;
        public int herds = 3;
        public int perHerd = 3;
    }
}
