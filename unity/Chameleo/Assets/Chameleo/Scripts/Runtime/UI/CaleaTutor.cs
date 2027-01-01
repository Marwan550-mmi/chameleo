using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Le seul conseil écrit pendant le jeu (décision de décembre 2026 : trop de bulles à l'écran). Un petit indice « i » sur le côté,
    /// un seul par palier, et seulement si l'équipe est vraiment bloquée : aucun progrès depuis <see cref="StuckDelay"/> secondes.
    /// Progrès : un caméléon avance plus loin qu'avant, une étape de l'épreuve est franchie, la consigne change. L'indice s'en va
    /// seul, ou dès que l'équipe avance. Toujours bloquée plus tard : les pistes du décor brillent, sans texte.
    /// Exception : une consigne d'arrivée (<see cref="PuzzleZone.ArrivalHint"/>, l'épreuve du gardien) s'affiche tout de suite et reste.
    /// </summary>
    public class CaleaTutor : MonoBehaviour
    {
        public const float StuckDelay = 45f, GlowDelay = 75f;
        /// <summary>Temps d'affichage total d'une consigne d'arrivée (s) ; un autre message peut la couper, elle revient ensuite.</summary>
        public const float ArrivalLife = 35f;
        const float CheckEvery = 0.4f, StepForward = 2f, GlowTime = 5f;

        readonly Dictionary<CharacterId, float> farthest = new Dictionary<CharacterId, float>();
        PuzzleZone zone;
        float progressAt, next, arrivalLeft, lastCheck;
        int bestStep;
        bool given, glowed;

        /// <summary>Indices montrés depuis le début de la map, et dans le palier en cours (tests).</summary>
        public int Given { get; private set; }
        public bool GivenHere => given;
        public float StuckFor => Time.time - progressAt;

        void OnEnable()
        {
            CaleaGuide.ResetLevel();
            progressAt = Time.time;
            ObjectiveTracker.Refined += Progress;
        }

        void OnDisable() => ObjectiveTracker.Refined -= Progress;

        void Progress()
        {
            progressAt = Time.time;
            if (HUD.Current && !Arriving) HUD.Current.HideHint();
        }

        bool Arriving => zone && arrivalLeft > 0f && !string.IsNullOrEmpty(zone.ArrivalHint);

        void Arrival(float elapsed)
        {
            if (!Arriving || !HUD.Current) return;
            progressAt = Time.time;                                              // « bloquée » se compte une fois la consigne partie
            if (HUD.Current.HintShown) arrivalLeft -= elapsed;
            else HUD.Current.ShowHint(CaleaGuide.Address(null, zone.ArrivalHint), arrivalLeft);
        }

        void Update()
        {
            if (TrailerCamera.Active) { progressAt += Time.deltaTime; return; }      // présentation filmée : personne ne peut avancer
            if (Time.time < next) return;
            next = Time.time + CheckEvery;
            float elapsed = Time.time - lastCheck;
            lastCheck = Time.time;
            var dir = LevelDirector.Current;
            var current = dir ? dir.CurrentZone : null;
            if (!current || dir.LevelFinished || PauseMenu.Paused) return;
            if (current != zone) Enter(current);
            if (Advanced()) Progress();
            if (zone.IsComplete) return;
            Arrival(elapsed);
            if (!given && StuckFor > StuckDelay && HUD.Current && HUD.Current.ShowHint(HintText())) { given = true; Given++; }
            if (!glowed && StuckFor > GlowDelay) { glowed = true; Glow(); }
        }

        void Enter(PuzzleZone z)
        {
            zone = z;
            given = glowed = false;
            arrivalLeft = ArrivalLife;
            farthest.Clear();
            bestStep = StepOf(z);
            Progress();
        }

        static int StepOf(PuzzleZone z) => (z is IPowerRelay r ? r.RelayDone : 0) + z.StepsDone;

        /// <summary>Plus loin qu'avant vers la sortie, ou une étape de plus (revenir au point déjà atteint ne compte pas).</summary>
        bool Advanced()
        {
            bool any = false;
            Vector3 axis = zone.exitLine ? zone.exitLine.forward : Vector3.forward;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning) continue;
                float at = Vector3.Dot(c.Feet, axis);
                if (!farthest.TryGetValue(c.Id, out float best)) { farthest[c.Id] = at; continue; }
                if (at < best + StepForward) continue;
                farthest[c.Id] = at;
                any = true;
            }
            int step = StepOf(zone);
            if (step <= bestStep) return any;
            bestStep = step;
            return true;
        }

        /// <summary>L'indice du joueur bloqué s'il est seul concerné ; sinon la consigne du palier, valable pour toute l'équipe.</summary>
        string HintText()
        {
            string only = null;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || !c.IsHuman || zone.IsPastExit(c)) continue;
                string hint = zone.HintFor(c);
                if (string.IsNullOrEmpty(hint)) continue;
                hint = CaleaGuide.Address(null, hint);
                if (only != null && only != hint) return Instruction();
                only = hint;
            }
            return only ?? Instruction();
        }

        string Instruction()
        {
            string text = ObjectiveTracker.Text.instruction;
            return string.IsNullOrEmpty(text) ? zone.objective : text;
        }

        void Glow()
        {
            var caleane = ChameleonCharacter.Find(CharacterId.Caleane);
            foreach (var r in zone.GetComponentsInChildren<RevealHint>()) if (r.IsRevealRelevant) r.Reveal(GlowTime, caleane);
        }
    }
}
