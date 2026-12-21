using Seedverse.Building;
using Seedverse.Core;
using Seedverse.Data;
using Seedverse.Inventory;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Seedverse.UI
{
    /// <summary>
    /// Écran d'inventaire (Tab) : sac, barre d'outils, fabrication, et coffre ouvert.
    /// Glisser-déposer une case pour la déplacer ou l'échanger.
    /// </summary>
    public class InventoryScreen : MonoBehaviour
    {
        public PlayerInventory inventory;
        public CraftingSystem crafting;
        public GameDatabase database;

        StorageChest _chest;
        int _openedFrame = -1;
        Vector2 _recipeScroll;

        // Glisser-déposer
        Container _dragFrom;
        int _dragIndex = -1;
        Container _hoverContainer;
        int _hoverIndex = -1;

        const int Columns = 8;
        const float Gap = 6f;

        void Start()
        {
            if (inventory == null) inventory = FindAnyObjectByType<PlayerInventory>();
            if (crafting == null) crafting = FindAnyObjectByType<CraftingSystem>();
        }

        public void Open(StorageChest chest)
        {
            _chest = chest;
            _openedFrame = Time.frameCount;
            UIState.SetInventory(true);
        }

        public void Close()
        {
            _chest = null;
            _dragFrom = null;
            UIState.SetInventory(false);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (UIState.InventoryOpen)
            {
                if (Time.frameCount == _openedFrame) return;
                if (kb.tabKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || (_chest != null && kb.eKey.wasPressedThisFrame))
                    Close();
            }
            else if (!UIState.BuildMenuOpen && kb.tabKey.wasPressedThisFrame)
            {
                Open(null);
            }
        }

        void OnGUI()
        {
            if (!UIState.InventoryOpen || inventory == null) return;
            GUI.depth = 0;
            var e = Event.current;
            _hoverContainer = null;
            _hoverIndex = -1;

            float gridW = Columns * GuiUtil.SlotSize + (Columns - 1) * Gap;
            float craftW = 300f;
            float panelW = gridW + craftW + 60f;
            int bagRows = (inventory.Slots.Length - PlayerInventory.HotbarSize + Columns - 1) / Columns;
            int chestRows = _chest != null ? (_chest.Slots.Length + Columns - 1) / Columns : 0;
            float rowH = GuiUtil.SlotSize + Gap;
            float panelH = 90f + (bagRows + 1) * rowH + 40f + (chestRows > 0 ? chestRows * rowH + 50f : 0f);
            panelH = Mathf.Max(panelH, 420f);
            var panel = new Rect((Screen.width - panelW) / 2f, (Screen.height - panelH) / 2f, panelW, panelH);

            GuiUtil.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.35f));
            GuiUtil.Fill(panel, new Color(0.20f, 0.22f, 0.30f, 0.92f));

            float x = panel.x + 20f;
            float y = panel.y + 16f;

            if (_chest != null)
            {
                GUI.Label(new Rect(x, y, gridW, 30), "Coffre", GuiUtil.Title);
                y += 34f;
                y = DrawGrid(_chest, 0, _chest.Slots.Length, x, y, -1);
                y += 16f;
            }

            GUI.Label(new Rect(x, y, gridW, 30), "Sac", GuiUtil.Title);
            y += 34f;
            y = DrawGrid(inventory, PlayerInventory.HotbarSize, inventory.Slots.Length, x, y, -1);
            y += 10f;
            GUI.Label(new Rect(x, y, gridW, 24), "Barre d'outils (touches 1 à 8)", GuiUtil.Text);
            y += 26f;
            DrawGrid(inventory, 0, PlayerInventory.HotbarSize, x, y, inventory.SelectedIndex);

            DrawCrafting(new Rect(panel.x + gridW + 40f, panel.y + 16f, craftW, panel.height - 32f));

            GUI.Label(new Rect(panel.x, panel.yMax + 6, panel.width, 24),
                "Glisse une case pour la déplacer · Tab ou Échap pour fermer", GuiUtil.Text);

            HandleDrag(e);
        }

        float DrawGrid(Container container, int from, int to, float x, float y, int selected)
        {
            var e = Event.current;
            int col = 0;
            float rowY = y;
            for (int i = from; i < to; i++)
            {
                var r = new Rect(x + col * (GuiUtil.SlotSize + Gap), rowY, GuiUtil.SlotSize, GuiUtil.SlotSize);
                bool hover = r.Contains(e.mousePosition);
                if (hover) { _hoverContainer = container; _hoverIndex = i; }
                bool dragged = _dragFrom == container && _dragIndex == i;
                GuiUtil.DrawSlot(r, dragged ? null : container.Slots[i], i == selected, hover);

                if (hover && e.type == EventType.MouseDown && e.button == 0 && !container.Slots[i].IsEmpty)
                {
                    _dragFrom = container;
                    _dragIndex = i;
                    e.Use();
                }

                col++;
                if (col >= Columns) { col = 0; rowY += GuiUtil.SlotSize + Gap; }
            }
            if (col != 0) rowY += GuiUtil.SlotSize + Gap;
            return rowY;
        }

        void HandleDrag(Event e)
        {
            if (_dragFrom == null) return;
            var stack = _dragFrom.Slots[_dragIndex];
            if (!stack.IsEmpty)
            {
                var r = new Rect(e.mousePosition.x - GuiUtil.SlotSize / 2, e.mousePosition.y - GuiUtil.SlotSize / 2, GuiUtil.SlotSize, GuiUtil.SlotSize);
                GuiUtil.DrawItem(r, stack.item, stack.count);
            }
            if (e.type == EventType.MouseUp)
            {
                if (_hoverContainer != null) Container.MoveOrSwap(_dragFrom, _dragIndex, _hoverContainer, _hoverIndex);
                _dragFrom = null;
                _dragIndex = -1;
                e.Use();
            }
        }

        void DrawCrafting(Rect area)
        {
            GUI.Label(new Rect(area.x, area.y, area.width, 30), "Fabrication", GuiUtil.Title);
            if (database == null || crafting == null) return;

            float itemH = 92f;
            var view = new Rect(area.x, area.y + 34, area.width, area.height - 34);
            var content = new Rect(0, 0, area.width - 20, database.recipes.Count * (itemH + 8));
            _recipeScroll = GUI.BeginScrollView(view, _recipeScroll, content);
            float y = 0;
            foreach (var recipe in database.recipes)
            {
                if (recipe == null || recipe.result == null) continue;
                var box = new Rect(0, y, content.width, itemH);
                GuiUtil.Fill(box, new Color(1, 1, 1, 0.08f));
                GuiUtil.Fill(new Rect(box.x + 8, box.y + 8, 40, 40), recipe.result.color);
                GUI.Label(new Rect(box.x + 56, box.y + 6, box.width - 60, 24), recipe.displayName, GuiUtil.Text);

                string needs = "";
                foreach (var ing in recipe.ingredients)
                {
                    if (ing.item == null) continue;
                    int have = inventory.Count(ing.item);
                    string color = have >= ing.amount ? "#9BF5A6" : "#FF9AA2";
                    needs += $"<color={color}>{ing.item.displayName} {have}/{ing.amount}</color>   ";
                }
                var rich = new GUIStyle(GuiUtil.Text) { richText = true, fontSize = 13 };
                GUI.Label(new Rect(box.x + 56, box.y + 30, box.width - 60, 24), needs, rich);

                bool can = crafting.CanCraft(recipe);
                GUI.enabled = can;
                if (GUI.Button(new Rect(box.x + 56, box.y + 56, 110, 28), "Fabriquer"))
                {
                    if (crafting.Craft(recipe)) Notifications.Push($"{recipe.result.displayName} fabriqué(e)");
                }
                GUI.enabled = true;
                y += itemH + 8;
            }
            GUI.EndScrollView();
        }
    }
}
