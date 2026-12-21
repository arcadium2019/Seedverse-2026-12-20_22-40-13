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

            var body = new GameObject("Corps").transform;
            body.SetParent(go.transform, false);

            switch (data.shape)
            {
                case CreatureShape.Moumou:
                    Part(body, PrimitiveType.Sphere, new Vector3(0, 0.75f, 0), new Vector3(1.2f, 1f, 1.4f), data.color);
                    Part(body, PrimitiveType.Sphere, new Vector3(0, 0.95f, 0.75f), new Vector3(0.6f, 0.55f, 0.5f), data.accentColor);
                    Eyes(body, new Vector3(0, 1.05f, 0.98f), 0.17f, 0.12f);
                    foreach (var x in new[] { -0.35f, 0.35f })
                    foreach (var z in new[] { -0.4f, 0.4f })
                        Part(body, PrimitiveType.Cylinder, new Vector3(x, 0.18f, z), new Vector3(0.2f, 0.18f, 0.2f), data.accentColor);
                    go.AddComponent<SphereCollider>().center = new Vector3(0, 0.75f, 0);
                    go.GetComponent<SphereCollider>().radius = 0.65f;
                    break;

                case CreatureShape.Picoti:
                    Part(body, PrimitiveType.Sphere, new Vector3(0, 0.45f, 0), new Vector3(0.7f, 0.7f, 0.75f), data.color);
                    Part(body, PrimitiveType.Cube, new Vector3(0, 0.5f, 0.42f), new Vector3(0.18f, 0.1f, 0.18f), data.accentColor);
                    Part(body, PrimitiveType.Sphere, new Vector3(0, 0.85f, 0), new Vector3(0.15f, 0.2f, 0.15f), data.accentColor);
                    Eyes(body, new Vector3(0, 0.6f, 0.33f), 0.13f, 0.08f);
                    var col = go.AddComponent<SphereCollider>();
                    col.center = new Vector3(0, 0.45f, 0);
                    col.radius = 0.4f;
                    break;
            }

            var creature = go.AddComponent<Creature>();
            creature.data = data;
            creature.home = position;
            return creature;
        }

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
