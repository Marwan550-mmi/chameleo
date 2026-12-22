using UnityEngine;

namespace Chameleo.Level04
{
    /// <summary>Palier 2 — Saut de cime en cime : Caléo propulse ses frères à la catapulte, puis se balance seul à l'accroche
    /// pendant une accalmie entre deux rafales.</summary>
    public class Palier2Cimes : PuzzleZone, IPowerRelay
    {
        static readonly CharacterId[] Relay = { CharacterId.Caleo };
        public CharacterId[] RelaySteps => Relay;
        /// <summary>Sa Force a servi quand tous ses frères sont de l'autre côté.</summary>
        public int RelayDone
        {
            get
            {
                foreach (var c in ChameleonCharacter.All) if (c.Id != CharacterId.Caleo && !IsPastExit(c)) return 0;
                return 1;
            }
        }

        public Catapult catapult;
        public Transform caleoStand, bedPoint, takeoff, landing;
        public TongueAnchor[] anchors = new TongueAnchor[0];
        public WindGust gust;
        float firstRiderTime = -1f;

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot))
            {
                // déjà lancés : on attend Caléo à l'arrivée au lieu d'avancer dans les rafales (9 chutes sur 10 de ce palier
                // venaient de là, audit de décembre 2026) ; on repart ensemble une fois l'équipe réunie
                foreach (var c in ChameleonCharacter.All)
                    if (c && c.Id == CharacterId.Caleo && c != bot && !c.IsRespawning && !IsPastExit(c))
                        return BotOrder.Stay(catapult.arrival.position + Formation(bot) * 0.8f, catapult.bed.position, "attend Caléo à l'arrivée");
                return DefaultOrder(bot);
            }
            if (bot.Id != CharacterId.Caleo)
                return BotOrder.Stay(bedPoint.position + Formation(bot) * 0.45f, catapult.arrival.position, "monte sur la catapulte");
            int left = 0;
            foreach (var c in ChameleonCharacter.All) if (c != bot && !c.IsRespawning && !IsPastExit(c)) left++;
            if (left > 0)
            {
                int riders = catapult.Riders(bot).Count;
                if (riders > 0 && firstRiderTime < 0f) firstRiderTime = Time.time;
                if (riders == 0) firstRiderTime = -1f;
                bool ready = riders > 0 && (riders == left || Time.time - firstRiderTime > 8f);
                return ready ? BotOrder.Power(caleoStand.position, catapult.bed.position, "propulse ses frères")
                             : BotOrder.Stay(caleoStand.position, catapult.bed.position, "attend ses frères sur la catapulte");
            }
            if (bot.Motor.IsGrounded && (gust.IsGusting || gust.TimeToNextGust < 4f))
                return BotOrder.Stay(caleoStand.position, anchors[0].AttachPoint, "attend l'accalmie");
            if (anchors[0].kind == TongueTargetKind.Grapple) return BotOrder.Tongue(takeoff.position, anchors[0], "traverse à la langue pendant l'accalmie");
            return BotOrder.Swing(takeoff.position, anchors, landing.position, "se balance à l'accalmie");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (c.Id == CharacterId.Caleo) return "Caléo : ta Force lance la catapulte, puis ta langue sur la liane pendant l'accalmie.";
            return "Monte sur la catapulte : Caléo va te propulser.";
        }
    }
}
