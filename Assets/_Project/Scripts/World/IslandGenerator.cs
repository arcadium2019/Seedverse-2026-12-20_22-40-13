using System.Collections.Generic;
using Seedverse.Core;
using Seedverse.Creatures;
using Seedverse.Harvesting;
using Seedverse.Inventory;
using Seedverse.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace Seedverse.World
{
    public enum Biome { Plage = 0, Prairie = 1, ForetDeCristal = 2, Collines = 3 }

    /// <summary>
    /// Génère une île low poly à partir d'une graine. La graine est le numéro d'instance de la simulation :
    /// même graine = même île.
    /// </summary>
    public class IslandGenerator : MonoBehaviour
    {
        [Header("Simulation")]
        [Tooltip("0 = nouvelle graine aléatoire à chaque lancement.")]
        public int seed = 0;
        public bool generateOnStart = true;

        [Header("Relief")]
        public float size = 240f;
        [Range(32, 220)] public int resolution = 140;
        public float noiseScale = 0.012f;
        public float minHeight = -6f;
        public float maxHeight = 18f;

        [Header("Ressources")]
        public ItemData wood;
        public ItemData stone;
        public ItemData fiber;
        public ItemData berries;
        public ItemData wheatSeeds;
        public ItemData carrotSeeds;

        [Header("Créatures")]
        public List<CreatureData> creatures = new();
        public int placementAttempts = 1800;

        [Header("Palette (style doux)")]
        public Color sandColor = new(0.98f, 0.89f, 0.70f);
        public Color meadowColor = new(0.55f, 0.85f, 0.52f);
        public Color forestColor = new(0.38f, 0.75f, 0.70f);
        public Color hillColor = new(0.78f, 0.74f, 0.88f);
        public Color waterColor = new(0.45f, 0.82f, 0.90f);

        public int InstanceNumber { get; private set; }
        public Vector3 SpawnPoint { get; private set; }

        Vector2 _offsetA, _offsetB;
        Collider _terrainCollider;
        Transform _root;
        readonly Dictionary<Color, Material> _materials = new();

        void Start()
        {
            if (generateOnStart) Generate();
        }

        public void Generate()
        {
            VisualStyle.Apply();
            InstanceNumber = seed != 0 ? Mathf.Abs(seed) : Random.Range(1_000_000, 99_999_999);
            var rng = new System.Random(InstanceNumber);
            _offsetA = new Vector2(rng.Next(-10000, 10000), rng.Next(-10000, 10000));
            _offsetB = new Vector2(rng.Next(-10000, 10000), rng.Next(-10000, 10000));
            EnsureItems();

            if (_root != null) Destroy(_root.gameObject);
            _root = new GameObject($"Instance #{InstanceNumber:N0}").transform;
            _root.SetParent(transform, false);

            BuildTerrain();
            BuildWater();
            PlaceResources(rng);
            PlaceCreatures(rng);
            PlacePlayer();
            PlaceStory();
            PlaceGrass();
        }

        // ---------- Relief et biomes ----------

        public float HeightAt(float x, float z)
        {
            float d = new Vector2(x, z).magnitude / (size * 0.5f);
            float mask = Mathf.Clamp01(1f - Mathf.Pow(d, 2.2f));
            float n = Fbm(x * noiseScale + _offsetA.x, z * noiseScale + _offsetA.y, 4);
            float e = Mathf.Pow(mask * (0.5f + 0.5f * n), 1.3f);
            return Mathf.Lerp(minHeight, maxHeight, e);
        }

        public Biome BiomeAt(float x, float z, float height)
        {
            if (height < 1.0f) return Biome.Plage;
            if (height > maxHeight * 0.62f) return Biome.Collines;
            float f = Fbm(x * 0.02f + _offsetB.x, z * 0.02f + _offsetB.y, 2);
            return f > 0.56f ? Biome.ForetDeCristal : Biome.Prairie;
        }

        static float Fbm(float x, float z, int octaves)
        {
            float sum = 0, amp = 1, freq = 1, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += Mathf.PerlinNoise(x * freq, z * freq) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            return sum / norm;
        }

        void BuildTerrain()
        {
            int res = resolution;
            float step = size / res;
            float half = size * 0.5f;
            var heights = new float[res + 1, res + 1];
            for (int z = 0; z <= res; z++)
            for (int x = 0; x <= res; x++)
                heights[x, z] = HeightAt(x * step - half, z * step - half);

            // Sommets non partagés : chaque triangle a sa normale plate (rendu low poly).
            var vertices = new List<Vector3>(res * res * 6);
            var colors = new List<Color>(res * res * 6);
            var tint = new System.Random(InstanceNumber + 99);
            var submeshes = new List<int>[4];
            for (int i = 0; i < 4; i++) submeshes[i] = new List<int>();

            void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                var center = (a + b + c) / 3f;
                var biome = BiomeAt(center.x, center.z, center.y);
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                // Légère nuance par triangle : rend le low poly plus vivant.
                float k = 1f + ((float)tint.NextDouble() - 0.5f) * 0.09f;
                var tc = new Color(k, k, k, 1f);
                colors.Add(tc); colors.Add(tc); colors.Add(tc);
                var list = submeshes[(int)biome];
                list.Add(start); list.Add(start + 1); list.Add(start + 2);
            }

            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                Vector3 p00 = new(x * step - half, heights[x, z], z * step - half);
                Vector3 p10 = new((x + 1) * step - half, heights[x + 1, z], z * step - half);
                Vector3 p01 = new(x * step - half, heights[x, z + 1], (z + 1) * step - half);
                Vector3 p11 = new((x + 1) * step - half, heights[x + 1, z + 1], (z + 1) * step - half);
                AddTri(p00, p01, p11);
                AddTri(p00, p11, p10);
            }

            var mesh = new Mesh { name = "Island", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.subMeshCount = 4;
            for (int i = 0; i < 4; i++) mesh.SetTriangles(submeshes[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("Terrain");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = TerrainMaterials();
            var terrainCollider = go.AddComponent<MeshCollider>();
            terrainCollider.sharedMesh = mesh;
            _terrainCollider = terrainCollider;
        }

        void BuildWater()
        {
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Eau";
            Destroy(water.GetComponent<Collider>());
            water.transform.SetParent(_root, false);
            water.transform.localPosition = new Vector3(0, 0.05f, 0);
            water.transform.localScale = Vector3.one * (size / 10f * 2.5f);
            water.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetNoOutline(waterColor, 0.8f);
        }

        // ---------- Ressources ----------

        void PlaceResources(System.Random rng)
        {
            var parent = new GameObject("Ressources").transform;
            parent.SetParent(_root, false);
            float half = size * 0.5f;

            for (int i = 0; i < placementAttempts; i++)
            {
                float x = (float)(rng.NextDouble() * size - half);
                float z = (float)(rng.NextDouble() * size - half);
                if (new Vector2(x, z).magnitude < 6f) continue; // garder le point de départ dégagé
                float y = HeightAt(x, z);
                var biome = BiomeAt(x, z, y);
                double roll = rng.NextDouble();
                var pos = new Vector3(x, y, z);

                switch (biome)
                {
                    case Biome.ForetDeCristal:
                        if (roll < 0.30) MakeTree(parent, pos, rng, true);
                        else if (roll < 0.36) MakeRock(parent, pos, rng);
                        else if (roll < 0.39) MakeBerryBush(parent, pos, rng);
                        break;
                    case Biome.Prairie:
                        if (roll < 0.05) MakeTree(parent, pos, rng, false);
                        else if (roll < 0.17) MakeFiber(parent, pos, rng);
                        else if (roll < 0.20) MakeRock(parent, pos, rng);
                        else if (roll < 0.25) MakeBerryBush(parent, pos, rng);
                        break;
                    case Biome.Collines:
                        if (roll < 0.22) MakeRock(parent, pos, rng);
                        break;
                    case Biome.Plage:
                        if (y > 0.3f && roll < 0.02) MakeRock(parent, pos, rng);
                        break;
                }
            }
        }

        void MakeTree(Transform parent, Vector3 pos, System.Random rng, bool crystal)
        {
            var root = NewResource(parent, "Arbre", pos, rng, 0.8f, 1.3f);
            var bark = new Color(0.62f, 0.45f, 0.35f);
            float shade = Nuance(rng);
            Color leaves = crystal
                ? Color.Lerp(new Color(1f, 0.70f, 0.85f), new Color(0.70f, 0.80f, 1f), shade)
                : Color.Lerp(new Color(0.45f, 0.80f, 0.45f), new Color(0.65f, 0.90f, 0.50f), shade);
            float c = 2.6f + (float)rng.NextDouble();

            var model = NatureModel(crystal ? "CrystalTree" : "Tree", root, pos, m => m switch
            {
                "Bark" => bark,
                "Leaf2" => Color.Lerp(leaves, Color.white, crystal ? 0.35f : 0.18f),
                _ => leaves,
            });
            if (model != null)
            {
                var crown = model.transform.Find("Crown");
                if (crown != null) crown.localScale *= c / 3.1f;
                var trunk = root.gameObject.AddComponent<CapsuleCollider>();
                trunk.center = new Vector3(0, 1.4f, 0);
                trunk.height = 2.8f;
                trunk.radius = 0.225f;
                AddSphereCollider(root, new Vector3(0, 3.4f, 0), c * 0.5f);
            }
            else
            {
                Primitive(PrimitiveType.Cylinder, root, new Vector3(0, 1.4f, 0), new Vector3(0.45f, 1.4f, 0.45f), bark);
                Primitive(PrimitiveType.Sphere, root, new Vector3(0, 3.4f, 0), new Vector3(c, c * 0.9f, c), leaves);
            }
            SetupHarvest(root, wood, "Arbre", 6, 3, ToolKind.Axe, 90f);
        }

        void MakeRock(Transform parent, Vector3 pos, System.Random rng)
        {
            var root = NewResource(parent, "Rocher", pos, rng, 0.7f, 1.6f);
            var color = Color.Lerp(new Color(0.70f, 0.70f, 0.78f), new Color(0.82f, 0.78f, 0.88f), Nuance(rng));
            if (NatureModel("Rock", root, pos, m => m == "Main2" ? ModelLibrary.Shade(color, 0.9f) : color) != null)
                AddSphereCollider(root, new Vector3(0, 0.3f, 0), 0.7f);
            else
                Primitive(PrimitiveType.Sphere, root, new Vector3(0, 0.3f, 0), new Vector3(1.4f, 0.9f, 1.2f), color);
            SetupHarvest(root, stone, "Rocher", 8, 2, ToolKind.Pickaxe, 120f);
        }

        void MakeFiber(Transform parent, Vector3 pos, System.Random rng)
        {
            var root = NewResource(parent, "Herbes hautes", pos, rng, 0.8f, 1.2f);
            var tallMat = TallGrassMaterial();
            if (tallMat != null)
            {
                // Vraie touffe d'herbe haute (environ 1,3 m) qui ondule au vent, plus jaune que l'herbe du sol.
                _tallGrassMesh ??= GrassField.BuildBladeMesh();
                for (int i = 0; i < 7; i++)
                {
                    float a = i / 7f * Mathf.PI * 2f + (float)rng.NextDouble();
                    float r = i == 0 ? 0f : 0.25f + (float)rng.NextDouble() * 0.2f;
                    var tuft = new GameObject("Brins");
                    tuft.transform.SetParent(root, false);
                    tuft.transform.localPosition = new Vector3(Mathf.Cos(a) * r, -0.05f, Mathf.Sin(a) * r);
                    tuft.transform.localRotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                    float tuftHeight = Mathf.Lerp(1.1f, 1.5f, (float)rng.NextDouble());
                    tuft.transform.localScale = new Vector3(1.3f, tuftHeight, 1.3f);
                    tuft.AddComponent<MeshFilter>().sharedMesh = _tallGrassMesh;
                    var mr = tuft.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = tallMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                var box = root.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0, 0.6f, 0);
                box.size = new Vector3(1f, 1.2f, 1f);
                // Le joueur traverse les hautes herbes, mais peut toujours les viser pour les récolter.
                root.gameObject.AddComponent<PlayerPassThrough>();
            }
            else
            {
                Primitive(PrimitiveType.Sphere, root, new Vector3(0, 0.3f, 0), new Vector3(0.9f, 0.7f, 0.9f),
                    new Color(0.85f, 0.92f, 0.45f));
            }
            SetupHarvest(root, fiber, "Herbes hautes", 1, 2, ToolKind.None, 45f);
            var h = root.GetComponent<Harvestable>();
            h.bonusItem = wheatSeeds;
            h.bonusChance = 1f; // toujours des graines : 1 ou 2 (une chance sur deux)
            h.bonusMin = 1;
            h.bonusMax = 2;
        }

        Mesh _tallGrassMesh;
        Material _tallGrassMat;
        bool _tallGrassChecked;

        Material TallGrassMaterial()
        {
            if (_tallGrassChecked) return _tallGrassMat;
            _tallGrassChecked = true;
            if (!VisualStyle.UseToon) return null;
            var shader = Shader.Find("Seedverse/Grass");
            if (shader == null || !shader.isSupported) return null;
            _tallGrassMat = new Material(shader);
            _tallGrassMat.SetColor("_BaseColor", new Color(0.42f, 0.62f, 0.30f));
            _tallGrassMat.SetColor("_TipColor", new Color(0.93f, 0.92f, 0.52f));
            _tallGrassMat.SetFloat("_WindStrength", 0.18f);
            return _tallGrassMat;
        }

        void MakeBerryBush(Transform parent, Vector3 pos, System.Random rng)
        {
            var root = NewResource(parent, "Buisson à baies", pos, rng, 0.8f, 1.1f);
            var leaves = new Color(0.40f, 0.72f, 0.48f);
            var berryColor = new Color(0.95f, 0.35f, 0.55f);
            var model = NatureModel("BerryBush", root, pos, m => m switch
            {
                "Sprig" => new Color(0.55f, 0.84f, 0.52f),
                "Berry" => berryColor,
                "White" => Color.white,
                _ => leaves,
            });
            if (model != null) AddSphereCollider(root, new Vector3(0, 0.5f, 0), 0.65f);
            else
            {
                Primitive(PrimitiveType.Sphere, root, new Vector3(0, 0.5f, 0), new Vector3(1.3f, 1f, 1.3f), leaves);
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2f;
                    var b = Primitive(PrimitiveType.Sphere, root, new Vector3(Mathf.Cos(a) * 0.55f, 0.55f + (i % 2) * 0.25f, Mathf.Sin(a) * 0.55f),
                        Vector3.one * 0.22f, berryColor);
                    Destroy(b.GetComponent<Collider>());
                }
            }
            SetupHarvest(root, berries, "Buisson à baies", 1, 3, ToolKind.None, 120f);
            var h = root.GetComponent<Harvestable>();
            h.bonusItem = carrotSeeds;
            h.bonusChance = 1f; // toujours des graines : 1 ou 2 (une chance sur deux)
            h.bonusMin = 1;
            h.bonusMax = 2;
        }

        const int NatureVariants = 3;

        /// <summary>
        /// Modèle 3D d'une ressource. La variante dépend de la position et non du tirage aléatoire :
        /// une graine donne ainsi toujours la même île, avec les ressources aux mêmes endroits.
        /// </summary>
        static GameObject NatureModel(string baseName, Transform root, Vector3 pos, System.Func<string, Color> palette)
        {
            int variant = Mathf.FloorToInt(Mathf.Repeat(pos.x * 7.31f + pos.z * 3.77f, NatureVariants)) % NatureVariants;
            return ModelLibrary.Instantiate(baseName + variant, root, palette);
        }

        /// <summary>Teinte tirée au sort, limitée à 6 valeurs pour partager les matériaux.</summary>
        static float Nuance(System.Random rng) => Mathf.Round((float)rng.NextDouble() * 5f) / 5f;

        static void AddSphereCollider(Transform root, Vector3 center, float radius)
        {
            var sphere = root.gameObject.AddComponent<SphereCollider>();
            sphere.center = center;
            sphere.radius = radius;
        }

        static Transform NewResource(Transform parent, string name, Vector3 pos, System.Random rng, float minScale, float maxScale)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
            t.localScale = Vector3.one * Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
            return t;
        }

        static void SetupHarvest(Transform root, ItemData item, string label, int health, int amount, ToolKind tool, float respawn)
        {
            var h = root.gameObject.AddComponent<Harvestable>();
            h.item = item;
            h.label = label;
            h.health = health;
            h.preferredTool = tool;
            h.amount = amount;
            h.respawnTime = respawn;
        }

        GameObject Primitive(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Get(color);
            return go;
        }

        // ---------- Créatures ----------

        void PlaceCreatures(System.Random rng)
        {
            Creature.Island = this;
            float half = size * 0.5f;
            foreach (var data in creatures)
            {
                if (data == null) continue;
                for (int herd = 0; herd < data.herds; herd++)
                {
                    // Cherche un endroit du bon biome, pas trop loin du départ pour les premiers troupeaux.
                    Vector3 center = Vector3.zero;
                    bool found = false;
                    float range = herd == 0 ? 45f : half * 0.8f;
                    for (int attempt = 0; attempt < 200 && !found; attempt++)
                    {
                        float x = (float)(rng.NextDouble() * 2 - 1) * range;
                        float z = (float)(rng.NextDouble() * 2 - 1) * range;
                        float y = HeightAt(x, z);
                        if (new Vector2(x, z).magnitude < 12f || BiomeAt(x, z, y) != data.spawnBiome) continue;
                        center = new Vector3(x, y, z);
                        found = true;
                    }
                    if (!found) continue;
                    for (int i = 0; i < data.perHerd; i++)
                    {
                        float x = center.x + (float)(rng.NextDouble() * 2 - 1) * 3f;
                        float z = center.z + (float)(rng.NextDouble() * 2 - 1) * 3f;
                        var c = CreatureFactory.Spawn(data, new Vector3(x, HeightAt(x, z), z));
                        c.home = center;
                    }
                }
            }
        }

        // ---------- Décor : sols par biome et herbe en volume ----------

        /// <summary>Sol toon avec motifs par biome (sable, herbe, forêt, roche) ; rendu standard si le style toon est coupé.</summary>
        Material[] TerrainMaterials()
        {
            var colors = new[] { sandColor, meadowColor, forestColor, hillColor };
            var shader = VisualStyle.UseToon ? Shader.Find("Seedverse/ToonTerrain") : null;
            var mats = new Material[4];
            for (int i = 0; i < 4; i++)
            {
                if (shader != null && shader.isSupported)
                {
                    mats[i] = new Material(shader) { color = colors[i] };
                    mats[i].SetColor("_BaseColor", colors[i]);
                    mats[i].SetFloat("_Pattern", i);
                }
                else mats[i] = MaterialLibrary.GetNoOutline(colors[i]);
            }
            return mats;
        }

        void PlaceGrass()
        {
            if (!VisualStyle.UseToon) return;
            var grass = new GameObject("Herbe").AddComponent<GrassField>();
            grass.transform.SetParent(_root, false);
            grass.Build(this, _terrainCollider);
        }

        // ---------- Histoire : terminal et premiers glitchs ----------

        void PlaceStory()
        {
            // Le terminal se trouve à quelques pas du point de départ, face à lui.
            Vector3 spot = SpawnPoint;
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * Mathf.PI * 2f;
                float x = SpawnPoint.x + Mathf.Cos(a) * 4.5f, z = SpawnPoint.z + Mathf.Sin(a) * 4.5f;
                float h = HeightAt(x, z);
                if (h > 1.5f) { spot = new Vector3(x, h, z); break; }
            }
            var dir = SpawnPoint - spot; dir.y = 0;
            float yaw = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir).eulerAngles.y + 180f : 0f;
            var terminal = Story.Terminal.Spawn(spot, yaw);
            terminal.transform.SetParent(_root, true);

            var bird = Story.GlitchObject.SpawnFrozenBird(this, SpawnPoint);
            bird.transform.SetParent(_root, true);

            var story = GetComponent<Story.StoryManager>();
            if (story == null) story = gameObject.AddComponent<Story.StoryManager>();
            story.generator = this;
            if (FindAnyObjectByType<UI.TerminalScreen>() == null) gameObject.AddComponent<UI.TerminalScreen>();
        }

        // ---------- Joueur ----------

        void PlacePlayer()
        {
            var spawn = new Vector3(0, HeightAt(0, 0) + 2f, 0);
            SpawnPoint = spawn;
            var player = FindAnyObjectByType<FirstPersonController>();
            if (player != null) player.SetSpawn(spawn);
        }

        // ---------- Utilitaires ----------

        void EnsureItems()
        {
            if (wood == null) wood = ItemData.CreateRuntime("wood", "Bois", new Color(0.62f, 0.45f, 0.35f));
            if (stone == null) stone = ItemData.CreateRuntime("stone", "Pierre", new Color(0.75f, 0.74f, 0.82f));
            if (fiber == null) fiber = ItemData.CreateRuntime("fiber", "Fibre", new Color(0.85f, 0.92f, 0.45f));
            if (berries == null)
            {
                berries = ItemData.CreateRuntime("berries", "Baies", new Color(0.95f, 0.35f, 0.55f));
                berries.foodValue = 15;
            }
        }

        Material Mat(Color color, float smoothness = 0.05f)
        {
            if (_materials.TryGetValue(color, out var m)) return m;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(shader) { color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            _materials[color] = m;
            return m;
        }
    }
}
