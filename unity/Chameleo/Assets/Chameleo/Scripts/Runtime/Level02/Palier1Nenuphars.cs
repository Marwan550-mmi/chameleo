using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>
    /// Palier 1 — Le pont englouti (refonte coopérative, décembre 2026). Les nénuphars tentants noircissent et cèdent (Caléa les sent) ;
    /// le vrai passage dort sous l'eau. Le prisme de Caléane montre le pont et deux fleurs sur la rive ; deux caméléons les tiennent
    /// ensemble pour le faire remonter. Tombé dans le courant, on est sauvé par la langue d'un frère.
    /// </summary>
    public class Palier1Nenuphars : PuzzleZone, IPowerRelay
    {
        const float RevealReach = 9f;
        /// <summary>Caléane ne fait rien depuis IdleReveal secondes et l'épreuve dure depuis RevealPatience : le pont se montre seul.</summary>
        const float RevealPatience = 45f, IdleReveal = 20f;

        public WaterVolume current;
        public SunkenBridge sunken;
        public Transform revealStand, bridgeStart, bridgeEnd;
        public LilyPadTrap[] pads = new LilyPadTrap[0];
        bool warned, toldFlowers;

        static readonly CharacterId[] Steps = { CharacterId.Caleane };
        public CharacterId[] RelaySteps => Steps;
        public int RelayDone => sunken && sunken.Found ? 1 : 0;

        public override void Begin()
        {
            base.Begin();
            if (current) current.CharacterFell += OnFell;
        }

        void OnFell(ChameleonCharacter c)
        {
            if (warned) return;
            warned = true;
            CaleaGuide.Say("courant:" + c.Id, GameText.RescueTip(c.DisplayName), GuideKind.Warning, null, 20f);
        }

        protected override void OnForceComplete()
        {
            if (sunken) sunken.MarkRaised();
        }

        protected override void Update()
        {
            base.Update();
            if (IsStarted && !IsComplete && sunken && !sunken.Found && Elapsed > RevealPatience && CaleaneIdle) sunken.Reveal(0f, null);
            if (toldFlowers || !IsStarted || IsComplete || !sunken || !sunken.Found) return;
            toldFlowers = true;
            Refine("Deux caméléons sur les deux fleurs, en même temps !");
        }

        /// <summary>Une joueuse Caléane active garde son rôle, même si elle cherche longtemps.</summary>
        static bool CaleaneIdle
        {
            get
            {
                var c = ChameleonCharacter.Find(CharacterId.Caleane);
                return c && c.IsHuman && c.IdleTime > IdleReveal;
            }
        }

        public override bool WantsReveal => sunken && !sunken.Found;

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (sunken && !sunken.Found)
            {
                if (bot.Id == CharacterId.Caleane) return BotOrder.Power(revealStand.position, sunken.transform.position, "cherche sous l'eau");
                return BotOrder.Wait(revealStand.position + Vector3.back * 2.4f + Formation(bot), sunken.transform.position, "attend le prisme de Caléane");
            }
            if (sunken && !sunken.Raised) return FlowerOrder(bot);
            float z = bot.Feet.z;
            if (z < bridgeStart.position.z - 0.4f) return BotOrder.MoveTo(bridgeStart.position + Vector3.right * Lane(bot), 0.5f, note: "vers le pont");
            if (z < bridgeEnd.position.z) return BotOrder.MoveTo(bridgeEnd.position + Vector3.right * Lane(bot), 0.5f, direct: true, note: "traverse le pont");
            return DefaultOrder(bot);
        }

        /// <summary>Chaque fleur libre revient au bot le plus proche. Avec un joueur humain, un seul bot se propose d'abord : la seconde
        /// fleur est pour le joueur (les bots la prennent s'il ne vient pas).</summary>
        BotOrder FlowerOrder(ChameleonCharacter bot)
        {
            bool humanHolds = false;
            foreach (var f in sunken.flowers) if (f && f.Presser && f.Presser.IsHuman) humanHolds = true;
            int allowed = BotPacing.Humans == 0 || humanHolds || BotPacing.ZoneTime > BotPacing.DiscoverySolo ? sunken.flowers.Length : 1;
            var taken = new System.Collections.Generic.List<ChameleonCharacter>();
            int given = 0;
            foreach (var f in sunken.flowers)
            {
                if (!f || f.Presser && f.Presser.IsHuman) continue;
                if (given++ >= allowed) break;
                var who = Holder(f, taken);
                if (!who) continue;
                taken.Add(who);
                if (who == bot) return BotOrder.MoveTo(f.transform.position, 0.3f, direct: Vector3.Distance(bot.Feet, f.transform.position) < 3f, note: "tient sa fleur");
            }
            return BotOrder.Wait(revealStand.position + Vector3.back * 1.5f + Formation(bot), sunken.transform.position, "regarde le pont remonter");
        }

        static ChameleonCharacter Holder(PressureFlower f, System.Collections.Generic.List<ChameleonCharacter> taken)
        {
            if (f.Presser && !f.Presser.IsHuman && !taken.Contains(f.Presser)) return f.Presser;
            ChameleonCharacter best = null;
            float bestD = float.MaxValue;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsHuman || c.IsRespawning || c.State != CharacterState.Normal || taken.Contains(c)) continue;
                float d = Vector3.Distance(c.Feet, f.transform.position);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        static float Lane(ChameleonCharacter c) => ((int)c.Id - 1.5f) * 0.5f;

        public override string HintFor(ChameleonCharacter c)
        {
            foreach (var other in ChameleonCharacter.All)
                if (other != c && other.State == CharacterState.InWater) return $"Lance ta langue vers {other.DisplayName} pour le sauver !";
            if (!sunken || sunken.Raised || IsPastExit(c)) return null;
            if (sunken.Found) return sunken.Held == 1 ? "Encore une fleur à tenir !" : "Posez-vous à deux sur les fleurs violettes.";
            if (c.Id != CharacterId.Caleane) return "Des bulles… Caléane peut révéler ce qui dort sous l'eau.";
            return Vector3.Distance(c.Feet, sunken.transform.position) < RevealReach ? "Caléane : utilise Révéler !" : "Caléane : approche-toi des bulles.";
        }
    }
}
