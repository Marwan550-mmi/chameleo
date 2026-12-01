using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>Palier 2 — Les rondins : seul Caléo peut les déplacer pour ouvrir le passage.</summary>
    public class Palier2Rondins : PuzzleZone
    {
        public PushableLog[] logs = new PushableLog[0];
        public Transform waitPoint, bridgeStart, bridgeEnd;
        const float ApproachTolerance = 0.6f;

        public bool PassageOpen
        {
            get { foreach (var l in logs) if (l && l.IsCleared) return true; return false; }
        }

        protected override void OnForceComplete()
        {
            foreach (var l in logs) if (l) l.gameObject.SetActive(false);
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
            // but placé au-delà de la ligne de sortie : un bot « arrivé » à 0,5 m près ne doit pas s'arrêter pile sur la ligne
            if (bridgeEnd && z < bridgeEnd.position.z + 0.8f) return BotOrder.MoveTo(bridgeEnd.position + Vector3.forward * 1.4f, 0.5f, direct: true, note: "traverse le pont");
            return DefaultOrder(bot);
        }

        PushableLog FirstBlocking()
        {
            foreach (var l in logs) if (l && !l.IsCleared) return l;
            return null;
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (PassageOpen) return null;
            return c.Id == CharacterId.Caleo ? "Caléo : colle-toi au rondin et utilise ta Force !" : "Ces rondins sont trop lourds… seul Caléo peut les pousser.";
        }
    }
}
