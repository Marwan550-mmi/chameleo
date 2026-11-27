using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>Palier 2 — Les rondins : seul Caléo peut les déplacer pour ouvrir le passage.</summary>
    public class Palier2Rondins : PuzzleZone
    {
        public PushableLog[] logs = new PushableLog[0];
        public Transform waitPoint, bridgeStart, bridgeEnd;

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
            if (bridgeStart && z < bridgeStart.position.z - 0.4f) return BotOrder.MoveTo(bridgeStart.position, 0.6f, note: "vers le pont");
            if (bridgeEnd && z < bridgeEnd.position.z) return BotOrder.MoveTo(bridgeEnd.position, 0.5f, direct: true, note: "traverse le pont");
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
