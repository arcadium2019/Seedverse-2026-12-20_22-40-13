using Seedverse.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Seedverse.Inventory
{
    /// <summary>
    /// Inventaire du joueur : les 8 premières cases forment la barre d'outils (touches 1 à 8 ou molette),
    /// les suivantes le sac.
    /// </summary>
    public class PlayerInventory : Container
    {
        public const int HotbarSize = 8;
        public int SelectedIndex { get; private set; }
        public ItemStack SelectedStack => Slots[SelectedIndex];
        public ItemData SelectedItem => SelectedStack.IsEmpty ? null : SelectedStack.item;
        public ToolKind SelectedTool => SelectedItem != null ? SelectedItem.tool : ToolKind.None;

        void Reset()
        {
            containerName = "Sac";
            slotCount = 32;
        }

        void Awake()
        {
            containerName = "Sac";
            slotCount = Mathf.Max(slotCount, 32);
        }

        void Update()
        {
            if (UIState.AnyOpen) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            var digits = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key,
                                 kb.digit5Key, kb.digit6Key, kb.digit7Key, kb.digit8Key };
            for (int i = 0; i < digits.Length; i++)
                if (digits[i].wasPressedThisFrame) Select(i);

            float scroll = kb.ctrlKey.isPressed ? 0f : mouse.scroll.ReadValue().y; // Ctrl + molette = hauteur des fondations
            if (scroll > 0.1f) Select((SelectedIndex + HotbarSize - 1) % HotbarSize);
            else if (scroll < -0.1f) Select((SelectedIndex + 1) % HotbarSize);
        }

        public void Select(int index)
        {
            SelectedIndex = Mathf.Clamp(index, 0, HotbarSize - 1);
            NotifyChanged();
        }
    }
}
