using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>
    /// Palier 2 — Les rondins et la cascade : Caléo pousse le rondin qui bouche le passage, puis Caléon écarte de son dôme la cascade
    /// qui tombe en travers du pont ; toute l'équipe passe serrée contre lui (refonte coopérative, décembre 2026).
    /// </summary>
    public class Palier2Rondins : PuzzleZone, IPowerRelay
    {
        public PushableLog[] logs = new PushableLog[0];
        public Transform waitPoint, bridgeStart, bridgeEnd;
        public SprayCurtain curtain;
        const float ApproachTolerance = 0.6f, GuardNear = 1.9f, GuardFar = 1.5f, LineUp = 1.1f, HumanPatience = 10f;
        float readySince = -1f;
        bool toldCurtain;

        static readonly CharacterId[] Steps = { CharacterId.Caleo, CharacterId.Caleon };
        public CharacterId[] RelaySteps => Steps;
        public int RelayDone => !PassageOpen ? 0 : curtain && !curtain.EverOpened ? 1 : 2;

        public bool PassageOpen
        {
            get { foreach (var l in logs) if (l && l.IsCleared) return true; return false; }
        }

        protected override void OnForceComplete()
        {
            foreach (var l in logs) if (l) l.gameObject.SetActive(false);
        }

        protected override void Update()
        {
            base.Update();
            if (toldCurtain || !IsStarted || IsComplete || !PassageOpen || !curtain) return;
            toldCurtain = true;
            Refine("Restez sous le dôme de Caléon pour passer la cascade !");
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (!PassageOpen)
            {
                if (bot.Id == CharacterId.Caleo)
                {
                    var log = FirstBlocking();
                    if (log && !log.IsMoving) return BotOrder.Power(log.PushStand, log.transform.position, "pousse le rondin");
                    return BotOrder.Idle("attend la fin de la poussée");
                }
                return BotOrder.Stay(waitPoint.position + Formation(bot), waitPoint.position + Vector3.forward * 5f, "attend Caléo");
            }
            float z = bot.Feet.z;
            // même règle pour « arrivé à l'entrée du pont » et pour « passer à la traversée » (plus d'arrêt à quelques centimètres)
            Vector3 toStart = bridgeStart ? bridgeStart.position - bot.Feet : Vector3.zero;
            toStart.y = 0f;
            bool atBridge = !bridgeStart || z >= bridgeStart.position.z - 0.4f || toStart.magnitude <= ApproachTolerance;
            if (!atBridge) return BotOrder.MoveTo(bridgeStart.position, ApproachTolerance, note: "vers le pont");
            if (curtain && CurtainOrder(bot, out var order)) return order;
            // but placé au-delà de la ligne de sortie : un bot « arrivé » à 0,5 m près ne doit pas s'arrêter pile sur la ligne
            if (bridgeEnd && z < bridgeEnd.position.z + 0.8f) return BotOrder.MoveTo(bridgeEnd.position + Vector3.forward * 1.4f, 0.5f, direct: true, note: "traverse le pont");
            return DefaultOrder(bot);
        }

        /// <summary>Traversée de la cascade : l'équipe se range derrière Caléon, il ouvre son dôme au ras de l'eau, chacun passe, il
        /// garde le passage ouvert depuis l'autre côté tant que quelqu'un reste derrière.</summary>
        bool CurtainOrder(ChameleonCharacter bot, out BotOrder order)
        {
            order = default;
            Vector3 at = curtain.transform.position, dir = curtain.transform.forward;
            at.y = bridgeStart.position.y;
            bool passed = curtain.HasPassed(bot), dome = bot.IsShielded;
            if (bot.Id != CharacterId.Caleon)
            {
                if (passed) return false;
                order = curtain.IsOpen                                       // entrer sous le dôme suffit à être à l'abri
                    ? BotOrder.MoveTo(at + dir * 3f, 0.4f, direct: true, note: "passe sous le dôme")
                    : BotOrder.Stay(at - dir * (GuardNear + LineUp + 0.6f * Rank(bot)) + Side(bot), at, "attend le dôme de Caléon");
                if (!dome) order.direct = true;
                return true;
            }
            int behind = 0, close = 0, humans = 0;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c == bot || c.IsRespawning || curtain.HasPassed(c)) continue;
                behind++;
                if (Vector3.Distance(c.Feet, at) < curtain.size.z * 0.5f + 4.2f) close++;
                else if (c.IsHuman) humans++;
            }
            if (passed && behind == 0) return false;
            Vector3 guard = passed ? at + dir * GuardFar : at - dir * GuardNear;
            if (dome)
            {
                order = BotOrder.MoveTo(at + dir * GuardFar, 0.25f, direct: true, note: "écarte la cascade");
                return true;
            }
            bool all = close >= behind;
            if (!all && readySince < 0f && close > 0) readySince = Time.time;
            bool waitedEnough = !all && readySince >= 0f && Time.time - readySince > HumanPatience && close > 0;
            if (all && behind + (passed ? 0 : 1) > 0 || waitedEnough)
            {
                order = BotOrder.Power(guard, at, "ouvre son dôme");
                return true;
            }
            order = BotOrder.Stay(guard, humans > 0 ? bridgeStart.position : at, "attend que l'équipe se serre");
            order.direct = true;
            return true;
        }

        static int Rank(ChameleonCharacter c) => c.Id == CharacterId.Caleo ? 0 : c.Id == CharacterId.Calea ? 1 : 2;
        static Vector3 Side(ChameleonCharacter c) => Vector3.right * (c.Id == CharacterId.Calea ? 0.6f : c.Id == CharacterId.Caleane ? -0.1f : -0.6f);

        PushableLog FirstBlocking()
        {
            foreach (var l in logs) if (l && !l.IsCleared) return l;
            return null;
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (PassageOpen)
            {
                if (!curtain || IsPastExit(c) || curtain.HasPassed(c)) return null;
                if (c.Id == CharacterId.Caleon) return "Caléon : ouvre ton dôme devant la cascade et avance avec les autres !";
                return "La cascade repousse : passe collé à Caléon, sous son dôme.";
            }
            return c.Id == CharacterId.Caleo ? "Caléo : colle-toi au rondin et utilise ta Force !" : "Ces rondins sont trop lourds… seul Caléo peut les pousser.";
        }
    }
}
