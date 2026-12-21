using Seedverse.Building;
using Seedverse.Core;
using Seedverse.Data;
using Seedverse.Inventory;
using UnityEngine;

namespace Seedverse.UI
{
    /// <summary>Menu des pièces de construction (clic droit avec le marteau en main).</summary>
    public class BuildMenuUI : MonoBehaviour
    {
        public BuildingSystem building;
        public PlayerInventory inventory;
        public GameDatabase database;

        void Start()
        {
            if (building == null) building = FindAnyObjectByType<BuildingSystem>();
            if (inventory == null) inventory = FindAnyObjectByType<PlayerInventory>();
        }

        void OnGUI()
        {
            if (!UIState.BuildMenuOpen || database == null || building == null) return;
            GUI.depth = 0;

            const float cardW = 170f, cardH = 120f, gap = 12f;
            int n = database.buildPieces.Count;
            const int perRow = 5;
            int cols = Mathf.Min(n, perRow);
            int rows = (n + perRow - 1) / perRow;
            float w = cols * cardW + (cols - 1) * gap + 40f;
            float h = rows * (cardH + gap) + 90f;
            var panel = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            GuiUtil.Fill(panel, new Color(0.20f, 0.22f, 0.30f, 0.92f));
            GUI.Label(new Rect(panel.x + 20, panel.y + 12, w, 30), "Choisis une pièce", GuiUtil.Title);

            var rich = new GUIStyle(GuiUtil.Text) { richText = true, fontSize = 13 };
            for (int i = 0; i < n; i++)
            {
                var piece = database.buildPieces[i];
                if (piece == null) continue;
                var r = new Rect(panel.x + 20 + (i % perRow) * (cardW + gap), panel.y + 50 + (i / perRow) * (cardH + gap), cardW, cardH);
                bool selected = building.Selected == piece;
                GuiUtil.Fill(r, selected ? new Color(1f, 0.85f, 0.35f, 0.5f) : new Color(1, 1, 1, 0.1f));
                GuiUtil.Fill(new Rect(r.x + 8, r.y + 8, 28, 28), piece.color);
                GUI.Label(new Rect(r.x + 42, r.y + 10, r.width - 46, 24), piece.displayName, GuiUtil.Text);

                string cost = "";
                foreach (var c in piece.cost)
                {
                    if (c.item == null) continue;
                    int have = inventory != null ? inventory.Count(c.item) : 0;
                    string color = have >= c.amount ? "#9BF5A6" : "#FF9AA2";
                    cost += $"<color={color}>{c.item.displayName} {c.amount}</color>\n";
                }
                GUI.Label(new Rect(r.x + 10, r.y + 42, r.width - 20, r.height - 46), cost, rich);

                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    building.Select(piece);
                    UIState.SetBuildMenu(false);
                }
            }
            GUI.Label(new Rect(panel.x + 20, panel.yMax - 30, w, 24), "Clique sur une pièce · clic droit pour fermer", GuiUtil.Text);
        }
    }
}
