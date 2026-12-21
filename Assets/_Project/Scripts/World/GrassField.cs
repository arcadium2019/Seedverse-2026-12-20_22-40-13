using System.Collections.Generic;
using Seedverse.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Seedverse.World
{
    /// <summary>
    /// Herbe en volume : des milliers de touffes dessinées directement par la carte graphique (instances),
    /// par morceaux de 16 m autour du joueur. Fleurs dans les plaines. Pas d'herbe sous les constructions,
    /// les arbres et les rochers (vérifié régulièrement près du joueur).
    /// </summary>
    public class GrassField : MonoBehaviour
    {
        public IslandGenerator island;
        public Collider terrainCollider;
        public float chunkSize = 16f;
        public float drawDistance = 70f;
        public float meadowDensity = 2.6f;   // touffes par m²
        public float forestDensity = 0.7f;
        public float flowerDensity = 0.12f;

        class Layer
        {
            public Material material;
            public Mesh mesh;
            public List<Matrix4x4> all = new();
            public List<Matrix4x4> visible = new();
        }

        class Chunk
        {
            public Vector3 center;
            public Layer[] layers;
        }

        readonly List<Chunk> _chunks = new();
        Mesh _bladeMesh, _flowerMesh;
        int _recheckIndex;

        public void Build(IslandGenerator gen, Collider terrain)
        {
            island = gen;
            terrainCollider = terrain;
            var shader = Shader.Find("Seedverse/Grass");
            if (shader == null || !shader.isSupported) { enabled = false; return; }

            _bladeMesh = BuildBladeMesh();
            _flowerMesh = BuildFlowerMesh();
            var meadow = Mat(shader, new Color(0.36f, 0.66f, 0.38f), new Color(0.72f, 0.93f, 0.56f));
            var forest = Mat(shader, new Color(0.22f, 0.52f, 0.52f), new Color(0.55f, 0.86f, 0.80f));
            var flowerMats = new[]
            {
                Mat(shader, new Color(0.45f, 0.70f, 0.40f), new Color(1f, 0.62f, 0.80f)),
                Mat(shader, new Color(0.45f, 0.70f, 0.40f), new Color(1f, 0.93f, 0.50f)),
                Mat(shader, new Color(0.45f, 0.70f, 0.40f), new Color(0.98f, 0.98f, 1f)),
            };

            var rng = new System.Random(gen.InstanceNumber + 777);
            float half = gen.size * 0.5f;
            int count = Mathf.CeilToInt(gen.size / chunkSize);
            for (int cz = 0; cz < count; cz++)
            for (int cx = 0; cx < count; cx++)
            {
                float x0 = -half + cx * chunkSize, z0 = -half + cz * chunkSize;
                var chunk = new Chunk
                {
                    center = new Vector3(x0 + chunkSize / 2f, 0, z0 + chunkSize / 2f),
                    layers = new[]
                    {
                        new Layer { material = meadow, mesh = _bladeMesh },
                        new Layer { material = forest, mesh = _bladeMesh },
                        new Layer { material = flowerMats[0], mesh = _flowerMesh },
                        new Layer { material = flowerMats[1], mesh = _flowerMesh },
                        new Layer { material = flowerMats[2], mesh = _flowerMesh },
                    }
                };
                chunk.center.y = gen.HeightAt(chunk.center.x, chunk.center.z);

                int samples = Mathf.CeilToInt(chunkSize * chunkSize * meadowDensity);
                for (int i = 0; i < samples; i++)
                {
                    float x = x0 + (float)rng.NextDouble() * chunkSize;
                    float z = z0 + (float)rng.NextDouble() * chunkSize;
                    float y = gen.HeightAt(x, z);
                    var biome = gen.BiomeAt(x, z, y);
                    double roll = rng.NextDouble();
                    float yaw = (float)rng.NextDouble() * 360f;
                    float scale = Mathf.Lerp(0.35f, 0.65f, (float)rng.NextDouble());
                    var pos = new Vector3(x, y - 0.03f, z);

                    if (biome == Biome.Prairie)
                    {
                        if (roll < flowerDensity / meadowDensity)
                            Add(chunk.layers[2 + rng.Next(3)], pos, yaw, Mathf.Lerp(0.8f, 1.1f, (float)rng.NextDouble()));
                        else
                            Add(chunk.layers[0], pos, yaw, scale);
                    }
                    else if (biome == Biome.ForetDeCristal && roll < forestDensity / meadowDensity)
                    {
                        Add(chunk.layers[1], pos, yaw, scale * 0.8f);
                    }
                }

                bool any = false;
                foreach (var l in chunk.layers) if (l.all.Count > 0) any = true;
                if (!any) continue;
                Filter(chunk);
                _chunks.Add(chunk);
            }
        }

        static void Add(Layer layer, Vector3 pos, float yaw, float scale)
        {
            if (layer.all.Count >= 1023) return; // limite d'un dessin en instances
            layer.all.Add(Matrix4x4.TRS(pos, Quaternion.Euler(0, yaw, 0), new Vector3(scale, scale, scale)));
        }

        /// <summary>Retire l'herbe là où quelque chose est posé sur le sol (construction, arbre, rocher...).</summary>
        void Filter(Chunk chunk)
        {
            foreach (var layer in chunk.layers)
            {
                layer.visible.Clear();
                foreach (var m in layer.all)
                {
                    Vector3 p = m.GetColumn(3);
                    if (Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out var hit, 4.5f, ~0, QueryTriggerInteraction.Ignore)
                        && hit.collider != terrainCollider && hit.point.y > p.y - 0.1f)
                        continue;
                    layer.visible.Add(m);
                }
            }
        }

        void Update()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 camPos = cam.transform.position;
            Vector3 fwd = cam.transform.forward; fwd.y = 0; fwd.Normalize();

            // Revérifie un morceau proche par image (constructions posées ou démolies entre-temps).
            if (_chunks.Count > 0)
            {
                for (int tries = 0; tries < _chunks.Count; tries++)
                {
                    _recheckIndex = (_recheckIndex + 1) % _chunks.Count;
                    var c = _chunks[_recheckIndex];
                    if (Flat(c.center - camPos).magnitude < 40f) { Filter(c); break; }
                }
            }

            float maxDist = drawDistance + chunkSize;
            foreach (var chunk in _chunks)
            {
                Vector3 to = Flat(chunk.center - camPos);
                float d = to.magnitude;
                if (d > maxDist) continue;
                if (d > chunkSize * 1.5f && Vector3.Dot(to / d, fwd) < -0.3f) continue; // derrière la caméra
                foreach (var layer in chunk.layers)
                {
                    if (layer.visible.Count == 0) continue;
                    var rp = new RenderParams(layer.material)
                    {
                        shadowCastingMode = ShadowCastingMode.Off,
                        receiveShadows = true,
                        worldBounds = new Bounds(chunk.center, new Vector3(chunkSize, 60f, chunkSize)),
                    };
                    Graphics.RenderMeshInstanced(rp, layer.mesh, 0, layer.visible);
                }
            }
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);

        static Material Mat(Shader shader, Color bottom, Color tip)
        {
            var m = new Material(shader) { enableInstancing = true };
            m.SetColor("_BaseColor", bottom);
            m.SetColor("_TipColor", tip);
            return m;
        }

        /// <summary>Touffe : 3 brins effilés croisés, 1 m de haut (mis à l'échelle par instance).</summary>
        public static Mesh BuildBladeMesh()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int b = 0; b < 3; b++)
            {
                float a = b * 60f * Mathf.Deg2Rad;
                Vector3 right = new(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 lean = new Vector3(-right.z, 0, right.x) * 0.12f * (b - 1);
                int s = verts.Count;
                verts.Add(-right * 0.09f); uvs.Add(new Vector2(0, 0));
                verts.Add(right * 0.09f); uvs.Add(new Vector2(1, 0));
                verts.Add(-right * 0.05f + Vector3.up * 0.55f + lean * 0.5f); uvs.Add(new Vector2(0, 0.55f));
                verts.Add(right * 0.05f + Vector3.up * 0.55f + lean * 0.5f); uvs.Add(new Vector2(1, 0.55f));
                verts.Add(Vector3.up * 1f + lean); uvs.Add(new Vector2(0.5f, 1f));
                tris.AddRange(new[] { s, s + 2, s + 1, s + 1, s + 2, s + 3, s + 2, s + 4, s + 3 });
            }
            var mesh = new Mesh { name = "Touffe d'herbe" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Fleur : une tige et une petite corolle en croix, colorée par la « pointe ».</summary>
        static Mesh BuildFlowerMesh()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            // Tige
            verts.Add(new Vector3(-0.02f, 0, 0)); uvs.Add(new Vector2(0, 0));
            verts.Add(new Vector3(0.02f, 0, 0)); uvs.Add(new Vector2(1, 0));
            verts.Add(new Vector3(0, 0.4f, 0)); uvs.Add(new Vector2(0.5f, 0.3f));
            tris.AddRange(new[] { 0, 2, 1 });
            // Corolle : deux losanges croisés, entièrement couleur « pointe »
            for (int k = 0; k < 2; k++)
            {
                Vector3 r = k == 0 ? Vector3.right : Vector3.forward;
                int s = verts.Count;
                verts.Add(new Vector3(0, 0.33f, 0)); uvs.Add(new Vector2(0.5f, 1f));
                verts.Add(r * 0.1f + Vector3.up * 0.42f); uvs.Add(new Vector2(1f, 1f));
                verts.Add(new Vector3(0, 0.52f, 0)); uvs.Add(new Vector2(0.5f, 1f));
                verts.Add(-r * 0.1f + Vector3.up * 0.42f); uvs.Add(new Vector2(0f, 1f));
                tris.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }
            var mesh = new Mesh { name = "Fleur" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
