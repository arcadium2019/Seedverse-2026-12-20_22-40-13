using System;
using System.Collections.Generic;

namespace Seedverse.Story
{
    /// <summary>
    /// Contenu de l'histoire : objectifs (« tâches de calibration ») et messages du terminal.
    /// Pour ajouter un objectif ou un acte, il suffit d'éditer ce fichier.
    /// </summary>
    public static class StoryContent
    {
        public class Objective
        {
            public string id;
            public string text;
            public int target;
            public Func<StoryManager, int> progress;
            public string log;
        }

        public class Act
        {
            public string title;
            public List<Objective> objectives;
            public string completeLog;
        }

        public const string IntroLog =
            "> Initialisation de l'instance #{0}... OK\n> Sujet détecté. Constantes vitales : normales.\n> Bienvenue. Merci de compléter les tâches de calibration.";

        public static readonly List<Act> Acts = new()
        {
            new Act
            {
                title = "ACTE 1 : LE RÉVEIL",
                objectives = new List<Objective>
                {
                    new() { id = "a1_foundation", text = "Poser une fondation", target = 1,
                        progress = s => s.CountPieces(Building.BuildShape.Foundation),
                        log = "> Ancrage détecté. Coordonnées enregistrées.\n> Le sujet choisit un emplacement. Comportement attendu." },
                    new() { id = "a1_walls", text = "Monter 4 murs (les portes comptent)", target = 4,
                        progress = s => s.CountPieces(Building.BuildShape.Wall) + s.CountPieces(Building.BuildShape.Doorway),
                        log = "> Périmètre stable. Le sujet construit.\n> Note interne : il construit toujours. Ils construisent toujours." },
                    new() { id = "a1_ceiling", text = "Couvrir l'abri d'un plafond", target = 1,
                        progress = s => s.CountPieces(Building.BuildShape.Ceiling),
                        log = "> Abri validé. Protection contre la pluie : OK.\n> Paramètre « pluie » : non défini. Paramètre « ciel » : non défini." },
                    new() { id = "a1_plant", text = "Planter 5 graines", target = 5,
                        progress = s => s.PlantedProgress,
                        log = "> Cycle biologique lancé.\n> Croissance mesurée : 40 fois plus rapide que la référence. Valeur acceptée." },
                    new() { id = "a1_sleep", text = "Dormir dans un lit", target = 1,
                        progress = s => s.Slept,
                        log = "> Sommeil enregistré. Durée : 8 h. Rêves : AUCUN.\n> Anomalie mineure. Ne pas en informer le sujet." },
                },
                completeLog = "> Calibration de l'acte 1 terminée.\n> Instance #{0} stable à 97,3 %.\n> 2 anomalies non corrigées. Prochaine série de tâches : en attente de chargement...",
            },
        };

        // ---------- Glitchs ----------

        public const string BirdId = "glitch_bird";
        public const string BirdLog = "> Entité « oiseau_04 » : animation non chargée.\n> Position figée depuis 00:00:00. Priorité : basse.";
        public const string MissingTextureId = "glitch_texture";
        public const string MissingTextureLog = "> ERREUR : texture « rocher_07.png » introuvable.\n> Remplacement par la texture par défaut. Le sujet a-t-il remarqué ?";
        public const string DuplicateId = "glitch_duplicate";
        public const string DuplicateLog = "> Erreur de copie : objet dupliqué dans l'inventaire du sujet.\n> Correction... échec. Correction... échec. Laisser tel quel.";

        /// <summary>Nombre d'objectifs remplis à partir duquel chaque glitch apparaît.</summary>
        public const int MissingTextureAfter = 2;
        public const int DuplicateAfter = 4;
    }
}
