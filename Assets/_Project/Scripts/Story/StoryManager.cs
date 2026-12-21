using System.Collections.Generic;
using Seedverse.Building;
using Seedverse.Core;
using Seedverse.Farming;
using Seedverse.Inventory;
using Seedverse.Sound;
using Seedverse.World;
using UnityEngine;

namespace Seedverse.Story
{
    /// <summary>
    /// Fil de l'histoire : suit les objectifs, écrit les messages du terminal et fait apparaître les glitchs.
    /// Les objectifs regardent l'état du monde : une base déjà construite compte tout de suite.
    /// </summary>
    public class StoryManager : MonoBehaviour
    {
        public static StoryManager Instance { get; private set; }

        public IslandGenerator generator;

        readonly HashSet<string> _completed = new();
        readonly HashSet<string> _glitchesFound = new();
        public readonly List<string> Logs = new();

        public int Planted { get; private set; }
        public int Slept { get; private set; }
        public bool DuplicateDone { get; private set; }
        public bool Unread { get; set; }
        public int ActIndex { get; private set; }
        public bool AllActsDone => ActIndex >= StoryContent.Acts.Count;
        public StoryContent.Act CurrentAct => AllActsDone ? null : StoryContent.Acts[ActIndex];
        public int CompletedCount => _completed.Count;

        float _nextCheck;
        GlitchObject _missingTexture;
        readonly Dictionary<BuildShape, int> _pieceCounts = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        // ---------- Démarrage ----------

        public void StartNew()
        {
            AddLog(string.Format(StoryContent.IntroLog, InstanceText));
            Notifications.Push("Un terminal clignote près du point de départ...");
            Refresh();
        }

        public void Restore(List<string> completed, List<string> logs, List<string> glitches, int planted, int slept, bool dupDone, bool unread)
        {
            _completed.Clear();
            if (completed != null) foreach (var c in completed) _completed.Add(c);
            _glitchesFound.Clear();
            if (glitches != null) foreach (var g in glitches) _glitchesFound.Add(g);
            Logs.Clear();
            if (logs != null) Logs.AddRange(logs);
            Planted = planted;
            Slept = slept;
            DuplicateDone = dupDone;
            Unread = unread;

            if (Logs.Count == 0)
            {
                // Ancienne sauvegarde, d'avant l'étape 5 : l'histoire démarre maintenant.
                StartNew();
                return;
            }
            Refresh();
        }

        public List<string> CompletedIds => new(_completed);
        public List<string> GlitchIds => new(_glitchesFound);
        public string InstanceText => generator != null ? generator.InstanceNumber.ToString("N0") : "?";

        // ---------- Suivi ----------

        void Update()
        {
            if (Time.time < _nextCheck) return;
            _nextCheck = Time.time + 0.5f;
            Refresh();
        }

        void Refresh()
        {
            CountPiecesNow();
            ActIndex = 0;
            while (!AllActsDone)
            {
                var act = CurrentAct;
                bool actDone = true;
                foreach (var o in act.objectives)
                {
                    if (_completed.Contains(o.id)) continue;
                    if (o.progress(this) >= o.target)
                    {
                        _completed.Add(o.id);
                        AddLog(o.log);
                        Notifications.Push($"Tâche accomplie : {o.text}");
                        Sfx.Play("objective", 0.8f, 0f);
                    }
                    else actDone = false;
                }
                if (!actDone) break;

                string doneKey = "act_done_" + ActIndex;
                if (!_completed.Contains(doneKey))
                {
                    _completed.Add(doneKey);
                    AddLog(string.Format(act.completeLog, InstanceText));
                    GlitchFX.Trigger(1.2f);
                }
                ActIndex++;
            }
            UpdateGlitches();
        }

        void CountPiecesNow()
        {
            _pieceCounts.Clear();
            foreach (var p in FindObjectsByType<BuildPiece>(FindObjectsSortMode.None))
            {
                _pieceCounts.TryGetValue(p.Shape, out int n);
                _pieceCounts[p.Shape] = n + 1;
            }
        }

        public int CountPieces(BuildShape shape) => _pieceCounts.TryGetValue(shape, out int n) ? n : 0;

        /// <summary>Graines plantées depuis le début, au moins égal aux parcelles plantées en ce moment.</summary>
        public int PlantedProgress
        {
            get
            {
                int now = 0;
                foreach (var plot in FindObjectsByType<FarmPlot>(FindObjectsSortMode.None)) if (!plot.IsEmpty) now++;
                return Mathf.Max(Planted, now);
            }
        }

        public int Progress(StoryContent.Objective o) => _completed.Contains(o.id) ? o.target : Mathf.Min(o.target, o.progress(this));
        public bool IsDone(StoryContent.Objective o) => _completed.Contains(o.id);

        void AddLog(string text)
        {
            Logs.Add(text);
            Unread = true;
        }

        // ---------- Événements ----------

        public void OnPlanted() => Planted++;
        public void OnSlept() => Slept++;

        /// <summary>Glitch 3 : la prochaine récolte est dupliquée, une seule fois.</summary>
        public void OnHarvested(PlayerInventory inventory, ItemData item, int amount)
        {
            if (DuplicateDone || item == null || CountObjectivesDone() < StoryContent.DuplicateAfter) return;
            DuplicateDone = true;
            inventory.Add(item, amount);
            GlitchFX.Trigger(0.8f);
            Notifications.Push($"+{amount} {item.displayName} ... ? (copie)");
            FoundGlitch(StoryContent.DuplicateId, StoryContent.DuplicateLog);
        }

        int CountObjectivesDone()
        {
            int n = 0;
            foreach (var id in _completed) if (!id.StartsWith("act_done_")) n++;
            return n;
        }

        // ---------- Glitchs ----------

        void UpdateGlitches()
        {
            if (_missingTexture == null && CountObjectivesDone() >= StoryContent.MissingTextureAfter && generator != null)
                _missingTexture = GlitchObject.SpawnMissingTextureRock(generator);
        }

        public bool IsGlitchFound(string id) => _glitchesFound.Contains(id);

        public void FoundGlitch(string id, string log)
        {
            if (!_glitchesFound.Add(id)) return;
            AddLog(log);
            Notifications.Push("Anomalie signalée sur le terminal");
        }
    }
}
