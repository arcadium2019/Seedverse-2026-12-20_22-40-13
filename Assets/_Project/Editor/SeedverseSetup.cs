using System.Collections.Generic;
using Seedverse.Building;
using Seedverse.Data;
using Seedverse.Inventory;
using Seedverse.Core;
using Seedverse.Creatures;
using Seedverse.Farming;
using Seedverse.Player;
using Seedverse.Save;
using Seedverse.UI;
using Seedverse.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Seedverse.EditorTools
{
    /// <summary>
    /// Menu Seedverse > Créer la scène de l'île : crée les données (objets, recettes, pièces) si elles
    /// n'existent pas encore, puis reconstruit la scène de prototype. Les données déjà modifiées sont conservées.
    /// </summary>
    public static class SeedverseSetup
    {
        const string DataFolder = "Assets/_Project/Data";
        const string ScenePath = "Assets/_Project/Scenes/Island.unity";

        [MenuItem("Seedverse/Créer la scène de l'île")]
        public static void CreateIslandScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var db = BuildDatabase(out var wood, out var stone, out var fiber, out var berries);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lumière chaude et ambiance douce
            var sun = new GameObject("Soleil").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.85f);
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.75f, 0.85f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.85f, 0.80f, 0.90f);
            RenderSettings.ambientGroundColor = new Color(0.55f, 0.60f, 0.50f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.80f, 0.88f, 0.98f);
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 220f;
            var dayNight = sun.gameObject.AddComponent<DayNightCycle>();
            dayNight.sun = sun;

            // Générateur d'île
            var generator = new GameObject("Simulation").AddComponent<IslandGenerator>();
            generator.wood = wood;
            generator.stone = stone;
            generator.fiber = fiber;
            generator.berries = berries;
            generator.wheatSeeds = AssetDatabase.LoadAssetAtPath<ItemData>($"{DataFolder}/Items/WheatSeeds.asset");
            generator.carrotSeeds = AssetDatabase.LoadAssetAtPath<ItemData>($"{DataFolder}/Items/CarrotSeeds.asset");
            generator.creatures = new List<CreatureData>(db.creatures);
            generator.generateOnStart = false; // c'est la sauvegarde qui lance la génération

            // Joueur
            var player = new GameObject("Player");
            player.transform.position = new Vector3(0, 20, 0);
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0, 0.9f, 0);

            var camGo = new GameObject("Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0, 1.6f, 0);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.05f;
            camGo.AddComponent<AudioListener>();

            var fpc = player.AddComponent<FirstPersonController>();
            fpc.cameraPivot = camGo.transform;

            var inventory = player.AddComponent<PlayerInventory>();
            inventory.containerName = "Sac";
            inventory.slotCount = 32;

            var survival = player.AddComponent<SurvivalStats>();
            survival.controller = fpc;
            survival.inventory = inventory;
            survival.dayNight = dayNight;

            var crafting = player.AddComponent<CraftingSystem>();
            crafting.database = db;
            crafting.inventory = inventory;

            var building = player.AddComponent<BuildingSystem>();
            building.database = db;
            building.inventory = inventory;
            building.viewCamera = cam;

            // Interface
            var ui = new GameObject("UI");
            var screen = ui.AddComponent<InventoryScreen>();
            screen.inventory = inventory;
            screen.crafting = crafting;
            screen.database = db;

            var buildMenu = ui.AddComponent<BuildMenuUI>();
            buildMenu.building = building;
            buildMenu.inventory = inventory;
            buildMenu.database = db;

            var interactor = player.AddComponent<PlayerInteractor>();
            interactor.viewCamera = cam;
            interactor.inventory = inventory;
            interactor.inventoryScreen = screen;
            interactor.survival = survival;
            interactor.database = db;

            var hud = ui.AddComponent<PrototypeHUD>();
            hud.inventory = inventory;
            hud.interactor = interactor;
            hud.building = building;
            hud.generator = generator;
            hud.survival = survival;
            hud.dayNight = dayNight;

            var save = new GameObject("Sauvegarde").AddComponent<SaveSystem>();
            save.database = db;
            save.generator = generator;
            save.player = fpc;
            save.inventory = inventory;
            save.survival = survival;
            save.dayNight = dayNight;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);
            Debug.Log("Seedverse : scène de l'île créée. Appuie sur Play !");
        }

        // ---------- Données ----------

        [MenuItem("Seedverse/Mettre à jour les données (sans recréer la scène)")]
        public static void UpdateData()
        {
            BuildDatabase(out _, out _, out _, out _);
            Debug.Log("Seedverse : données mises à jour (objets, recettes, pièces, cultures, créatures).");
        }

        [MenuItem("Seedverse/Nouvelle partie (supprimer la sauvegarde)")]
        public static void DeleteSave()
        {
            if (System.IO.File.Exists(SaveSystem.SavePath))
            {
                System.IO.File.Delete(SaveSystem.SavePath);
                Debug.Log("Seedverse : sauvegarde supprimée. Le prochain Play créera une nouvelle île.");
            }
            else Debug.Log("Seedverse : aucune sauvegarde à supprimer.");
        }

        [MenuItem("Seedverse/Ouvrir le dossier de sauvegarde")]
        public static void OpenSaveFolder() => EditorUtility.RevealInFinder(Application.persistentDataPath);

        static GameDatabase BuildDatabase(out ItemData wood, out ItemData stone, out ItemData fiber, out ItemData berries)
        {
            wood = Item("Wood", "wood", "Bois", new Color(0.62f, 0.45f, 0.35f));
            stone = Item("Stone", "stone", "Pierre", new Color(0.75f, 0.74f, 0.82f));
            fiber = Item("Fiber", "fiber", "Fibre", new Color(0.85f, 0.92f, 0.45f));
            berries = Item("Berries", "berries", "Baies", new Color(0.95f, 0.35f, 0.55f), ToolKind.None, 15);
            var axe = Item("Axe", "axe", "Hache", new Color(0.95f, 0.55f, 0.45f), ToolKind.Axe);
            var wheat = Item("Wheat", "wheat", "Blé", new Color(0.98f, 0.85f, 0.45f));
            var carrot = Item("Carrot", "carrot", "Carotte", new Color(1f, 0.58f, 0.30f), ToolKind.None, 25);
            var wheatSeeds = Item("WheatSeeds", "wheat_seeds", "Graines de blé", new Color(0.85f, 0.78f, 0.55f));
            var carrotSeeds = Item("CarrotSeeds", "carrot_seeds", "Graines de carotte", new Color(0.80f, 0.62f, 0.45f));
            var wool = Item("Wool", "wool", "Laine", new Color(0.98f, 0.92f, 0.98f));
            var egg = Item("Egg", "egg", "Œuf", new Color(1f, 0.95f, 0.82f), ToolKind.None, 20);
            var wateringCan = Item("WateringCan", "watering_can", "Arrosoir", new Color(0.45f, 0.80f, 0.90f), ToolKind.WateringCan);
            var pickaxe = Item("Pickaxe", "pickaxe", "Pioche", new Color(0.55f, 0.65f, 0.95f), ToolKind.Pickaxe);
            var hammer = Item("Hammer", "hammer", "Marteau", new Color(1f, 0.80f, 0.35f), ToolKind.Hammer);

            var recipes = new List<RecipeData>
            {
                Recipe("Axe", "Hache", axe, (wood, 3), (fiber, 2)),
                Recipe("Pickaxe", "Pioche", pickaxe, (wood, 3), (stone, 2)),
                Recipe("Hammer", "Marteau de construction", hammer, (wood, 4), (stone, 2)),
                Recipe("WateringCan", "Arrosoir", wateringCan, (wood, 3), (stone, 2)),
            };

            var pieces = new List<BuildPieceData>
            {
                Piece("Foundation", "Fondation", BuildShape.Foundation, new Color(0.82f, 0.78f, 0.72f), (wood, 4), (stone, 2)),
                Piece("Wall", "Mur", BuildShape.Wall, new Color(0.88f, 0.68f, 0.50f), (wood, 3)),
                Piece("Doorway", "Mur avec porte", BuildShape.Doorway, new Color(0.88f, 0.68f, 0.50f), (wood, 3)),
                Piece("Ceiling", "Plafond", BuildShape.Ceiling, new Color(0.80f, 0.60f, 0.45f), (wood, 3)),
                Piece("Chest", "Coffre", BuildShape.Chest, new Color(0.72f, 0.50f, 0.34f), (wood, 6), (fiber, 2)),
                Piece("Bed", "Lit", BuildShape.Bed, new Color(0.95f, 0.70f, 0.75f), (wood, 6), (fiber, 6)),
                Piece("FarmPlot", "Parcelle", BuildShape.FarmPlot, new Color(0.62f, 0.45f, 0.33f), (wood, 2), (fiber, 2)),
                Piece("Fence", "Clôture", BuildShape.Fence, new Color(0.90f, 0.75f, 0.55f), (wood, 2)),
                Piece("FenceGate", "Portillon", BuildShape.FenceGate, new Color(0.90f, 0.75f, 0.55f), (wood, 3)),
                Piece("Door", "Porte", BuildShape.Door, new Color(0.52f, 0.76f, 0.74f), (wood, 2)),
            };

            string dbPath = $"{DataFolder}/GameDatabase.asset";
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(dbPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<GameDatabase>();
                AssetDatabase.CreateAsset(db, dbPath);
            }
            db.items = new List<ItemData> { wood, stone, fiber, berries, wheat, carrot, wheatSeeds, carrotSeeds, wool, egg, axe, pickaxe, hammer, wateringCan };
            db.crops = new List<CropData>
            {
                Crop("Wheat", "wheat", "Blé", wheatSeeds, wheat, 5f, new Color(0.55f, 0.82f, 0.40f), new Color(0.98f, 0.85f, 0.45f)),
                Crop("Carrot", "carrot", "Carotte", carrotSeeds, carrot, 6f, new Color(0.45f, 0.80f, 0.45f), new Color(1f, 0.58f, 0.30f)),
            };
            db.creatures = new List<CreatureData>
            {
                CreatureAsset("Moumou", "moumou", "Moumou", CreatureShape.Moumou, new Color(0.98f, 0.93f, 0.97f), new Color(0.75f, 0.68f, 0.90f),
                    wheat, wool, Biome.Prairie),
                CreatureAsset("Picoti", "picoti", "Picoti", CreatureShape.Picoti, new Color(1f, 0.85f, 0.60f), new Color(1f, 0.55f, 0.40f),
                    berries, egg, Biome.ForetDeCristal),
            };
            db.recipes = recipes;
            db.buildPieces = pieces;
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            return db;
        }

        static void EnsureFolder(string sub)
        {
            if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder("Assets/_Project", "Data");
            if (!AssetDatabase.IsValidFolder($"{DataFolder}/{sub}")) AssetDatabase.CreateFolder(DataFolder, sub);
        }

        static ItemData Item(string file, string id, string displayName, Color color, ToolKind tool = ToolKind.None, int food = 0)
        {
            EnsureFolder("Items");
            string path = $"{DataFolder}/Items/{file}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (item != null) return item;
            item = ScriptableObject.CreateInstance<ItemData>();
            item.id = id;
            item.displayName = displayName;
            item.color = color;
            item.tool = tool;
            item.maxStack = tool == ToolKind.None ? 999 : 1;
            item.foodValue = food;
            AssetDatabase.CreateAsset(item, path);
            return item;
        }

        static RecipeData Recipe(string file, string displayName, ItemData result, params (ItemData item, int amount)[] ingredients)
        {
            EnsureFolder("Recipes");
            string path = $"{DataFolder}/Recipes/{file}.asset";
            var recipe = AssetDatabase.LoadAssetAtPath<RecipeData>(path);
            if (recipe != null) return recipe;
            recipe = ScriptableObject.CreateInstance<RecipeData>();
            recipe.displayName = displayName;
            recipe.result = result;
            recipe.resultCount = 1;
            foreach (var (item, amount) in ingredients) recipe.ingredients.Add(new Ingredient(item, amount));
            AssetDatabase.CreateAsset(recipe, path);
            return recipe;
        }

        static BuildPieceData Piece(string file, string displayName, BuildShape shape, Color color, params (ItemData item, int amount)[] cost)
        {
            EnsureFolder("BuildPieces");
            string path = $"{DataFolder}/BuildPieces/{file}.asset";
            var piece = AssetDatabase.LoadAssetAtPath<BuildPieceData>(path);
            if (piece != null) return piece;
            piece = ScriptableObject.CreateInstance<BuildPieceData>();
            piece.id = file.ToLowerInvariant();
            piece.displayName = displayName;
            piece.shape = shape;
            piece.color = color;
            foreach (var (item, amount) in cost) piece.cost.Add(new Ingredient(item, amount));
            AssetDatabase.CreateAsset(piece, path);
            return piece;
        }

        static CropData Crop(string file, string id, string displayName, ItemData seed, ItemData product, float minutes, Color sprout, Color ripe)
        {
            EnsureFolder("Crops");
            string path = $"{DataFolder}/Crops/{file}.asset";
            var crop = AssetDatabase.LoadAssetAtPath<CropData>(path);
            if (crop != null) return crop;
            crop = ScriptableObject.CreateInstance<CropData>();
            crop.id = id;
            crop.displayName = displayName;
            crop.seed = seed;
            crop.product = product;
            crop.productCount = 3;
            crop.seedsReturned = 1;
            crop.growMinutes = minutes;
            crop.sproutColor = sprout;
            crop.ripeColor = ripe;
            AssetDatabase.CreateAsset(crop, path);
            return crop;
        }

        static CreatureData CreatureAsset(string file, string id, string displayName, CreatureShape shape, Color color, Color accent,
            ItemData food, ItemData product, Biome biome)
        {
            EnsureFolder("Creatures");
            string path = $"{DataFolder}/Creatures/{file}.asset";
            var c = AssetDatabase.LoadAssetAtPath<CreatureData>(path);
            if (c != null) return c;
            c = ScriptableObject.CreateInstance<CreatureData>();
            c.id = id;
            c.displayName = displayName;
            c.shape = shape;
            c.color = color;
            c.accentColor = accent;
            c.favoriteFood = food;
            c.product = product;
            c.spawnBiome = biome;
            c.dropsProductOnGround = id == "picoti"; // les œufs tombent par terre
            AssetDatabase.CreateAsset(c, path);
            return c;
        }

        static void AddSceneToBuild(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
