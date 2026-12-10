using System.Collections;
using System.Collections.Generic;
using UnityEngine;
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

        /// <summary>Ordre pour un bot pendant ce palier.</summary>
        public virtual BotOrder GetOrder(ChameleonCharacter bot) => DefaultOrder(bot);

        /// <summary>Indication contextuelle affichée à l'écran pour ce personnage (null = rien).</summary>
        public virtual string HintFor(ChameleonCharacter c) => null;

        /// <summary>Vrai si le groupe semble bloqué et qu'un indice de Caléane aiderait.</summary>
        public virtual bool WantsReveal => false;

        /// <summary>Attendre sur un appui précaire fait partie de l'énigme (nénuphar circulaire, rochers aux poissons) :
        /// personne n'y est « isolé », et on ne propose pas de l'en tirer.</summary>
        public virtual bool WaitingOnUnsafeGroundExpected => false;
        [Tooltip("Rayon coopératif supplémentaire (m) pendant ce palier : une énigme qui demande de s'écarter")] public float coopSpreadBonus;
        public virtual float CoopSpreadBonus => coopSpreadBonus;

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
            if (IsStarted && !IsComplete && exitLine && AllPastExit()) Complete();
        }
    }
}
