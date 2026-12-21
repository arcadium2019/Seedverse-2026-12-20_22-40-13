using Seedverse.Building;
using Seedverse.Core;
using Seedverse.Inventory;
using Seedverse.Player;
using Seedverse.Story;
using Seedverse.World;
using UnityEngine;

namespace Seedverse.UI
{
    /// <summary>Interface de jeu (prototype OnGUI) : viseur, barre d'outils, aide, messages, numéro d'instance.</summary>
    public class PrototypeHUD : MonoBehaviour
    {
        public PlayerInventory inventory;
        public PlayerInteractor interactor;
        public BuildingSystem building;
        public IslandGenerator generator;
        public SurvivalStats survival;
        public DayNightCycle dayNight;

        GUIStyle _big, _instance, _hint;

        void Awake()
        {
            if (inventory == null) inventory = FindAnyObjectByType<PlayerInventory>();
            if (interactor == null) interactor = FindAnyObjectByType<PlayerInteractor>();
            if (building == null) building = FindAnyObjectByType<BuildingSystem>();
            if (generator == null) generator = FindAnyObjectByType<IslandGenerator>();
            if (survival == null) survival = FindAnyObjectByType<SurvivalStats>();
            if (dayNight == null) dayNight = FindAnyObjectByType<DayNightCycle>();
        }

        void OnEnable() { if (inventory != null) inventory.OnItemAdded += OnItemAdded; }
        void OnDisable() { if (inventory != null) inventory.OnItemAdded -= OnItemAdded; }
        void OnItemAdded(ItemData item, int n) => Notifications.Push($"+{n} {item.displayName}");

