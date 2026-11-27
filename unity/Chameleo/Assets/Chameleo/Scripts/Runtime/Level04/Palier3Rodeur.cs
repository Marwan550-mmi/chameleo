using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level04
{
    /// <summary>Palier 3 — Le rôdeur des nuages : avancer d'abri en abri, se camoufler sous un abri quand l'ombre du rapace apparaît.</summary>
    public class Palier3Rodeur : PuzzleZone
    {
        public DivingPredator predator;
        public Transform[] route = new Transform[0];
        readonly Dictionary<ChameleonCharacter, int> progress = new Dictionary<ChameleonCharacter, int>();

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot) || route.Length == 0) return DefaultOrder(bot);
            if (!progress.TryGetValue(bot, out int next) || Vector3.Distance(bot.Feet, route[next].position) > 18f) next = 0;
            if (Vector3.Distance(bot.Feet, route[next].position) < 1.4f) next = Mathf.Min(next + 1, route.Length - 1);
            progress[bot] = next;
            bool danger = predator.IsWarning || predator.IsDiving || predator.TimeToDive < 2f;
            if (danger)
            {
                Transform best = null;
                float bestD = float.MaxValue;
                foreach (var s in predator.shelters)
                {
                    float d = Vector3.Distance(bot.Feet, s.position);
                    if (d < bestD) { bestD = d; best = s; }
                }
                if (best && bestD < 9f) return BotOrder.MoveTo(best.position + Formation(bot) * 0.35f, 0.5f, camouflage: true, note: "se cache sous un abri");
            }
            return BotOrder.MoveTo(route[next].position + Formation(bot) * 0.4f, 0.8f, camouflage: bestHidden(bot), note: "avance d'abri en abri");
        }

        bool bestHidden(ChameleonCharacter bot) => predator.TimeToDive < 3.5f;

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            return predator.IsWarning ? "Une ombre au sol ! Camoufle-toi sous un abri ou écarte-toi." : "Le rapace plonge sur les caméléons à découvert : avancez d'abri en abri.";
        }
    }
}
