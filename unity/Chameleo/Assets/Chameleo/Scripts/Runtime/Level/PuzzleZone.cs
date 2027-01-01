using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>Palier d'une map : objectif, point de contrôle, condition de réussite et ordres des bots.</summary>
    public abstract class PuzzleZone : MonoBehaviour
    {
        public int index;
        public string title;
        [TextArea] public string objective;
        public SpawnGroup checkpoint;
        public Transform exitPoint;
        [Tooltip("Ligne de sortie : tous les personnages doivent la franchir (axe Z local = sens de la progression)")]
        public Transform exitLine;

        public bool IsStarted { get; private set; }
        public bool IsComplete { get; private set; }
        public float StartTime { get; private set; }
        public float Elapsed => IsStarted ? Time.time - StartTime : 0f;

        public virtual void Begin()
        {
            if (IsStarted) return;
            IsStarted = true;
            StartTime = Time.time;
            GameEvents.RaisePalierStarted(index, title);
            var dir = LevelDirector.Current;
            int total = dir ? dir.zones.Length - 1 : index;
            bool finale = dir && dir.zones.Length > 0 && dir.zones[dir.zones.Length - 1] == this;
            ObjectiveTracker.Begin(gameObject.scene.name, index, total, finale, GameText.For(gameObject.scene.name, index, title, objective));
        }

        protected void Complete()
        {
            if (IsComplete) return;
            IsComplete = true;
            OnCompleted();
            AudioManager.Play(Sfx.PalierComplete, transform.position);
            AffectionGauge.Add(4f, null);
            GameEvents.RaisePalierCompleted(index, title);
            ObjectiveTracker.Complete(gameObject.scene.name, index);
        }

        /// <summary>Marque le palier comme réussi sans le jouer (reprise à un point de contrôle, tests).</summary>
        public void ForceComplete()
        {
            bool muted = ObjectiveTracker.Muted;
            ObjectiveTracker.Muted = true;                     // palier sauté : pas d'objectif éclair ni de fête
            try
            {
                if (!IsStarted) Begin();
                OnForceComplete();
                Complete();
            }
            finally { ObjectiveTracker.Muted = muted; }
        }

        /// <summary>Précise l'objectif du palier quand une étape est franchie (télé uniquement).</summary>
        protected void Refine(string instruction) => ObjectiveTracker.Refine(gameObject.scene.name, index, instruction);

        protected virtual void OnForceComplete() { }
        protected virtual void OnCompleted() { }

        /// <summary>Essais réussis à l'intérieur de l'épreuve (manche gagnée, couleur juste…) : un de plus, l'équipe n'est pas bloquée.</summary>
        public virtual int StepsDone => 0;

        /// <summary>Ordre pour un bot pendant ce palier.</summary>
        public virtual BotOrder GetOrder(ChameleonCharacter bot) => DefaultOrder(bot);

        /// <summary>Indication contextuelle affichée à l'écran pour ce personnage (null = rien).</summary>
        public virtual string HintFor(ChameleonCharacter c) => null;

        /// <summary>Consigne affichée dès l'arrivée et gardée <see cref="CaleaTutor.ArrivalLife"/> s, sans attendre que l'équipe soit bloquée (null = non).</summary>
        public virtual string ArrivalHint => null;

        /// <summary>Vrai si le groupe semble bloqué et qu'un indice de Caléane aiderait.</summary>
        public virtual bool WantsReveal => false;

        /// <summary>Voir les dangers cachés, c'est ici résoudre l'énigme : un bot Caléa laisse d'abord les joueurs chercher.</summary>
        public virtual bool HoldsVigilance => false;

        /// <summary>Attendre sur un appui précaire fait partie de l'énigme (nénuphar circulaire, rochers aux poissons) :
        /// personne n'y est « isolé », et on ne propose pas de l'en tirer.</summary>
        public virtual bool WaitingOnUnsafeGroundExpected => false;
        /// <summary>Après une chute, chacun reprend au dernier endroit sûr du palier. Faux pour une règle collective (tout le groupe recommence).</summary>
        public virtual bool KeepsProgressOnFall => true;
        /// <summary>Long passage étroit : sans endroit sûr dans sa trace, on reprend près d'un coéquipier plutôt qu'à l'entrée, loin derrière.</summary>
        public virtual bool RejoinsTeamOnFall => false;

        /// <summary>Endroit de reprise propre au palier (traversée de rochers, où aucun sol n'est « sûr »). Faux : règle commune.</summary>
        public virtual bool TryResume(ChameleonCharacter c, out Vector3 spot) { spot = default; return false; }
        [Tooltip("Rayon coopératif supplémentaire (m) pendant ce palier : une énigme qui demande de s'écarter")] public float coopSpreadBonus;
        public virtual float CoopSpreadBonus => coopSpreadBonus;

        /// <summary>Ce joueur reste en arrière exprès, pour ouvrir le passage aux autres : les bots avancent au lieu de l'attendre.</summary>
        public virtual bool HoldsForTheOthers(ChameleonCharacter c) => false;

        /// <summary>Recul de caméra accordé au-delà du maximum commun, le temps d'une séparation voulue par l'énigme.</summary>
        public virtual float CameraExtraZoom => 0f;
        [Tooltip("Place de la caméra pendant ce palier (nul : réglage commun) : plongée plus forte là où le décor cache l'équipe")] public Vector3 cameraOffset;
        [Tooltip("Recul minimal pendant ce palier (0 : réglage commun) : l'équipe, le danger et le chemin dans la même image")] public float cameraMinZoom;
        [Tooltip("Titre du palier à gauche, sous la progression, au lieu du haut au centre : là où il cacherait les accroches de l'épreuve")] public bool titleAside;
        [Tooltip("Palier à étages : la caméra cadre la vraie hauteur de ceux qui sont posés en haut, pas seulement les premiers mètres")] public bool cameraFramesHeights;

        protected BotOrder DefaultOrder(ChameleonCharacter bot)
        {
            var target = exitPoint ? exitPoint.position : transform.position;
            return BotOrder.MoveTo(target + Formation(bot), 0.8f);
        }

        public static Vector3 Formation(ChameleonCharacter c)
        {
            switch (c.Id)
            {
                case CharacterId.Caleo: return new Vector3(-1.2f, 0f, 0.6f);
                case CharacterId.Calea: return new Vector3(1.2f, 0f, 0.6f);
                case CharacterId.Caleon: return new Vector3(-0.6f, 0f, -0.8f);
                default: return new Vector3(0.6f, 0f, -0.8f);
            }
        }

        public bool IsPastExit(ChameleonCharacter c)
        {
            if (!exitLine) return false;
            return Vector3.Dot(c.Feet - exitLine.position, exitLine.forward) > 0f;
        }

        protected bool AllPastExit()
        {
            int n = 0;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsRespawning || c.State != CharacterState.Normal || !IsPastExit(c)) return false;
                n++;
            }
            return n > 0;
        }

        protected virtual void Update()
        {
            if (IsStarted && !IsComplete) FinishWhenAllOut();
        }

        /// <summary>Palier fini quand tout le monde a franchi la sortie ; les bots en retard sont ramenés auprès des joueurs.</summary>
        protected void FinishWhenAllOut()
        {
            if (!exitLine) return;
            if (AllPastExit()) Complete();
            else BringBots();
        }

        float humansPastSince = -1f;

        /// <summary>
        /// Tous les joueurs ont franchi la sortie et seuls des bots manquent : au bout de quelques secondes, ils rejoignent le groupe
        /// d'un bond. Les joueurs n'attendent jamais une machine ; entre joueurs, la règle « on sort tous ensemble » ne change pas.
        /// </summary>
        void BringBots()
        {
            int humans = 0;
            bool waiting = exitPoint;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c.IsHuman) continue;
                humans++;
                if (c.IsRespawning || c.State != CharacterState.Normal || !IsPastExit(c)) waiting = false;
            }
            if (!waiting || humans == 0) { humansPastSince = -1f; return; }
            if (humansPastSince < 0f) humansPastSince = Time.time;
            if (Time.time - humansPastSince < GameplayTuning.BotCatchUpDelay) return;
            humansPastSince = Time.time;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsHuman || c.IsRespawning || IsPastExit(c)) continue;
                Vector3 spot = exitPoint.position;
                if (NavMesh.SamplePosition(spot + Formation(c), out var hit, 1.5f, NavMesh.AllAreas) && Vector3.Dot(hit.position - exitLine.position, exitLine.forward) > 0.2f) spot = hit.position;
                FxFactory.Burst(FxKind.Sparkle, c.Center, c.Definition.color, 1f);
                c.ForceState(CharacterState.Normal, null);
                c.Teleport(spot + Vector3.up * 0.05f, exitPoint.rotation);
                FxFactory.Burst(FxKind.Sparkle, c.Center, c.Definition.color, 1.2f);
            }
        }
    }
}
