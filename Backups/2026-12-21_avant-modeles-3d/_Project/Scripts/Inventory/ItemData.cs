using UnityEngine;

namespace Seedverse.Inventory
{
    public enum ToolKind { None, Axe, Pickaxe, Hammer, WateringCan }

    /// <summary>Définition d'un objet (ressource ou outil). Éditable sans code.</summary>
    [CreateAssetMenu(menuName = "Seedverse/Item", fileName = "NewItem")]
    public class ItemData : ScriptableObject
    {
        public string id = "item";
        public string displayName = "Objet";
        public Color color = Color.white;
        [Min(1)] public int maxStack = 999;
        [Tooltip("Outil : hache, pioche ou marteau. None pour une ressource.")]
        public ToolKind tool = ToolKind.None;

        [Tooltip("Points de faim rendus en mangeant (0 = pas comestible).")]
        [Min(0)] public int foodValue = 0;

        public bool IsTool => tool != ToolKind.None;
        public bool IsFood => foodValue > 0;

        public static ItemData CreateRuntime(string id, string name, Color color, ToolKind tool = ToolKind.None)
        {
            var item = CreateInstance<ItemData>();
            item.id = id;
            item.displayName = name;
            item.color = color;
            item.tool = tool;
            item.maxStack = tool == ToolKind.None ? 999 : 1;
            item.name = name;
            return item;
        }
    }
}
