using System.Collections.Generic;
using Seedverse.Building;
using Seedverse.Core;
using Seedverse.Creatures;
using Seedverse.Inventory;
using Seedverse.Player;
using Seedverse.Story;
using Seedverse.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Seedverse.Sound
{
    /// <summary>
    /// Musique, ambiance, pas, cris d'animaux et bourdonnement des glitchs. Se crée tout seul au lancement :
    /// rien à placer dans la scène. F6 : musique, F7 / F8 : volume (réglages gardés d'une partie à l'autre).
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        const string MusicKey = "Seedverse.Music", VolumeKey = "Seedverse.Volume";
        const float MusicVolume = 0.55f, AmbienceVolume = 0.5f, SeaVolume = 0.55f;
        const float GlitchRange = 13f, GlitchCore = 3f;

        class Layer
        {
            public AudioSource source;
            public GlitchAudioFilter filter;
            public float target, fadeSeconds = 4f;

            public void Tick(float dt, float duck)
            {
                float goal = target * duck;
                source.volume = Mathf.MoveTowards(source.volume, goal, dt / fadeSeconds);
                if (source.volume > 0f && !source.isPlaying) source.Play();
                else if (source.volume <= 0f && goal <= 0f && source.isPlaying) source.Stop();
            }
        }

        public static GameAudio Instance { get; private set; }
        /// <summary>0 : loin de tout bug ; 1 : le nez dessus.</summary>
        public float GlitchAmount { get; private set; }
        public string Surface { get; private set; } = "grass";
        public int StepCount { get; private set; }

        Layer _musicDay, _musicNight, _day, _night, _sea;
        DayNightCycle _clock;
        SurvivalStats _survival;
        CharacterController _player;
        IslandGenerator _island;
        PlayerInventory _inventory;

        bool _musicOn;
        int _volume; // 0 à 10
        float _musicSeconds, _silenceUntil;
        float _walked, _airTime;
        float _nextVoice, _nextScan, _lastGlitch;
        bool _bagOpen, _terminalOpen, _buildOpen, _wasSleeping;

        class Hum { public GlitchObject glitch; public AudioSource source; }
        readonly List<Hum> _hums = new();
        readonly List<Creature> _near = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Instance == null && FindAnyObjectByType<FirstPersonController>() != null)
                Instance = new GameObject("Musique et sons").AddComponent<GameAudio>();
        }

        void Awake()
        {
            _clock = FindAnyObjectByType<DayNightCycle>();
            _survival = FindAnyObjectByType<SurvivalStats>();
            _island = FindAnyObjectByType<IslandGenerator>();
            _inventory = FindAnyObjectByType<PlayerInventory>();
            var controller = FindAnyObjectByType<FirstPersonController>();
            if (controller != null) _player = controller.GetComponent<CharacterController>();
            if (_inventory != null) _inventory.OnItemAdded += OnItemAdded;

            _musicOn = PlayerPrefs.GetInt(MusicKey, 1) == 1;
            _volume = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, 9), 0, 10);
            ApplyVolume();

            _musicDay = MakeLayer("Music/day", true);
            _musicNight = MakeLayer("Music/night", true);
            _day = MakeLayer("Ambience/day", false);
            _night = MakeLayer("Ambience/night", false);
            _sea = MakeLayer("Ambience/sea", false);
            _sea.fadeSeconds = 2.5f;
            _nextVoice = Time.time + 4f;
        }

        void OnDestroy()
        {
            if (_inventory != null) _inventory.OnItemAdded -= OnItemAdded;
            if (Instance == this) Instance = null;
        }

        Layer MakeLayer(string path, bool distorts)
        {
            var go = new GameObject(path);
            go.transform.SetParent(transform, false);
            var layer = new Layer { source = go.AddComponent<AudioSource>() };
            layer.source.playOnAwake = false;
            layer.source.loop = true;
            layer.source.volume = 0f;
            layer.source.spatialBlend = 0f;
            layer.source.priority = 0;
            layer.source.clip = AudioLibrary.Loop(path);
            if (distorts) layer.filter = go.AddComponent<GlitchAudioFilter>();
            return layer;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Keys();
            UpdateGlitch(dt);
            UpdateMusic(dt);
            UpdateSteps(dt);
            UpdateVoices();
            UpdateInterface();
        }

        // ---------- Réglages ----------

        void Keys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f6Key.wasPressedThisFrame)
            {
                _musicOn = !_musicOn;
                PlayerPrefs.SetInt(MusicKey, _musicOn ? 1 : 0);
                Notifications.Push(_musicOn ? "Musique activée" : "Musique coupée");
                if (_musicOn) { _silenceUntil = 0f; _musicSeconds = 0f; }
            }
            int change = (kb.f8Key.wasPressedThisFrame ? 1 : 0) - (kb.f7Key.wasPressedThisFrame ? 1 : 0);
            if (change == 0) return;
            _volume = Mathf.Clamp(_volume + change, 0, 10);
            PlayerPrefs.SetInt(VolumeKey, _volume);
            ApplyVolume();
            Sfx.Play("pickup", 0.6f);
            Notifications.Push($"Volume : {_volume * 10} %");
        }

        // Au carré : chaque cran s'entend de façon régulière.
        void ApplyVolume() => AudioListener.volume = _volume * _volume / 100f;

        // ---------- Musique et ambiance ----------

        void UpdateMusic(float dt)
        {
            bool night = _clock != null && (_clock.Hour >= 19.5f || _clock.Hour < 6f);
            float awake = _survival != null ? 1f - _survival.Fade * 0.85f : 1f;

            // Deux tours de musique, puis une pause où l'on n'entend que l'île : elle reste agréable longtemps.
            bool playing = _musicOn && Time.time >= _silenceUntil;
            if (playing)
            {
                _musicSeconds += dt;
                var clip = (night ? _musicNight : _musicDay).source.clip;
                if (clip != null && _musicSeconds > clip.length * 2f - 5f)
                {
                    _musicSeconds = 0f;
                    _silenceUntil = Time.time + Random.Range(40f, 75f);
                }
            }
            _musicDay.target = playing && !night ? MusicVolume : 0f;
            _musicNight.target = playing && night ? MusicVolume : 0f;

            Vector3 p = _player != null ? _player.transform.position : Vector3.zero;
            float sea = 1f - Mathf.InverseLerp(0.4f, 4.5f, p.y); // l'eau est à hauteur 0
            _day.target = night ? 0f : AmbienceVolume * (1f - 0.5f * sea);
            _night.target = night ? AmbienceVolume * (1f - 0.4f * sea) : 0f;
            _sea.target = SeaVolume * sea * sea;

            _musicDay.filter.Amount = _musicNight.filter.Amount = GlitchAmount;
            _musicDay.Tick(dt, awake);
            _musicNight.Tick(dt, awake);
            _day.Tick(dt, awake);
            _night.Tick(dt, awake);
            _sea.Tick(dt, awake);
        }

        // ---------- Glitchs ----------

        void UpdateGlitch(float dt)
        {
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 1f;
                foreach (var g in FindObjectsByType<GlitchObject>(FindObjectsSortMode.None))
                    if (!_hums.Exists(h => h.glitch == g)) AddHum(g);
            }

            float wanted = 0f;
            var story = StoryManager.Instance;
            _hums.RemoveAll(h => h.glitch == null);
            foreach (var h in _hums)
            {
                // Un bug déjà signalé reste étrange, mais ne gâche plus la musique d'une base construite à côté.
                bool found = story != null && story.IsGlitchFound(h.glitch.glitchId);
                float strength = found ? 0.6f : 1f;
                h.source.volume = 0.5f * strength;
                if (_player == null) continue;
                float d = Vector3.Distance(_player.transform.position, h.glitch.transform.position);
                wanted = Mathf.Max(wanted, Mathf.InverseLerp(GlitchRange, GlitchCore, d) * strength);
            }
            if (GlitchFX.Active) wanted = 1f;
            GlitchAmount = Mathf.MoveTowards(GlitchAmount, wanted, dt * (GlitchFX.Active ? 8f : 0.8f));

            if (GlitchFX.Until > _lastGlitch && GlitchFX.Active) Sfx.Play("glitch", 0.6f, 0.1f);
            _lastGlitch = GlitchFX.Until;
        }

        void AddHum(GlitchObject g)
        {
            var s = g.gameObject.AddComponent<AudioSource>();
            s.clip = AudioLibrary.Sfx("glitch_loop");
            s.loop = true;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 1.5f;
            s.maxDistance = GlitchRange;
            s.volume = 0f;
            s.Play();
            _hums.Add(new Hum { glitch = g, source = s });
        }

        // ---------- Pas ----------

        void UpdateSteps(float dt)
        {
            if (_player == null || !_player.enabled || dt <= 0f) return;
            if (_survival != null && _survival.IsSleeping) { _airTime = _walked = 0f; return; }
            if (!_player.isGrounded) { _airTime += dt; return; }

            if (_airTime > 0.25f) { Step(1f); _walked = 0f; } // réception d'un saut
            _airTime = 0f;

            Vector3 v = _player.velocity;
            float speed = new Vector2(v.x, v.z).magnitude;
            if (speed < 0.4f) { _walked = 1.2f; return; } // le premier pas part vite
            _walked += speed * dt;
            float stride = Mathf.Lerp(2.1f, 3f, Mathf.InverseLerp(5f, 8.5f, speed));
            if (_walked < stride) return;
            _walked = 0f;
            Step(speed > 6.5f ? 0.7f : 0.5f);
        }

        void Step(float volume)
        {
            Surface = SurfaceUnderPlayer();
            StepCount++;
            Sfx.Play("step_" + Surface, volume, 0.07f);
        }

        string SurfaceUnderPlayer()
        {
            Vector3 feet = _player.transform.TransformPoint(_player.center) + Vector3.down * _player.height * 0.5f;
            BuildPiece piece = null;
            float best = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(feet + Vector3.up * 0.5f, Vector3.down, 1.1f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == _player || hit.distance > best) continue;
                best = hit.distance;
                piece = hit.collider.GetComponentInParent<BuildPiece>();
            }
            if (piece != null) return piece.Shape == BuildShape.FarmPlot ? "grass" : "wood";
            if (feet.y < 0f) return "water";
            if (_island == null) return "grass";
            return _island.BiomeAt(feet.x, feet.z, _island.HeightAt(feet.x, feet.z)) switch
            {
                Biome.Plage => "sand",
                Biome.Collines => "stone",
                _ => "grass",
            };
        }

        // ---------- Animaux ----------

        /// <summary>Un seul animal proche s'exprime à la fois, au hasard : un grand troupeau ne devient pas une cacophonie.</summary>
        void UpdateVoices()
        {
            if (Time.time < _nextVoice || _player == null) return;
            _near.Clear();
            foreach (var c in Creature.All)
                if (c.data != null && Vector3.Distance(c.transform.position, _player.transform.position) < 20f) _near.Add(c);
            bool night = _clock != null && _clock.IsNight;
            _nextVoice = Time.time + Random.Range(4f, 9f) * (night ? 2.5f : 1f) / (1f + 0.12f * Mathf.Min(8, _near.Count));
            if (_near.Count == 0 || (_survival != null && _survival.IsSleeping)) return;
            Voice(_near[Random.Range(0, _near.Count)], false);
        }

        public static void Voice(Creature c, bool happy)
        {
            string name = c.data.shape == CreatureShape.Moumou ? "moumou" : "picoti";
            // Les bébés ont une voix plus aiguë ; chaque adulte a la sienne.
            float own = 1f + (Mathf.Abs(c.GetHashCode()) % 7 - 3) * 0.02f;
            Sfx.PlayAt(happy ? name + "_happy" : name, c.transform.position + Vector3.up * 0.5f, happy ? 0.8f : 0.6f,
                own * Mathf.Lerp(1.5f, 1f, c.age));
        }

        // ---------- Interface ----------

        void OnItemAdded(ItemData item, int count) => Sfx.Play("pickup", 0.45f, 0.08f);

        void UpdateInterface()
        {
            Edge(ref _bagOpen, UIState.InventoryOpen, "ui_open", "ui_close");
            Edge(ref _buildOpen, UIState.BuildMenuOpen, "ui_open", "ui_close");
            Edge(ref _terminalOpen, UIState.TerminalOpen, "terminal", "ui_close");

            bool sleeping = _survival != null && _survival.IsSleeping;
            Edge(ref _wasSleeping, sleeping, "sleep", "wake");
        }

        static void Edge(ref bool was, bool now, string on, string off)
        {
            if (was == now) return;
            was = now;
            Sfx.Play(now ? on : off, 0.6f, 0f);
        }
    }
}
