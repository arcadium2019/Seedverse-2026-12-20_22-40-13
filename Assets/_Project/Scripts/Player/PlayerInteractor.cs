using Seedverse.Building;
using Seedverse.Core;
using Seedverse.Creatures;
using Seedverse.Data;
using Seedverse.Farming;
using Seedverse.Story;
using Seedverse.Harvesting;
using Seedverse.Inventory;
using Seedverse.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Seedverse.Player
{
    /// <summary>Vise ce qui est devant le joueur : récolte (clic gauche ou E) et ouverture des coffres (E).</summary>
    public class PlayerInteractor : MonoBehaviour
    {
        public Camera viewCamera;
        public PlayerInventory inventory;
        public InventoryScreen inventoryScreen;
        public SurvivalStats survival;
        public GameDatabase database;
        public float reach = 3.5f;

        public Harvestable CurrentTarget { get; private set; }
        public StorageChest CurrentChest { get; private set; }
        public Bed CurrentBed { get; private set; }
        public FarmPlot CurrentPlot { get; private set; }
        public Creature CurrentCreature { get; private set; }
        public FenceGate CurrentGate { get; private set; }
        public WorldPickup CurrentPickup { get; private set; }
        public Terminal CurrentTerminal { get; private set; }
        public GlitchObject CurrentGlitch { get; private set; }

        void Awake()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            if (inventory == null) inventory = GetComponent<PlayerInventory>();
            if (survival == null) survival = GetComponent<SurvivalStats>();
        }

        void Start()
        {
            if (inventoryScreen == null) inventoryScreen = FindAnyObjectByType<InventoryScreen>();
        }

        void Update()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            CurrentTarget = null;
            CurrentChest = null;
            CurrentBed = null;
            CurrentPlot = null;
            CurrentCreature = null;
            CurrentGate = null;
            CurrentPickup = null;
            CurrentTerminal = null;
            CurrentGlitch = null;
            if (mouse == null || kb == null || viewCamera == null || UIState.AnyOpen) return;

            // Premier clic : capture la souris dans la fenêtre de jeu.
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (mouse.leftButton.wasPressedThisFrame) UIState.LockCursor();
                return;
            }

            var ray = new Ray(viewCamera.transform.position, viewCamera.transform.forward);
            if (Physics.Raycast(ray, out var hit, reach, ~0, QueryTriggerInteraction.Ignore))
            {
                var h = hit.collider.GetComponentInParent<Harvestable>();
                if (h != null && h.IsAvailable) CurrentTarget = h;
                CurrentChest = hit.collider.GetComponentInParent<StorageChest>();
                CurrentBed = hit.collider.GetComponentInParent<Bed>();
                CurrentPlot = hit.collider.GetComponentInParent<FarmPlot>();
                CurrentCreature = hit.collider.GetComponentInParent<Creature>();
                CurrentGate = hit.collider.GetComponentInParent<FenceGate>();
                CurrentPickup = hit.collider.GetComponentInParent<WorldPickup>();
                CurrentTerminal = hit.collider.GetComponentInParent<Terminal>();
                CurrentGlitch = hit.collider.GetComponentInParent<GlitchObject>();
            }

            if (survival != null && survival.IsSleeping) return;

            if (CurrentBed != null && kb.eKey.wasPressedThisFrame && !UIState.ClickConsumed && survival != null)
            {
                survival.SleepInBed(CurrentBed.SpawnPosition);
                return;
            }

            if (CurrentPickup != null && !UIState.ClickConsumed && (kb.eKey.wasPressedThisFrame || mouse.leftButton.wasPressedThisFrame))
            {
                CurrentPickup.PickUp(inventory);
                return;
            }

            if (kb.eKey.wasPressedThisFrame && !UIState.ClickConsumed)
            {
                if (CurrentTerminal != null && TerminalScreen.Instance != null) { TerminalScreen.Instance.Open(); return; }
                if (CurrentGlitch != null) { CurrentGlitch.Examine(); return; }
                if (CurrentCreature != null) { CurrentCreature.Interact(inventory); return; }
                if (CurrentPlot != null) { UsePlot(CurrentPlot); return; }
                if (CurrentGate != null) { CurrentGate.Toggle(transform.position); return; }
            }

            // Clic droit avec de la nourriture en main : manger.
            var held = inventory.SelectedItem;
            if (held != null && held.IsFood && mouse.rightButton.wasPressedThisFrame && survival != null)
                survival.Eat(held);

            if (CurrentChest != null && kb.eKey.wasPressedThisFrame && !UIState.ClickConsumed && inventoryScreen != null)
            {
                inventoryScreen.Open(CurrentChest);
                return;
            }

            // Avec le marteau en main, le clic gauche sert à construire.
            if (inventory.SelectedTool == ToolKind.Hammer) return;

            if (CurrentTarget != null && !UIState.ClickConsumed &&
                (mouse.leftButton.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
                CurrentTarget.Hit(inventory, inventory.SelectedTool);
        }
    
        void UsePlot(FarmPlot plot)
        {
            var held = inventory.SelectedItem;
            if (plot.IsRipe) { plot.Harvest(inventory); return; }
            if (plot.IsEmpty)
            {
                var crop = held != null && database != null ? database.FindCropBySeed(held) : null;
                if (crop != null) plot.Plant(crop, inventory);
                else Notifications.Push("Prends des graines en main pour planter");
                return;
            }
            if (held != null && held.tool == ToolKind.WateringCan) plot.Water();
            else Notifications.Push(plot.StatusText());
        }
    }
}
