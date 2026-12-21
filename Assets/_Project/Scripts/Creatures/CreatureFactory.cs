using System.Collections.Generic;
using Seedverse.Core;
using UnityEngine;

namespace Seedverse.Creatures
{
    /// <summary>Fabrique le visuel des créatures (formes rondes, grands yeux, style doux).</summary>
    public static class CreatureFactory
    {
        static Transform _root;

        public static Creature Spawn(CreatureData data, Vector3 position)
        {
            if (_root == null) _root = new GameObject("Créatures").transform;
            var go = new GameObject(data.displayName);
            go.transform.SetParent(_root, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);

            bool bird = data.shape == CreatureShape.Picoti;
            var model = new GameObject("Modèle").transform;
            model.SetParent(go.transform, false);
            var body = new GameObject("Corps").transform;
            body.SetParent(model, false);
            bool hasModel = BuildModel(data, model, body, bird);

            switch (data.shape)
            {
                case CreatureShape.Moumou:
                    go.AddComponent<SphereCollider>().center = new Vector3(0, 0.75f, 0);
                    go.GetComponent<SphereCollider>().radius = 0.65f;
                    if (hasModel) break;
                    Part(body, PrimitiveType.Sphere, new Vector3(0, 0.75f, 0), new Vector3(1.2f, 1f, 1.4f), data.color);
                    Part(body, PrimitiveType.Sphere, new Vector3(0, 0.95f, 0.75f), new Vector3(0.6f, 0.55f, 0.5f), data.accentColor);
                    Eyes(body, new Vector3(0, 1.05f, 0.98f), 0.17f, 0.12f);
                    foreach (var x in new[] { -0.35f, 0.35f })
                    foreach (var z in new[] { -0.4f, 0.4f })
                        Part(body, PrimitiveType.Cylinder, new Vector3(x, 0.18f, z), new Vector3(0.2f, 0.18f, 0.2f), data.accentColor);
                    break;

                case CreatureShape.Picoti:
                    var col = go.AddComponent<SphereCollider>();
                    col.center = new Vector3(0, 0.45f, 0);
                    col.radius = 0.4f;
                    if (hasModel) break;
                    Part(body, PrimitiveType.Sphere, new Vector3(0, 0.45f, 0), new Vector3(0.7f, 0.7f, 0.75f), data.color);
                    Part(body, PrimitiveType.Cube, new Vector3(0, 0.5f, 0.42f), new Vector3(0.18f, 0.1f, 0.18f), data.accentColor);
                    Part(body, PrimitiveType.Sphere, new Vector3(0, 0.85f, 0), new Vector3(0.15f, 0.2f, 0.15f), data.accentColor);
                    Eyes(body, new Vector3(0, 0.6f, 0.33f), 0.13f, 0.08f);
                    break;
            }

            go.AddComponent<CreatureVisual>().Setup(model, bird);
            var creature = go.AddComponent<Creature>();
            creature.data = data;
            creature.home = position;
            return creature;
        }

        /// <summary>Range les éléments du modèle : pattes à part, tête et corps ensemble pour les animer.</summary>
        static bool BuildModel(CreatureData data, Transform model, Transform body, bool bird)
        {
            var source = ModelLibrary.Instantiate(bird ? "Picoti" : "Moumou", model, m => Palette(m, data));
            if (source == null) return false;

            body.localPosition = new Vector3(0f, bird ? 0.18f : 0.42f, 0f); // le corps bascule autour des hanches
            var parts = new List<Transform>();
            foreach (Transform t in source.transform) parts.Add(t);
            var head = parts.Find(t => t.name == "Head");
            foreach (var t in parts)
            {
                bool onHead = head != null && (t.name.StartsWith("Ear") || t.name.StartsWith("Eye"));
                t.SetParent(t.name.StartsWith("Leg") ? model : onHead ? head : body, true);
            }
            Object.Destroy(source);
            if (!bird) model.localPosition = new Vector3(0f, 0f, -0.12f); // le museau reste dans la zone qui arrête l'animal
            return true;
        }

        static Color Palette(string material, CreatureData data) => material switch
        {
            "Main2" => ModelLibrary.Shade(data.color, 0.93f),
            "Accent" => data.accentColor,
            "AccentDark" => ModelLibrary.Shade(data.accentColor, 0.78f),
            "Light" => Color.Lerp(data.shape == CreatureShape.Moumou ? data.accentColor : data.color, Color.white, 0.6f),
            "Eye" => new Color(0.12f, 0.12f, 0.18f),
            "White" => Color.white,
            "Pink" => new Color(1f, 0.62f, 0.68f),
            _ => data.color,
        };

        static void Eyes(Transform body, Vector3 center, float spacing, float size)
        {
            foreach (var side in new[] { -1f, 1f })
            {
                Part(body, PrimitiveType.Sphere, center + new Vector3(side * spacing, 0, 0), Vector3.one * size, new Color(0.12f, 0.12f, 0.18f));
                Part(body, PrimitiveType.Sphere, center + new Vector3(side * spacing + 0.02f, 0.03f, 0.04f), Vector3.one * size * 0.35f, Color.white);
            }
        }

        static void Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var p = GameObject.CreatePrimitive(type);
            Object.Destroy(p.GetComponent<Collider>());
            p.transform.SetParent(parent, false);
            p.transform.localPosition = pos;
            p.transform.localScale = scale;
            p.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Get(color);
        }
    }
}
