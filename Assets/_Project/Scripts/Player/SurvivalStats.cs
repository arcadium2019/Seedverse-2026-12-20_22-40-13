using System;
using System.Collections;
using Seedverse.Core;
using Seedverse.Inventory;
using Seedverse.Sound;
using UnityEngine;

namespace Seedverse.Player
{
    /// <summary>
    /// Survie légère : faim et énergie. À zéro de faim, on avance plus lentement (pas de mort).
    /// À zéro d'énergie, on s'évanouit : réveil au lit (ou au départ) le matin, en perdant un quart
    /// des ressources transportées (jamais les outils, jamais la base).
    /// </summary>
    public class SurvivalStats : MonoBehaviour
    {
        public const float Max = 100f;

        [Tooltip("Minutes réelles pour passer de 100 à 0 de faim.")]
        public float hungerMinutes = 24f;
        [Tooltip("Minutes réelles pour passer de 100 à 0 d'énergie.")]
        public float energyMinutes = 30f;
        public float slowMultiplier = 0.6f;
        public float wakeUpHour = 6.5f;

        public FirstPersonController controller;
        public PlayerInventory inventory;
        public DayNightCycle dayNight;

        public float Hunger { get; set; } = Max;
        public float Energy { get; set; } = Max;
        public bool IsSleeping { get; private set; }
        /// <summary>Opacité de l'écran noir pendant le sommeil (0 à 1), lue par l'interface.</summary>
        public float Fade { get; private set; }

        /// <summary>Appelé après chaque nuit (pour sauvegarder).</summary>
        public event Action OnWokeUp;

        void Awake()
        {
            if (controller == null) controller = GetComponent<FirstPersonController>();
            if (inventory == null) inventory = GetComponent<PlayerInventory>();
        }

        void Start()
        {
            if (dayNight == null) dayNight = FindAnyObjectByType<DayNightCycle>();
        }

        void Update()
        {
            if (IsSleeping) return;
            Hunger = Mathf.Max(0f, Hunger - Max / (hungerMinutes * 60f) * Time.deltaTime);
            Energy = Mathf.Max(0f, Energy - Max / (energyMinutes * 60f) * Time.deltaTime);

            bool slow = Hunger <= 0f || Energy < 10f;
            controller.SpeedMultiplier = slow ? slowMultiplier : 1f;

            if (Energy <= 0f) StartCoroutine(SleepRoutine(fainted: true));
        }

        public bool Eat(ItemData food)
        {
            if (food == null || !food.IsFood) return false;
            if (Hunger >= Max - 1f) { Notifications.Push("Tu n'as pas faim"); return false; }
            if (!inventory.TryRemove(food, 1)) return false;
            Hunger = Mathf.Min(Max, Hunger + food.foodValue);
            Notifications.Push($"Miam ! +{food.foodValue} faim");
            Sfx.Play("eat", 0.7f);
            return true;
        }

        public bool CanSleepNow => dayNight == null || dayNight.Hour >= 18f || dayNight.Hour < 6f || Energy < 40f;

        /// <summary>Dormir dans un lit : la nuit passe, l'énergie revient, le lit devient le point de réapparition.</summary>
        public void SleepInBed(Vector3 bedSpawn)
        {
            if (IsSleeping) return;
            if (!CanSleepNow) { Notifications.Push("Tu n'as pas sommeil. Reviens le soir (après 18h)."); return; }
            controller.SetSpawnPoint(bedSpawn);
            Story.StoryManager.Instance?.OnSlept();
            StartCoroutine(SleepRoutine(fainted: false));
        }

        IEnumerator SleepRoutine(bool fainted)
        {
            IsSleeping = true;
            UIState.SetInventory(false);
            UIState.SetBuildMenu(false);
            controller.enabled = false;

            for (float t = 0; t < 1f; t += Time.deltaTime / 1.2f) { Fade = t; yield return null; }
            Fade = 1f;

            if (dayNight != null) dayNight.SkipTo(wakeUpHour);
            Energy = Max;
            Hunger = Mathf.Max(0f, Hunger - 10f);

            if (fainted)
            {
                controller.RespawnAtSpawn();
                LoseCarriedResources();
            }

            yield return new WaitForSeconds(0.8f);
            controller.enabled = true;
            for (float t = 1f; t > 0f; t -= Time.deltaTime / 1.2f) { Fade = t; yield return null; }
            Fade = 0f;
            IsSleeping = false;

            Notifications.Push(fainted ? "Tu t'es évanoui... Tu as perdu une partie de tes ressources." : "Bien dormi ! Énergie au maximum.");
            OnWokeUp?.Invoke();
        }

        void LoseCarriedResources()
        {
            foreach (var slot in inventory.Slots)
            {
                if (slot.IsEmpty || slot.item.IsTool) continue;
                int lost = Mathf.FloorToInt(slot.count * 0.25f);
                slot.count -= lost;
                if (slot.count <= 0) slot.Clear();
            }
            inventory.NotifyChanged();
        }
    }
}
