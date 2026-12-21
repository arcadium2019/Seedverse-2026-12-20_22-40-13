using Seedverse.Core;
using Seedverse.World;
using UnityEngine;

namespace Seedverse.Story
{
    /// <summary>Objet « bugué » de la simulation. E pour l'examiner : un message s'ajoute au terminal.</summary>
    public class GlitchObject : MonoBehaviour
    {
        public string glitchId;
        public string log;
        public string label = "???";

        Renderer[] _renderers;
        Material[] _normal;
        float _nextFlicker;

        void Start()
        {
            _renderers = GetComponentsInChildren<Renderer>();
            _normal = new Material[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++) _normal[i] = _renderers[i].sharedMaterial;
            _nextFlicker = Time.time + Random.Range(1f, 3f);
        }

        void Update()
        {
            // Clignotement magenta de temps en temps.
            if (Time.time < _nextFlicker) return;
            bool on = _renderers.Length > 0 && _renderers[0].sharedMaterial == _normal[0];
            var flicker = MaterialLibrary.Get(GlitchFX.Magenta);
            for (int i = 0; i < _renderers.Length; i++) _renderers[i].sharedMaterial = on ? flicker : _normal[i];
            _nextFlicker = Time.time + (on ? 0.08f : Random.Range(1.5f, 4f));
        }

        public void Examine()
        {
            GlitchFX.Trigger(0.4f);
            var story = StoryManager.Instance;
            if (story == null) return;
            if (story.IsGlitchFound(glitchId)) Notifications.Push("Déjà signalé sur le terminal");
            else story.FoundGlitch(glitchId, log);
        }

        // ---------- Glitch 1 : oiseau figé en plein vol ----------

        public static GlitchObject SpawnFrozenBird(IslandGenerator island, Vector3 near)
        {
            var pos = FindSpot(island, near, 10f, 18f, 1234);
            pos.y += 2.1f;
            var root = new GameObject("Oiseau figé");
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, 40f, 0));
            var white = new Color(0.98f, 0.98f, 1f);
            Part(root.transform, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.35f, 0.3f, 0.5f), white);
            Part(root.transform, PrimitiveType.Sphere, new Vector3(0, 0.12f, 0.25f), Vector3.one * 0.22f, white);
            Part(root.transform, PrimitiveType.Cube, new Vector3(0, 0.12f, 0.4f), new Vector3(0.06f, 0.05f, 0.12f), new Color(1f, 0.7f, 0.3f));
            Part(root.transform, PrimitiveType.Cube, new Vector3(-0.4f, 0.12f, 0), new Vector3(0.6f, 0.03f, 0.25f), white).transform.localRotation = Quaternion.Euler(0, 0, 25f);
            Part(root.transform, PrimitiveType.Cube, new Vector3(0.4f, 0.12f, 0), new Vector3(0.6f, 0.03f, 0.25f), white).transform.localRotation = Quaternion.Euler(0, 0, -25f);
            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.6f;
            var g = root.AddComponent<GlitchObject>();
            g.glitchId = StoryContent.BirdId;
            g.log = StoryContent.BirdLog;
            g.label = "Un oiseau... immobile";
            return g;
        }

        // ---------- Glitch 2 : rocher à la texture manquante ----------

        public static GlitchObject SpawnMissingTextureRock(IslandGenerator island)
        {
            var pos = FindSpot(island, island.SpawnPoint, 14f, 24f, 5678);
            var root = new GameObject("Rocher sans texture");
            root.transform.position = pos;
            var rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rock.transform.SetParent(root.transform, false);
            rock.transform.localPosition = new Vector3(0, 0.45f, 0);
            rock.transform.localScale = new Vector3(1.8f, 1.2f, 1.5f);
            rock.GetComponent<Renderer>().sharedMaterial = CheckerMaterial();
            var g = root.AddComponent<GlitchObject>();
            g.glitchId = StoryContent.MissingTextureId;
            g.log = StoryContent.MissingTextureLog;
            g.label = "Un rocher étrange";
            return g;
        }

        static Material _checker;

        static Material CheckerMaterial()
        {
            if (_checker != null) return _checker;
            var tex = new Texture2D(8, 8) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                tex.SetPixel(x, y, ((x / 2 + y / 2) % 2 == 0) ? new Color(1f, 0f, 1f) : Color.black);
            tex.Apply();
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            _checker = new Material(shader);
            if (_checker.HasProperty("_BaseMap")) _checker.SetTexture("_BaseMap", tex);
            _checker.mainTexture = tex;
            _checker.mainTextureScale = new Vector2(3f, 3f);
            if (_checker.HasProperty("_BaseMap")) _checker.SetTextureScale("_BaseMap", new Vector2(3f, 3f));
            return _checker;
        }

        // ---------- Utilitaires ----------

        static Vector3 FindSpot(IslandGenerator island, Vector3 near, float minDist, float maxDist, int salt)
        {
            var rng = new System.Random(island.InstanceNumber + salt);
            for (int i = 0; i < 60; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float d = Mathf.Lerp(minDist, maxDist, (float)rng.NextDouble());
                float x = near.x + Mathf.Cos(a) * d, z = near.z + Mathf.Sin(a) * d;
                float h = island.HeightAt(x, z);
                if (h > 1.5f) return new Vector3(x, h, z);
            }
            return new Vector3(near.x + minDist, island.HeightAt(near.x + minDist, near.z), near.z);
        }

        static GameObject Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Get(color);
            return go;
        }
    }
}
