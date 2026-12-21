using System.Collections.Generic;
using Seedverse.Building;
using Seedverse.Core;
using Seedverse.Harvesting;
using Seedverse.Inventory;
using Seedverse.Sound;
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

        CreatureVisual _visual;
        readonly List<WorldPickup> _dropped = new();

        /// <summary>Au plus 3 œufs non ramassés par animal, pour ne pas en remplir l'île.</summary>
        bool CanDropMore()
        {
            _dropped.RemoveAll(p => p == null);
            return _dropped.Count < MaxProduct;
        }
        Vector3 _target;
        float _nextTargetTime;
        float _restUntil;
        float _speed;
        float _turnVelocity;
        float _avoidSide = 1f;
        bool _catchingUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); Island = null; }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            _visual = GetComponent<CreatureVisual>();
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
            if (dt <= 0f) return;
            var player = Camera.main != null ? Camera.main.transform.root : null;
            Vector3 start = transform.position, pos = start;
            float wanted = 0f;
            bool follow = following && player != null;

            if (follow)
            {
                // Écart entre départ et arrêt, pour ne pas hésiter à chaque petit pas du joueur.
                _target = player.position;
                float distance = Vector3.Distance(Flat(pos), Flat(_target));
                if (distance > 3f) _catchingUp = true;
                else if (distance < 2.4f) _catchingUp = false;
                if (_catchingUp) wanted = Mathf.Clamp((distance - 1.8f) * 1.8f, 1.2f, MaxSpeed);
            }
            else if (Time.time >= _restUntil)
            {
                // Balade, pause, balade...
                if (Time.time >= _nextTargetTime || Vector3.Distance(Flat(pos), Flat(_target)) < 0.35f) Rest();
                else wanted = WalkSpeed;
            }

            Vector3 dir = Flat(_target) - Flat(pos);
            float yaw = transform.eulerAngles.y;
            if (wanted > 0f && dir.sqrMagnitude > 0.09f)
            {
                dir.Normalize();
                if (AnimalAhead(pos, dir)) wanted *= 0.3f; // pas de bousculade : il ralentit et contourne
                // Les clôtures, portillons fermés et murs arrêtent toujours les animaux, même quand ils te suivent.
                // Bloqué : on essaie de longer l'obstacle (45° puis 90°), en gardant le même côté.
                Vector3? free = null;
                foreach (float angle in new[] { 0f, 45f, -45f, 90f, -90f })
                {
                    Vector3 d = Quaternion.Euler(0f, angle * _avoidSide, 0f) * dir;
                    if (Blocked(pos + d * wanted * dt, d)) continue;
                    if (angle < 0f) _avoidSide = -_avoidSide;
                    free = d;
                    break;
                }

                if (free is Vector3 heading)
                {
                    // Il se tourne d'abord, puis avance droit devant lui.
                    yaw = Mathf.SmoothDampAngle(yaw, Quaternion.LookRotation(heading).eulerAngles.y, ref _turnVelocity, follow ? 0.15f : 0.35f, follow ? 360f : 160f, dt);
                    Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    wanted *= Mathf.Clamp01(Vector3.Dot(forward, heading) * 1.4f - 0.3f);
                    _speed = Mathf.MoveTowards(_speed, wanted, 7f * dt);
                    if (!Blocked(pos + forward * _speed * dt, forward)) pos += forward * _speed * dt;
                    else if (!Blocked(pos + heading * _speed * dt, heading)) pos += heading * _speed * dt;
                    else _speed = 0f;
                }
                else
                {
                    _speed = 0f;
                    _turnVelocity = 0f;
                    if (!follow) Rest();
                }
            }
            else
            {
                // Arrêt en douceur ; l'animal qui te suit se tourne vers toi.
                _speed = Mathf.MoveTowards(_speed, 0f, 7f * dt);
                Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                if (_speed > 0f && !Blocked(pos + forward * _speed * dt, forward)) pos += forward * _speed * dt;
                if (follow && dir.sqrMagnitude > 0.09f && Vector3.Angle(forward, dir) > 20f)
                    yaw = Mathf.SmoothDampAngle(yaw, Quaternion.LookRotation(dir).eulerAngles.y, ref _turnVelocity, 0.3f, 300f, dt);
                else _turnVelocity = 0f;
            }

            pos = KeepApart(pos, dt);
            pos.y = GroundAt(pos);
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            if (_visual == null) return;
            if (Mathf.Abs(pos.y - start.y) > 0.08f) _visual.AbsorbStep((pos.y - start.y) / transform.localScale.y);
            _visual.Tick(Vector3.Distance(Flat(pos), Flat(start)) / dt, _turnVelocity, transform.localScale.x, dt);
        }

        bool AnimalAhead(Vector3 pos, Vector3 dir)
        {
            foreach (var other in All)
            {
                if (other == this || other.data == null) continue;
                Vector3 to = Flat(other.transform.position) - Flat(pos);
                if (to.magnitude < BodyRadius + other.BodyRadius && Vector3.Dot(to.normalized, dir) > 0.3f) return true;
            }
            return false;
        }

        /// <summary>Les animaux s'écartent doucement les uns des autres, sans jamais être poussés dans un obstacle.</summary>
        Vector3 KeepApart(Vector3 pos, float dt)
        {
            Vector3 push = Vector3.zero;
            foreach (var other in All)
            {
                if (other == this || other.data == null) continue;
                Vector3 away = Flat(pos) - Flat(other.transform.position);
                float overlap = BodyRadius + other.BodyRadius - away.magnitude;
                if (overlap < 0.03f || Mathf.Abs(pos.y - other.transform.position.y) > 1f) continue;
                if (away.sqrMagnitude < 0.0001f) away = Quaternion.Euler(0f, All.IndexOf(this) * 77f, 0f) * Vector3.forward;
                // Le plus gros bouge moins que le petit.
                push += away.normalized * overlap * 2f * other.BodyRadius / (BodyRadius + other.BodyRadius);
            }
            if (push == Vector3.zero) return pos;
            Vector3 step = Vector3.ClampMagnitude(push * 6f, 2.5f) * Mathf.Min(dt, 0.05f);
            // Contre une clôture, il glisse le long au lieu de rester coincé.
            foreach (float angle in new[] { 0f, 60f, -60f, 90f, -90f })
            {
                Vector3 d = Quaternion.Euler(0f, angle, 0f) * step;
                if (!Blocked(pos + d, d.normalized)) return pos + d;
            }
            return pos;
        }

        const float MaxSpeed = 4.5f;
        float WalkSpeed => data.shape == CreatureShape.Moumou ? 1.2f : 1f;

        /// <summary>Petite pause sur place, puis nouvelle destination.</summary>
        void Rest()
        {
            _restUntil = Time.time + Random.Range(2f, 6f);
            PickWanderTarget();
            _nextTargetTime = _restUntil + Random.Range(5f, 10f);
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

        void Jump()
        {
            if (_visual != null) _visual.Jump();
            GameAudio.Voice(this, true);
        }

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
            GameAudio.Voice(baby, true);
            Notifications.Push($"Un bébé {data.displayName} est né !");
        }
    }
}
