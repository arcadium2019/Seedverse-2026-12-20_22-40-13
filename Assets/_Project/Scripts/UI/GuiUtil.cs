using Seedverse.Inventory;
using UnityEngine;

namespace Seedverse.UI
{
    /// <summary>Dessin commun des cases d'objets (prototype OnGUI, remplacé à l'étape 6).</summary>
    public static class GuiUtil
    {
        public const float SlotSize = 58f;
        static GUIStyle _small, _count, _title, _text;

        public static GUIStyle Small => _small ??= new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.UpperLeft, wordWrap = true, normal = { textColor = new Color(0.15f, 0.15f, 0.2f) } };
        public static GUIStyle CountStyle => _count ??= new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight, normal = { textColor = Color.white } };
        public static GUIStyle Title => _title ??= new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
        public static GUIStyle Text => _text ??= new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, normal = { textColor = Color.white } };

        public static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        public static void DrawSlot(Rect r, ItemStack stack, bool selected, bool highlighted = false)
        {
            Fill(r, selected ? new Color(1f, 0.85f, 0.35f, 0.95f) : new Color(0f, 0f, 0f, 0.45f));
            var inner = new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6);
            Fill(inner, highlighted ? new Color(1f, 1f, 1f, 0.35f) : new Color(1f, 1f, 1f, 0.15f));
            if (stack == null || stack.IsEmpty) return;
            DrawItem(inner, stack.item, stack.count);
        }

        public static void DrawItem(Rect r, ItemData item, int count)
        {
            var icon = new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 12);
            Fill(icon, item.color);
            GUI.Label(new Rect(icon.x + 2, icon.y + 1, icon.width, icon.height), item.displayName, Small);
            if (count > 1) GUI.Label(new Rect(r.x, r.y, r.width - 3, r.height - 1), count.ToString(), CountStyle);
        }
    }
}
