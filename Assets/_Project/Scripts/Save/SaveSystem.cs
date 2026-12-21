using System.Collections.Generic;
using System.IO;
using Seedverse.Building;
using Seedverse.Core;
using Seedverse.Creatures;
using Seedverse.Farming;
using Seedverse.Data;
using Seedverse.Inventory;
using Seedverse.Player;
using Seedverse.Story;
using Seedverse.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Seedverse.Save
{
    /// <summary>
    /// Sauvegarde automatique : toutes les 2 minutes, après chaque nuit, en quittant, et avec F5.
    /// Au lancement, la partie sauvegardée est rechargée (même île grâce à la graine).
    /// </summary>
    public class SaveSystem : MonoBehaviour
    {
        public const string FileName = "seedverse_save.json";
        public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

        public GameDatabase database;
        public IslandGenerator generator;
        public FirstPersonController player;
        public PlayerInventory inventory;
        public SurvivalStats survival;
        public DayNightCycle dayNight;
        public float autosaveSeconds = 120f;

        float _nextAutosave;
        bool _ready;

        void Start()
        {
            SaveData data = ReadFile();
            generator.seed = data != null ? data.seed : 0;
            generator.Generate();
            if (data != null) Apply(data);
            var story = StoryManager.Instance;
            if (story != null)
            {
                if (data != null) story.Restore(data.storyCompleted, data.storyLogs, data.storyGlitches, data.storyPlanted, data.storySlept, data.storyDuplicateDone, data.storyUnread);
                else story.StartNew();
            }
            Notifications.Push(data != null ? "Partie chargée" : $"Nouvelle simulation : instance #{generator.InstanceNumber:N0}");

            if (survival != null) survival.OnWokeUp += Save;
            _nextAutosave = Time.time + autosaveSeconds;
            _ready = true;
        }

        void Update()
        {
            if (!_ready) return;
            var kb = Keyboard.current;
            if (kb != null && kb.f5Key.wasPressedThisFrame) { Save(); Notifications.Push("Partie sauvegardée"); }
            if (Time.time >= _nextAutosave) { Save(); _nextAutosave = Time.time + autosaveSeconds; }
        }

        void OnApplicationQuit()
        {
            if (_ready) Save();
        }

        // ---------- Écriture ----------

        public void Save()
        {
            if (survival != null && survival.IsSleeping) return;
            var data = new SaveData
            {
                seed = generator.InstanceNumber,
                day = dayNight != null ? dayNight.Day : 1,
                hour = dayNight != null ? dayNight.Hour : 8f,
                playerPosition = player.transform.position,
                playerYaw = player.Yaw,
                spawnPoint = player.SpawnPoint,
                hunger = survival != null ? survival.Hunger : 100f,
                energy = survival != null ? survival.Energy : 100f,
                selectedSlot = inventory.SelectedIndex,
                inventory = SaveSlots(inventory),
            };

            foreach (var piece in FindObjectsByType<BuildPiece>(FindObjectsSortMode.None))
            {
                if (piece.data == null) continue;
                var p = new PieceSave
                {
                    pieceId = piece.data.id,
                    position = piece.transform.position,
                    rotation = piece.transform.rotation,
                };
                var chest = piece.GetComponent<StorageChest>();
                if (chest != null) p.chest = SaveSlots(chest);
                var plot = piece.GetComponent<FarmPlot>();
                if (plot != null && plot.Crop != null)
                {
                    p.cropId = plot.Crop.id;
                    p.cropGrowth = plot.Growth;
                    p.cropWatered = plot.Watered;
                }
                data.pieces.Add(p);
            }

            // Seuls les animaux apprivoisés sont sauvegardés ; les sauvages réapparaissent avec l'île.
            foreach (var c in Creature.All)
            {
                if (!c.tamed || c.data == null) continue;
                data.creatures.Add(new CreatureSave
                {
                    creatureId = c.data.id,
                    position = c.transform.position,
                    home = c.home,
                    following = c.following,
                    happySeconds = c.happySeconds,
                    productReady = c.productReady,
                    productTimer = c.productTimer,
                    age = c.age,
                    breedCooldown = c.breedCooldown,
                });
            }

            var st = StoryManager.Instance;
            if (st != null)
            {
                data.storyCompleted = st.CompletedIds;
                data.storyLogs = new List<string>(st.Logs);
                data.storyGlitches = st.GlitchIds;
                data.storyPlanted = st.Planted;
                data.storySlept = st.Slept;
                data.storyDuplicateDone = st.DuplicateDone;
                data.storyUnread = st.Unread;
            }

            foreach (var pickup in WorldPickup.All)
            {
                if (pickup == null || pickup.item == null) continue;
                data.pickups.Add(new PickupSave { itemId = pickup.item.id, count = pickup.count, position = pickup.transform.position - Vector3.up * 0.16f });
            }

            try
            {
                File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
            }
            catch (IOException e)
            {
                Debug.LogError($"Seedverse : sauvegarde impossible ({e.Message})");
            }
        }

        static List<SlotSave> SaveSlots(Container container)
        {
            var list = new List<SlotSave>();
            var slots = container.Slots;
            for (int i = 0; i < slots.Length; i++)
                if (!slots[i].IsEmpty)
                    list.Add(new SlotSave { index = i, itemId = slots[i].item.id, count = slots[i].count });
            return list;
        }

        // ---------- Lecture ----------

        static SaveData ReadFile()
        {
            if (!File.Exists(SavePath)) return null;
            try
            {
                return JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"Seedverse : sauvegarde illisible, nouvelle partie ({e.Message})");
                return null;
            }
        }

        void Apply(SaveData data)
        {
            if (dayNight != null) dayNight.SetTime(data.day, data.hour);
            if (survival != null)
            {
                survival.Hunger = data.hunger;
                survival.Energy = Mathf.Max(data.energy, 20f);
            }

            LoadSlots(inventory, data.inventory);
            inventory.Select(data.selectedSlot);

            foreach (var p in data.pieces)
            {
                var pieceData = database.FindPiece(p.pieceId);
                if (pieceData == null) continue;
                // Pièce chargée : remboursement à 50 % si on la démolit.
                var piece = BuildingSystem.Spawn(pieceData, p.position, p.rotation, -9999f);
                var chest = piece.GetComponent<StorageChest>();
                if (chest != null) LoadSlots(chest, p.chest);
                var plot = piece.GetComponent<FarmPlot>();
                if (plot != null && !string.IsNullOrEmpty(p.cropId))
                    plot.Restore(database.FindCrop(p.cropId), p.cropGrowth, p.cropWatered);
            }

            if (data.creatures != null)
            {
                foreach (var cs in data.creatures)
                {
                    var cd = database.FindCreature(cs.creatureId);
                    if (cd == null) continue;
                    var c = CreatureFactory.Spawn(cd, cs.position);
                    c.tamed = true;
                    c.feedCount = cd.feedsToTame;
                    c.home = cs.home;
                    c.following = cs.following;
                    c.happySeconds = cs.happySeconds;
                    c.productReady = cs.productReady;
                    c.productTimer = cs.productTimer;
                    c.age = cs.age;
                    c.breedCooldown = cs.breedCooldown;
                }
            }

            if (data.pickups != null)
            {
                foreach (var ps in data.pickups)
                {
                    var item = database.FindItem(ps.itemId);
                    if (item != null) WorldPickup.Spawn(item, ps.position, Mathf.Max(1, ps.count));
                }
            }

            player.SetSpawnPoint(data.spawnPoint);
            player.Teleport(data.playerPosition + Vector3.up * 0.1f, data.playerYaw);
        }

        void LoadSlots(Container container, List<SlotSave> saved)
        {
            var slots = container.Slots;
            foreach (var s in slots) s.Clear();
            foreach (var s in saved)
            {
                var item = database.FindItem(s.itemId);
                if (item == null || s.index < 0 || s.index >= slots.Length) continue;
                slots[s.index].item = item;
                slots[s.index].count = s.count;
            }
            container.NotifyChanged();
        }
    }
}
