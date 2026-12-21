using System.Collections;
using Seedverse.Core;
using Seedverse.Inventory;
using Seedverse.Sound;
using UnityEngine;

namespace Seedverse.Harvesting
{
    /// <summary>
    /// Ressource récoltable qui repousse (arbre, rocher, fibre).
    /// À la main : 1 dégât par coup. Avec le bon outil : 3 dégâts et récolte doublée.
    /// </summary>
    public class Harvestable : MonoBehaviour
    {
        public const int HandDamage = 1;
        public const int ToolDamage = 3;

        public ItemData item;
        public string label = "Ressource";
        [Min(1)] public int health = 3;
        [Min(1)] public int amount = 2;
        [Tooltip("Outil qui récolte plus vite et rapporte le double.")]
        public ToolKind preferredTool = ToolKind.None;
        [Tooltip("Objet bonus obtenu parfois (ex : graines).")]
        public ItemData bonusItem;
        [Range(0f, 1f)] public float bonusChance = 0f;
        [Min(1)] public int bonusMin = 1;
        [Min(1)] public int bonusMax = 1;
        [Tooltip("Secondes avant que la ressource repousse.")]
        public float respawnTime = 60f;

        int _healthLeft;
        bool _depleted;
        Vector3 _baseScale;

        public bool IsAvailable => !_depleted;
        public float HealthRatio => (float)_healthLeft / health;

        void Awake() => _baseScale = transform.localScale;

        // Start (et non Awake) : le générateur règle health juste après AddComponent.
        void Start() => _healthLeft = health;

        /// <summary>Un coup. Retourne true si la ressource vient d'être récoltée.</summary>
        public bool Hit(PlayerInventory inventory, ToolKind toolInHand)
        {
            if (_depleted) return false;
            bool goodTool = preferredTool != ToolKind.None && toolInHand == preferredTool;
            _healthLeft -= goodTool ? ToolDamage : HandDamage;
            StopAllCoroutines();
            transform.localScale = _baseScale;
            PlayHitSound(_healthLeft <= 0);
            if (_healthLeft > 0) { StartCoroutine(Punch()); return false; }

            int total = goodTool ? amount * 2 : amount;
            int left = inventory.Add(item, total);
            if (left > 0) Notifications.Push("Inventaire plein");
            else Story.StoryManager.Instance?.OnHarvested(inventory, item, total);
            if (bonusItem != null && Random.value < bonusChance) inventory.Add(bonusItem, Random.Range(bonusMin, Mathf.Max(bonusMin, bonusMax) + 1));
            StartCoroutine(Respawn());
            return true;
        }

        void PlayHitSound(bool last)
        {
            string material = preferredTool == ToolKind.Axe ? "wood" : preferredTool == ToolKind.Pickaxe ? "stone" : "leaf";
            var spot = transform.position + Vector3.up;
            Sfx.PlayAt("hit_" + material, spot, 0.8f);
            if (last && material != "leaf") Sfx.PlayAt("break_" + material, spot, 0.9f);
        }

        IEnumerator Punch()
        {
            const float duration = 0.15f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = 1f + Mathf.Sin(t / duration * Mathf.PI) * 0.12f;
                transform.localScale = new Vector3(_baseScale.x * k, _baseScale.y / k, _baseScale.z * k);
                yield return null;
            }
            transform.localScale = _baseScale;
        }

        IEnumerator Respawn()
        {
            _depleted = true;
            SetVisible(false);
            yield return new WaitForSeconds(respawnTime);
            _healthLeft = health;
            _depleted = false;
            transform.localScale = Vector3.zero;
            SetVisible(true);
            for (float t = 0; t < 1f; t += Time.deltaTime * 2f)
            {
                transform.localScale = _baseScale * Mathf.SmoothStep(0, 1, t);
                yield return null;
            }
            transform.localScale = _baseScale;
        }

        void SetVisible(bool visible)
        {
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = visible;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = visible;
            if (visible && TryGetComponent<PlayerPassThrough>(out var pass)) pass.Apply();
        }
    }
}
