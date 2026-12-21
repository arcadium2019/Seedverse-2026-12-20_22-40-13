using Seedverse.Core;
using UnityEngine;

namespace Seedverse.Building
{
    /// <summary>
    /// Fabrique le visuel d'une pièce avec les modèles Blender, ou des cubes si un modèle manque.
    /// Les collisions restent des boîtes simples, indépendantes du modèle.
    /// Pivots : fondation = centre du dessus ; mur, porte, plafond, coffre = centre du bas.
    /// Les poteaux et poutres des modèles sont centrés sur les lignes de la grille : deux voisins les partagent.
    /// Grille : 4 m de côté, murs de 3 m de haut.
    /// </summary>
    public static class BuildPieceFactory
    {
        public const float Grid = 4f;
        public const float WallHeight = 3f;
        public const float CeilingThickness = 0.25f;

        public static GameObject Create(BuildPieceData data, bool ghost)
        {
            var root = new GameObject(ghost ? $"Fantôme {data.displayName}" : data.displayName);
            Color c = data.color;
            Color dark = c * 0.8f; dark.a = 1f;

            switch (data.shape)
            {
                case BuildShape.Foundation:
                    Solid(root.transform, "Foundation", c, (new Vector3(0, -2f, 0), new Vector3(Grid, 4f, Grid))); // profonde : on peut la surélever
                    break;
                case BuildShape.Wall:
                    Solid(root.transform, "Wall", c, (new Vector3(0, WallHeight / 2, 0), new Vector3(Grid, WallHeight, 0.3f)));
                    break;
                case BuildShape.Doorway:
                    Solid(root.transform, "Doorway", c,
                        (new Vector3(-1.4f, WallHeight / 2, 0), new Vector3(1.2f, WallHeight, 0.3f)),
                        (new Vector3(1.4f, WallHeight / 2, 0), new Vector3(1.2f, WallHeight, 0.3f)),
                        (new Vector3(0, 2.6f, 0), new Vector3(1.6f, 0.8f, 0.3f)));
                    if (!ghost) root.AddComponent<DoorFrame>();
                    break;
                case BuildShape.Door:
                {
                    // Battant : pivote autour du montant gauche de l'encadrement.
                    var leaf = new GameObject("Battant").transform;
                    leaf.SetParent(root.transform, false);
                    leaf.localPosition = new Vector3(-0.78f, 0, 0);
                    var model = Solid(leaf, "Door", c, (new Vector3(0.78f, 1.1f, 0), new Vector3(1.56f, 2.14f, 0.1f)));
                    if (model != null) model.transform.localPosition = Vector3.zero; // le pivot du modèle est la charnière
                    if (!ghost)
                    {
                        var gate = root.AddComponent<FenceGate>();
                        gate.leaf = leaf;
                        gate.label = data.displayName;
                        gate.swingAway = true;
                    }
                    break;
                }
                case BuildShape.Ceiling:
                    Solid(root.transform, "Ceiling", c, (new Vector3(0, CeilingThickness / 2, 0), new Vector3(Grid, CeilingThickness, Grid)));
                    break;
                case BuildShape.Chest:
                    Cube(root.transform, new Vector3(0, 0.35f, 0), new Vector3(1.2f, 0.7f, 0.7f), c);
                    Cube(root.transform, new Vector3(0, 0.78f, 0), new Vector3(1.25f, 0.16f, 0.75f), dark);
                    break;
                case BuildShape.FarmPlot:
                    Solid(root.transform, "FarmPlot", new Color(0.62f, 0.45f, 0.33f), (new Vector3(0, 0.1f, 0), new Vector3(2f, 0.2f, 2f)));
                    break;
                case BuildShape.Fence:
                    Cube(root.transform, new Vector3(-1.9f, 0.6f, 0), new Vector3(0.2f, 1.2f, 0.2f), dark);
                    Cube(root.transform, new Vector3(1.9f, 0.6f, 0), new Vector3(0.2f, 1.2f, 0.2f), dark);
                    Cube(root.transform, new Vector3(0, 0.45f, 0), new Vector3(3.8f, 0.12f, 0.1f), c);
                    Cube(root.transform, new Vector3(0, 0.95f, 0), new Vector3(3.8f, 0.12f, 0.1f), c);
                    break;
                case BuildShape.FenceGate:
                {
                    Cube(root.transform, new Vector3(-1.9f, 0.65f, 0), new Vector3(0.24f, 1.3f, 0.24f), dark);
                    Cube(root.transform, new Vector3(1.9f, 0.65f, 0), new Vector3(0.24f, 1.3f, 0.24f), dark);
                    // Battant : pivote autour du poteau gauche.
                    var leaf = new GameObject("Battant").transform;
                    leaf.SetParent(root.transform, false);
                    leaf.localPosition = new Vector3(-1.78f, 0, 0);
                    Cube(leaf, new Vector3(1.78f, 0.45f, 0), new Vector3(3.5f, 0.12f, 0.08f), c);
                    Cube(leaf, new Vector3(1.78f, 0.95f, 0), new Vector3(3.5f, 0.12f, 0.08f), c);
                    for (int i = 0; i < 4; i++)
                        Cube(leaf, new Vector3(0.3f + i * 1.0f, 0.7f, 0), new Vector3(0.1f, 0.7f, 0.08f), c);
                    if (!ghost) root.AddComponent<FenceGate>().leaf = leaf;
                    break;
                }
                case BuildShape.Bed:
                    Cube(root.transform, new Vector3(0, 0.2f, 0), new Vector3(1.2f, 0.4f, 2.2f), dark);
                    Cube(root.transform, new Vector3(0, 0.48f, 0.05f), new Vector3(1.1f, 0.18f, 2f), new Color(0.98f, 0.95f, 0.90f));
                    Cube(root.transform, new Vector3(0, 0.62f, -0.75f), new Vector3(0.8f, 0.14f, 0.4f), new Color(0.75f, 0.85f, 1f));
                    Cube(root.transform, new Vector3(0, 0.6f, 0.45f), new Vector3(1.12f, 0.1f, 1.1f), c);
                    break;
            }

            if (ghost)
            {
                foreach (var col in root.GetComponentsInChildren<Collider>()) col.enabled = false;
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            else
            {
                var piece = root.AddComponent<BuildPiece>();
                piece.data = data;
                piece.placedTime = Time.time;
                if (data.shape == BuildShape.Chest) root.AddComponent<StorageChest>();
                if (data.shape == BuildShape.Bed) root.AddComponent<Bed>();
                if (data.shape == BuildShape.FarmPlot) root.AddComponent<Seedverse.Farming.FarmPlot>();
            }
            return root;
        }

        static readonly Color Wood = new(0.86f, 0.66f, 0.48f);

        /// <summary>Couleur de chaque matériau des modèles (nom donné dans Blender) à partir de la couleur de la pièce.</summary>
        static Color Palette(string material, Color main) => material switch
        {
            "Main2" => ModelLibrary.Shade(main, 0.94f),
            "Dark" => ModelLibrary.Shade(main, 0.72f),
            "Wood" => Wood,
            "Wood2" => ModelLibrary.Shade(Wood, 0.94f),
            "WoodDark" => ModelLibrary.Shade(Wood, 0.72f),
            "Metal" => new Color(0.50f, 0.50f, 0.60f),
            _ => main,
        };

        /// <summary>Modèle 3D + boîtes de collision. Sans modèle, les boîtes sont affichées comme des cubes.</summary>
        static GameObject Solid(Transform parent, string modelName, Color color, params (Vector3 center, Vector3 size)[] boxes)
        {
            var model = ModelLibrary.Instantiate(modelName, parent, m => Palette(m, color), modelName != "Door");
            foreach (var (center, size) in boxes)
            {
                if (model == null) { Cube(parent, center, size, color); continue; }
                var box = new GameObject("Collision").AddComponent<BoxCollider>();
                box.transform.SetParent(parent, false);
                box.transform.localPosition = center;
                box.size = size;
            }
            return model;
        }

        static void Cube(Transform parent, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Get(color);
        }
    }
}
