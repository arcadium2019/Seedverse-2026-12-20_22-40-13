using System;
using System.Collections.Generic;
using UnityEngine;

namespace Seedverse.Save
{
    [Serializable]
    public class SlotSave
    {
        public int index;
        public string itemId;
        public int count;
    }

    [Serializable]
    public class PieceSave
    {
        public string pieceId;
        public Vector3 position;
        public Quaternion rotation;
        public List<SlotSave> chest = new();
        // Parcelle
        public string cropId;
        public float cropGrowth;
        public bool cropWatered;
    }

    [Serializable]
    public class PickupSave
    {
        public string itemId;
        public int count;
        public Vector3 position;
    }

    [Serializable]
    public class CreatureSave
    {
        public string creatureId;
        public Vector3 position;
        public Vector3 home;
        public bool following;
        public float happySeconds;
        public int productReady;
        public float productTimer;
        public float age;
        public float breedCooldown;
    }

    /// <summary>Tout ce qui est écrit dans le fichier de sauvegarde (JSON).</summary>
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public int seed;
        public int day = 1;
        public float hour = 8f;

        public Vector3 playerPosition;
        public float playerYaw;
        public Vector3 spawnPoint;
        public float hunger = 100f;
        public float energy = 100f;
        public int selectedSlot;
        public List<SlotSave> inventory = new();
        public List<PieceSave> pieces = new();
        public List<CreatureSave> creatures = new();
        public List<PickupSave> pickups = new();

        // Histoire (étape 5)
        public List<string> storyCompleted = new();
        public List<string> storyLogs = new();
        public List<string> storyGlitches = new();
        public int storyPlanted;
        public int storySlept;
        public bool storyDuplicateDone;
        public bool storyUnread;
    }
}
