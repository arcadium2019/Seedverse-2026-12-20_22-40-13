using Seedverse.Inventory;
using UnityEngine;

namespace Seedverse.Farming
{
    /// <summary>Une culture : graine plantée, temps de pousse, récolte. Éditable sans code.</summary>
    [CreateAssetMenu(menuName = "Seedverse/Crop", fileName = "NewCrop")]
    public class CropData : ScriptableObject
    {
        public string id = "crop";
        public string displayName = "Culture";
        public ItemData seed;
        public ItemData product;
        [Min(1)] public int productCount = 3;
        [Min(0)] public int seedsReturned = 1;
        [Tooltip("Minutes réelles pour pousser sans arrosage (arrosé = 2 fois plus vite).")]
        public float growMinutes = 6f;
        public Color sproutColor = new(0.45f, 0.80f, 0.40f);
        public Color ripeColor = new(1f, 0.6f, 0.2f);
    }
}
