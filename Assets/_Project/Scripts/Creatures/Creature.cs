using System.Collections.Generic;
using Seedverse.Building;
using Seedverse.Core;
using Seedverse.Harvesting;
using Seedverse.Inventory;
using Seedverse.World;
using UnityEngine;

namespace Seedverse.Creatures
{
    /// <summary>
    /// Créature : sauvage, elle se balade. Nourrie 3 fois avec son aliment préféré, elle est apprivoisée.
    /// Contente (nourrie récemment), elle produit 2 fois plus vite et peut se reproduire avec une autre.
    /// </summary>
    public class Creature : MonoBehaviour
    {
        public static readonly List<Creature> All = new();
        public static IslandGenerator Island;

        public CreatureData data;
        public bool tamed;
        public int feedCount;
        public bool following;
        public Vector3 home;
        public float happySeconds;
        public int productReady;
        public float productTimer;
        public float age = 1f;           // 0 = bébé, 1 = adulte
        public float breedCooldown;

        public const int MaxProduct = 3;
        public bool IsAdult => age >= 1f;
        public bool IsHappy => happySeconds > 0f;

        Transform _body;
        readonly List<WorldPickup> _dropped = new();

        /// <summary>Au plus 3 œufs non ramassés par animal, pour ne pas en remplir l'île.</summary>
        bool CanDropMore()
        {
            _dropped.RemoveAll(p => p == null);
            return _dropped.Count < MaxProduct;
        }
        Vector3 _target;
        float _nextTargetTime;
        float _hopTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); Island = null; }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            _body = transform.Find("Corps");
            if (home == Vector3.zero) home = transform.position;
            _target = transform.position;
            ApplyScale();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (happySeconds > 0f) happySeconds -= dt;
            if (breedCooldown > 0f) breedCooldown -= dt;

            if (!IsAdult)
            {
                age = Mathf.Min(1f, age + dt / (data.growUpMinutes * 60f));
                ApplyScale();
            }

            // Œufs gardés « sur l'animal » (ancienne sauvegarde) : on les pose par terre.
            if (data.dropsProductOnGround && productReady > 0 && data.product != null)
            {
                for (int i = 0; i < productReady; i++)
                {
                    var spot = transform.position - transform.forward * 0.5f + new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.3f, 0.3f));
                    spot.y = GroundAt(spot);
                    _dropped.Add(WorldPickup.Spawn(data.product, spot));
                }
                productReady = 0;
            }

            if (tamed && IsAdult && data.product != null && (data.dropsProductOnGround ? CanDropMore() : productReady < MaxProduct))
            {
                productTimer += dt * (IsHappy ? 1f : 0.5f);
                if (productTimer >= data.productMinutes * 60f)
                {
                    productTimer = 0f;
                    if (data.dropsProductOnGround)
                    {
                        var spot = transform.position - transform.forward * 0.5f;
                        spot.y = GroundAt(spot);
                        _dropped.Add(WorldPickup.Spawn(data.product, spot));
                    }
                    else productReady++;
                }
            }

            if (tamed && IsAdult && IsHappy && breedCooldown <= 0f) TryBreed();
            Move(dt);
        }

        // ---------- Déplacement ----------

        void Move(float dt)
        {
            var player = Camera.main != null ? Camera.main.transform.root : null;
            float speed;
            Vector3 pos = transform.position;

            if (following && player != null)
            {
                _target = player.position;
                speed = 4.5f;
                if (Vector3.Distance(Flat(pos), Flat(_target)) < 2.5f) speed = 0f;
            }
            else
            {
                speed = 1.3f;
                if (Time.time >= _nextTargetTime || Vector3.Distance(Flat(pos), Flat(_target)) < 0.3f) PickWanderTarget();
            }

            Vector3 dir = Flat(_target) - Flat(pos);
            bool moving = speed > 0f && dir.sqrMagnitude > 0.09f;
            if (moving)
            {
                dir.Normalize();
                // Les clôtures, portillons fermés et murs arrêtent toujours les animaux, même quand ils te suivent.
                // Bloqué : on essaie de longer l'obstacle (45° puis 90° de chaque côté).
                bool moved = false;
                foreach (float angle in new[] { 0f, 45f, -45f, 90f, -90f })
                {
                    Vector3 d = Quaternion.Euler(0f, angle, 0f) * dir;
                    Vector3 next = pos + d * speed * dt;
                    if (Blocked(next, d)) continue;
                    pos = next;
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), dt * 6f);
                    moved = true;
                    break;
                }
                if (!moved)
                {
                    moving = false;
                    if (!following) PickWanderTarget();
                }
            }
            pos.y = GroundAt(pos);
            transform.position = pos;
            Animate(moving, dt);
        }

        float BodyRadius => (data.shape == CreatureShape.Moumou ? 0.65f : 0.4f) * transform.localScale.x;

        /// <summary>Une clôture ou un mur se trouve-t-il à l'endroit où l'animal veut aller ?</summary>
        bool Blocked(Vector3 next, Vector3 dir)
        {
            float r = BodyRadius;
            // On regarde un peu devant le corps, sur toute sa hauteur.
            Vector3 c = next + dir * 0.1f;
            var hits = Physics.OverlapCapsule(c + Vector3.up * (0.15f + r), c + Vector3.up * (1.2f * transform.localScale.x + 0.2f),
                r, ~0, QueryTriggerInteraction.Ignore);
            foreach (var col in hits)
            {
                var piece = col.GetComponentInParent<BuildPiece>();
                if (piece == null) continue;
                var shape = piece.Shape;
                if (shape == BuildShape.Foundation || shape == BuildShape.Ceiling || shape == BuildShape.FarmPlot) continue;
                // On ne bloque que si l'obstacle est devant (pas derrière, si l'animal est déjà collé).
                Vector3 toObstacle = col.ClosestPoint(c) - transform.position;
                toObstacle.y = 0;
                if (toObstacle.sqrMagnitude < 0.0001f || Vector3.Dot(toObstacle, dir) > 0f) return true;
            }
            return false;
        }

        void PickWanderTarget()
        {
            float radius = tamed ? 5f : 10f;
            for (int i = 0; i < 6; i++)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                var candidate = home + new Vector3(r.x, 0, r.y);
                if (Island == null || Island.HeightAt(candidate.x, candidate.z) > 0.8f) { _target = candidate; break; }
            }
            _nextTargetTime = Time.time + Random.Range(3f, 7f);
        }

        float GroundAt(Vector3 pos)
        {
            var origin = new Vector3(pos.x, pos.y + 1.5f, pos.z);
            float best = float.MinValue;
            foreach (var hit in Physics.RaycastAll(origin, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<Creature>() != null) continue;
                if (hit.collider.GetComponentInParent<Harvestable>() != null) continue;
                var piece = hit.collider.GetComponentInParent<BuildPiece>();
                if (piece != null && piece.Shape != BuildShape.Foundation && piece.Shape != BuildShape.Ceiling && piece.Shape != BuildShape.FarmPlot) continue;
                if (hit.point.y > best) best = hit.point.y;
            }
            if (best > float.MinValue) return best;
            return Island != null ? Island.HeightAt(pos.x, pos.z) : pos.y;
        }

        void Animate(bool moving, float dt)
        {
            if (_body == null) return;
            _hopTime += dt * (moving ? 10f : 2f);
            float hop = moving ? Mathf.Abs(Mathf.Sin(_hopTime)) * 0.18f : Mathf.Sin(_hopTime) * 0.02f;
            float squash = 1f + (moving ? (0.5f - Mathf.Abs(Mathf.Sin(_hopTime))) * 0.12f : 0f);
            _body.localPosition = new Vector3(0, hop, 0);
            _body.localScale = new Vector3(1f / Mathf.Sqrt(squash), squash, 1f / Mathf.Sqrt(squash));
        }

        void ApplyScale() => transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1f, age);

        static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);

        // ---------- Interaction ----------

        public string PromptText(ItemData held)
        {
            string name = IsAdult ? data.displayName : $"Bébé {data.displayName}";
            if (held != null && held == data.favoriteFood)
                return tamed ? $"{name} · E pour nourrir" : $"{name} sauvage · E pour nourrir ({feedCount}/{data.feedsToTame})";
            if (!tamed) return $"{name} sauvage · aime : {data.favoriteFood?.displayName}";
            if (productReady > 0 && !data.dropsProductOnGround) return $"{name} · E pour récolter {productReady} {data.product.displayName}";
            string mood = IsHappy ? "contente" : "a faim";
            return $"{name} ({mood}) · E : {(following ? "reste ici" : "suis-moi")}";
        }

        public void Interact(PlayerInventory inventory)
        {
            var held = inventory.SelectedItem;
            if (held != null && held == data.favoriteFood)
            {
                if (!inventory.TryRemove(held, 1)) return;
                happySeconds = data.happyMinutes * 60f;
                Jump();
                if (!tamed)
                {
                    feedCount++;
                    if (feedCount >= data.feedsToTame)
                    {
                        tamed = true;
                        home = transform.position;
                        Notifications.Push($"{data.displayName} est apprivoisé(e) ! E pour qu'il ou elle te suive.");
                    }
                    else Notifications.Push($"{data.displayName} adore ça ! ({feedCount}/{data.feedsToTame})");
                }
                else Notifications.Push($"{data.displayName} est content(e)");
                return;
            }

            if (!tamed)
            {
                Notifications.Push($"Donne-lui des {data.favoriteFood?.displayName} pour l'apprivoiser");
                return;
            }

            if (productReady > 0 && data.product != null && !data.dropsProductOnGround)
            {
                inventory.Add(data.product, productReady);
                productReady = 0;
                Jump();
                return;
            }

            following = !following;
            if (!following) home = transform.position;
            Notifications.Push(following ? $"{data.displayName} te suit" : $"{data.displayName} reste ici");
        }

        void Jump() => _hopTime = 0f;

        // ---------- Reproduction ----------

        void TryBreed()
        {
            int nearby = 0;
            Creature partner = null;
            foreach (var other in All)
            {
                if (other == this || other.data != data || !other.tamed) continue;
                if (Vector3.Distance(other.home, home) < 12f) nearby++;
                if (partner == null && other.IsAdult && other.IsHappy && other.breedCooldown <= 0f &&
                    Vector3.Distance(other.transform.position, transform.position) < 4f)
                    partner = other;
            }
            if (partner == null) return;
            if (nearby + 1 >= data.maxPerPen)
            {
                breedCooldown = 60f; // enclos plein : on réessaie plus tard
                return;
            }

            breedCooldown = partner.breedCooldown = data.breedCooldownMinutes * 60f;
            var pos = (transform.position + partner.transform.position) / 2f;
            var baby = CreatureFactory.Spawn(data, pos);
            baby.tamed = true;
            baby.age = 0f;
            baby.home = following ? pos : home;
            baby.happySeconds = 60f;
            Notifications.Push($"Un bébé {data.displayName} est né !");
        }
    }
}
