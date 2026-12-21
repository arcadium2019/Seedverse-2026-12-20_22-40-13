using Seedverse.Core;
using Seedverse.Inventory;
using Seedverse.Sound;
using UnityEngine;

namespace Seedverse.Farming
{
    /// <summary>
    /// Parcelle de champ. E avec des graines : planter. E avec l'arrosoir : arroser (pousse 2 fois plus vite).
    /// E quand c'est mûr : récolter. La plante pousse toute seule, même sans arrosage.
    /// </summary>
    public class FarmPlot : MonoBehaviour
    {
        public CropData Crop { get; private set; }
        public float Growth { get; private set; }
        public bool Watered { get; private set; }
        public bool IsEmpty => Crop == null;
        public bool IsRipe => Crop != null && Growth >= 1f;

        int _stage = -1;
        Transform _plants;
        Renderer _soil;

        static readonly Color DrySoil = new(0.62f, 0.45f, 0.33f);
        static readonly Color WetSoil = new(0.42f, 0.30f, 0.24f);

        void Start()
        {
            _soil = FindSoil();
            RefreshVisual(true);
        }

        /// <summary>La terre change de couleur quand on l'arrose, pas le cadre en bois.</summary>
        Renderer FindSoil()
        {
            var renderers = GetComponentsInChildren<Renderer>();
            foreach (var r in renderers) if (r.name == "Soil") return r;
            return renderers.Length > 0 ? renderers[0] : null;
        }

        void Update()
        {
            if (Crop == null || Growth >= 1f) return;
            float speed = 1f / (Crop.growMinutes * 60f) * (Watered ? 2f : 1f);
            Growth = Mathf.Min(1f, Growth + speed * Time.deltaTime);
            RefreshVisual(false);
        }

        public void Restore(CropData crop, float growth, bool watered)
        {
            Crop = crop;
            Growth = crop != null ? Mathf.Clamp01(growth) : 0f;
            Watered = crop != null && watered;
            RefreshVisual(true);
        }

        public bool Plant(CropData crop, PlayerInventory inventory)
        {
            if (!IsEmpty || crop == null || !inventory.TryRemove(crop.seed, 1)) return false;
            Crop = crop;
            Growth = 0f;
            Watered = false;
            RefreshVisual(true);
            Notifications.Push($"{crop.displayName} planté(e)");
            Sfx.PlayAt("plant", transform.position, 0.8f);
            Story.StoryManager.Instance?.OnPlanted();
            return true;
        }

        public void Water()
        {
            if (Crop == null || Watered || IsRipe) return;
            Watered = true;
            RefreshVisual(true);
            Notifications.Push("Arrosé : pousse 2 fois plus vite");
            Sfx.PlayAt("water", transform.position, 0.8f);
        }

        public void Harvest(PlayerInventory inventory)
        {
            if (!IsRipe) return;
            Sfx.PlayAt("harvest", transform.position, 0.8f);
            inventory.Add(Crop.product, Crop.productCount);
            if (Crop.seedsReturned > 0) inventory.Add(Crop.seed, Crop.seedsReturned + (Random.value < 0.5f ? 1 : 0));
            Crop = null;
            Growth = 0f;
            Watered = false;
            RefreshVisual(true);
        }

        public string StatusText()
        {
            if (Crop == null) return "Parcelle vide · E avec des graines pour planter";
            if (IsRipe) return $"{Crop.displayName} mûr(e) · E pour récolter";
            string water = Watered ? "arrosé" : "E avec l'arrosoir pour arroser";
            return $"{Crop.displayName} {Mathf.RoundToInt(Growth * 100)} % · {water}";
        }

        void RefreshVisual(bool force)
        {
            int stage = Crop == null ? -1 : IsRipe ? 3 : Mathf.Min(2, (int)(Growth * 3f));
            if (_soil != null) _soil.sharedMaterial = MaterialLibrary.GetNoOutline(Watered ? WetSoil : DrySoil);
            if (!force && stage == _stage) { StretchPlants(); return; }
            _stage = stage;

            if (_plants != null) Destroy(_plants.gameObject);
            _plants = null;
            if (Crop == null) return;
            _plants = new GameObject("Plantes").transform;
            _plants.SetParent(transform, false);
            StretchPlants();
            if (ModelLibrary.Instantiate($"Crop_{Crop.id}{stage}", _plants, CropColor, false) != null) return;

            // Culture sans modèle : formes simples.
            float height = new[] { 0.15f, 0.35f, 0.6f, 0.7f }[stage];
            Color color = stage == 3 ? Crop.ripeColor : Crop.sproutColor;
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                var go = GameObject.CreatePrimitive(stage == 3 ? PrimitiveType.Sphere : PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(_plants, false);
                float w = stage == 3 ? 0.32f : 0.12f + stage * 0.05f;
                go.transform.localPosition = new Vector3(x * 0.6f, 0.2f + height / 2f, z * 0.6f);
                go.transform.localScale = new Vector3(w, height, w);
                go.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Get(color);
            }
        }

        /// <summary>Entre deux étapes, la plante grandit doucement au lieu de changer d'un coup.</summary>
        void StretchPlants()
        {
            if (_plants == null) return;
            const float soil = 0.215f;
            float height = _stage >= 3 ? 1f : Mathf.Lerp(0.75f, 1.1f, Growth * 3f - _stage);
            _plants.localScale = new Vector3(1f, height, 1f);
            _plants.localPosition = new Vector3(0f, soil * (1f - height), 0f); // le pied reste au ras de la terre
        }

        Color CropColor(string material) => material switch
        {
            "Sprout2" => Color.Lerp(Crop.sproutColor, new Color(0.92f, 1f, 0.6f), 0.35f),
            "Ripe" => Crop.ripeColor,
            "Ripe2" => ModelLibrary.Shade(Crop.ripeColor, 0.86f),
            _ => Crop.sproutColor,
        };
    }
}