        void OnGUI()
        {
            GUI.depth = 10;
            _big ??= new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            _hint ??= new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            _instance ??= new GUIStyle(GUI.skin.label) { fontSize = 14, normal = { textColor = new Color(1f, 0.3f, 0.9f) } };

            float cx = Screen.width / 2f, cy = Screen.height / 2f;
            bool playing = Cursor.lockState == CursorLockMode.Locked && !UIState.AnyOpen;

            if (!playing && !UIState.AnyOpen)
                GUI.Label(new Rect(cx - 300, cy - 20, 600, 40), "Clique pour jouer", _big);

            if (playing)
            {
                GUI.Label(new Rect(cx - 6, cy - 12, 12, 24), "+", _big);
                DrawTargetPrompt(cx, cy);
            }

            DrawHotbar();
            DrawSurvival();
            DrawNotifications();

            var story = StoryManager.Instance;
            if (story != null && story.Unread && !UIState.TerminalOpen && Mathf.Repeat(Time.time, 1.2f) < 0.9f)
                GUI.Label(new Rect(0, 70, Screen.width, 26), "<color=#FF4FD8>● Nouveau message sur le terminal</color>", new GUIStyle(_hint) { richText = true, fontSize = 16 });
            GlitchFX.Draw();

            if (generator != null)
                GUI.Label(new Rect(Screen.width - 260, Screen.height - 30, 250, 24), $"Instance #{generator.InstanceNumber:N0}", _instance);

            if (survival != null && survival.Fade > 0f)
            {
                GuiUtil.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.05f, 0.05f, 0.12f, survival.Fade));
                if (survival.Fade > 0.9f) GUI.Label(new Rect(0, cy - 20, Screen.width, 40), "Zzz...", _big);
            }
        }

        void DrawTargetPrompt(float cx, float cy)
        {
            if (building != null && building.IsActive)
            {
                string piece = building.Selected != null ? building.Selected.displayName : "aucune";
                string demolish = building.DemolishTarget != null ? $" · X : démolir {building.DemolishTarget.data.displayName}" : "";
                GUI.Label(new Rect(cx - 400, cy + 28, 800, 26), $"Construction : {piece}", _big);
                GUI.Label(new Rect(cx - 400, cy + 56, 800, 24),
                    $"Clic gauche : poser · R : tourner · Clic droit : choisir la pièce{demolish}", _hint);
                if (building.SelectedIsFence)
                    GUI.Label(new Rect(cx - 400, cy + 80, 800, 24), $"Accroche à une clôture : {building.FenceTurnText} (R pour changer)", _hint);
                if (!building.CurrentValid && !string.IsNullOrEmpty(building.BlockReason))
                    GUI.Label(new Rect(cx - 400, cy + 104, 800, 24), $"<color=#FF9AA2>{building.BlockReason}</color>", new GUIStyle(_hint) { richText = true });
                if (building.Selected != null && building.Selected.shape == BuildShape.Foundation)
                    GUI.Label(new Rect(cx - 400, cy + 80, 800, 24),
                        $"Hauteur : {building.HeightOffset:+0.00;-0.00;0} m · Flèches haut / bas ou Ctrl + molette", _hint);
                return;
            }
            if (interactor == null) return;
            if (interactor.CurrentBed != null)
            {
                GUI.Label(new Rect(cx - 300, cy + 28, 600, 30), "Lit · E pour dormir", _big);
                return;
            }
            if (interactor.CurrentTerminal != null)
            {
                GUI.Label(new Rect(cx - 300, cy + 28, 600, 30), "Terminal · E pour lire", _big);
                return;
            }
            if (interactor.CurrentGlitch != null)
            {
                GUI.Label(new Rect(cx - 300, cy + 28, 600, 30), $"{interactor.CurrentGlitch.label} · E pour examiner", _big);
                return;
            }
            if (interactor.CurrentPickup != null)
            {
                GUI.Label(new Rect(cx - 300, cy + 28, 600, 30), $"{interactor.CurrentPickup.item.displayName} · E ou clic pour ramasser", _big);
                return;
            }
            if (interactor.CurrentCreature != null)
            {
                GUI.Label(new Rect(cx - 400, cy + 28, 800, 30), interactor.CurrentCreature.PromptText(inventory.SelectedItem), _big);
                return;
            }
            if (interactor.CurrentGate != null)
            {
                GUI.Label(new Rect(cx - 300, cy + 28, 600, 30), $"{interactor.CurrentGate.label} · E pour {(interactor.CurrentGate.IsOpen ? "fermer" : "ouvrir")}", _big);
                return;
            }
            if (interactor.CurrentPlot != null)
            {
                GUI.Label(new Rect(cx - 400, cy + 28, 800, 30), interactor.CurrentPlot.StatusText(), _big);
                return;
            }
            if (interactor.CurrentChest != null)
            {
                GUI.Label(new Rect(cx - 300, cy + 28, 600, 30), "Coffre · E pour ouvrir", _big);
                return;
            }
            var target = interactor.CurrentTarget;
            if (target == null) return;
            string tool = target.preferredTool switch
            {
                ToolKind.Axe => " · Hache conseillée",
                ToolKind.Pickaxe => " · Pioche conseillée",
                _ => ""
            };
            GUI.Label(new Rect(cx - 300, cy + 28, 600, 30), $"{target.label} · Clic / E pour récolter", _big);
            GUI.Label(new Rect(cx - 300, cy + 56, 600, 24), $"{Mathf.RoundToInt(target.HealthRatio * 100)} %{tool}", _hint);
        }

        void DrawHotbar()
        {
            if (inventory == null) return;
            const float gap = 6f;
            float size = GuiUtil.SlotSize;
            int n = PlayerInventory.HotbarSize;
            float w = n * size + (n - 1) * gap;
            float x = (Screen.width - w) / 2f;
            float y = Screen.height - size - 20f;

            for (int i = 0; i < n; i++)
            {
                var r = new Rect(x + i * (size + gap), y, size, size);
                GuiUtil.DrawSlot(r, inventory.Slots[i], i == inventory.SelectedIndex);
                GUI.Label(new Rect(r.x + 4, r.y - 20, 20, 20), (i + 1).ToString(), _hint);
            }

            var selected = inventory.SelectedItem;
            if (selected != null)
                GUI.Label(new Rect(0, y - 46, Screen.width, 24),
                    selected.IsFood ? $"{selected.displayName} · Clic droit pour manger" : selected.displayName, _hint);
            if (!UIState.AnyOpen)
                GUI.Label(new Rect(0, Screen.height - 18, Screen.width, 18), "Tab : inventaire et fabrication · F6 : musique · F7 / F8 : volume", new GUIStyle(_hint) { fontSize = 12 });
        }

        void DrawSurvival()
        {
            if (dayNight != null)
                GUI.Label(new Rect(Screen.width - 220, 12, 200, 26), dayNight.ClockText,
                    new GUIStyle(_hint) { alignment = TextAnchor.MiddleRight, fontSize = 18 });
            if (survival == null) return;
            DrawBar(new Rect(16, 16, 200, 18), "Faim", survival.Hunger / SurvivalStats.Max, new Color(1f, 0.65f, 0.45f));
            DrawBar(new Rect(16, 40, 200, 18), "Énergie", survival.Energy / SurvivalStats.Max, new Color(0.55f, 0.75f, 1f));
        }

        void DrawBar(Rect r, string label, float ratio, Color color)
        {
            GuiUtil.Fill(r, new Color(0, 0, 0, 0.45f));
            var fill = new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(ratio), r.height - 4);
            GuiUtil.Fill(fill, ratio < 0.15f ? new Color(1f, 0.35f, 0.4f) : color);
            GUI.Label(new Rect(r.x + 6, r.y - 2, r.width, r.height + 4), $"{label} {Mathf.CeilToInt(ratio * 100)}",
                new GUIStyle(_hint) { alignment = TextAnchor.MiddleLeft, fontSize = 12 });
        }

        void DrawNotifications()
        {
            Notifications.Cleanup();
            float y = Screen.height * 0.35f;
            var style = new GUIStyle(GUI.skin.label) { fontSize = 18, normal = { textColor = Color.white } };
            foreach (var entry in Notifications.Entries)
            {
                float age = Time.time - entry.time;
                var c = Color.white;
                c.a = Mathf.Clamp01((Notifications.Duration - age) / 0.6f);
                var old = GUI.color;
                GUI.color = c;
                GUI.Label(new Rect(24, y, 500, 26), entry.text, style);
                GUI.color = old;
                y += 26;
            }
        }
    }
}
