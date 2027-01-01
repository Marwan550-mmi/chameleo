using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level02
{
    /// <summary>Palier 7 — La montée et le fleuve aux poissons : avancer de rocher en rocher en sécurisant les rochers.</summary>
    public class Palier7Poissons : PuzzleZone, IPowerRelay
    {
        bool sensed, shielded;
        static readonly CharacterId[] Steps = { CharacterId.Calea, CharacterId.Caleon };
        public CharacterId[] RelaySteps => Steps;
        public int RelayDone => !sensed ? 0 : shielded ? 2 : 1;

        void OnEnable() => GameEvents.PowerHit += OnPower;
        void OnDisable() => GameEvents.PowerHit -= OnPower;

        void OnPower(ChameleonCharacter c, PowerType type, int targets)
        {
            if (!IsStarted || IsComplete) return;
            if (type == PowerType.Anticipation && targets > 0) sensed = true;
            if (type == PowerType.Bouclier) shielded = true;
        }

        public override bool WaitingOnUnsafeGroundExpected => true;
        public FishRock[] rocks = new FishRock[0];
        public JumpingFish[] fish = new JumpingFish[0];
        public Transform southTakeoff, northLanding;
        public float safeMargin = 1.25f;

        readonly Dictionary<ChameleonCharacter, int> reached = new Dictionary<ChameleonCharacter, int>();

        protected override void Update()
        {
            base.Update();
            if (!IsStarted || IsComplete) return;
            foreach (var c in ChameleonCharacter.All)
                if (c && !c.IsRespawning && c.State == CharacterState.Normal && c.Motor.IsGrounded) reached[c] = RockIndex(c);
        }

        /// <summary>
        /// Tombé d'un rocher : on reprend sur celui d'avant, pas à la rive sud (tombé au dernier saut, on refaisait les huit, seul et hors de
        /// l'image, pendant que les autres attendaient). Jamais sur un rocher déjà pris à deux, ni sous un poisson qui va sauter.
        /// </summary>
        public override bool TryResume(ChameleonCharacter c, out Vector3 spot)
        {
            spot = default;
            if (!reached.TryGetValue(c, out int from) || from < 1) return false;
            for (int i = from - 1; i >= 0; i--)
            {
                var f = i < fish.Length ? fish[i] : null;
                if (rocks[i].Count > 1 || f && (f.IsJumping || !f.IsSuppressed && f.TimeToNextJump < 0.3f)) continue;       // occupé, le rocher fait fuir le poisson : seul un saut imminent compte
                spot = rocks[i].Top + Vector3.up * 0.05f;
                return true;
            }
            return false;
        }

        int RockIndex(ChameleonCharacter c)
        {
            for (int i = rocks.Length - 1; i >= 0; i--) if (rocks[i].IsOn(c)) return i;
            return -1;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot)) return DefaultOrder(bot);
            if (!bot.Motor.IsGrounded) return BotOrder.Idle();
            int i = RockIndex(bot);
            int next = i + 1;
            Vector3 landing = next < rocks.Length ? rocks[next].Top : northLanding.position;
            if (i < 0 && Vector3.Distance(bot.Feet, southTakeoff.position) > 2.5f) return BotOrder.MoveTo(southTakeoff.position, 0.4f, note: "vers la rive");
            Vector3 takeoff = i < 0 ? southTakeoff.position : rocks[i].Top + Dir(landing - rocks[i].Top) * 0.3f;
            bool roomy = next >= rocks.Length || rocks[next].Count < 2;
            var f = next < fish.Length ? fish[next] : null;
            bool safe = f == null || f.IsSuppressed || f.TimeToNextJump > safeMargin;
            if (roomy && safe) return BotOrder.Jump(takeoff, landing, next < rocks.Length ? $"saute vers le rocher {next + 1}" : "rejoint la rive");
            return BotOrder.Stay(takeoff, landing, "guette le poisson");
        }

        static Vector3 Dir(Vector3 v) { v.y = 0f; return v.normalized; }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (!sensed && c.Id == CharacterId.Calea) return "Caléa : ta Vigilance montre d'où les poissons vont sauter.";
            if (c.Id == CharacterId.Caleon) return "Caléon : ton dôme arrête les poissons, reste près des autres.";
            return "Un rocher occupé est sûr : les poissons ne sautent plus au-dessus. Guettez les bulles !";
        }
    }
}
