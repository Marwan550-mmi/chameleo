using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>Palier 4 — Les serpents : se camoufler (maintenir le bouton) pour passer sans être repéré.</summary>
    public class Palier4Serpents : PuzzleZone
    {
        public SnakeSentinel[] snakes = new SnakeSentinel[0];
        public Transform[] path = new Transform[0];

        readonly System.Collections.Generic.Dictionary<ChameleonCharacter, int> progress = new System.Collections.Generic.Dictionary<ChameleonCharacter, int>();

        int Nearest(Vector3 p)
        {
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < path.Length; i++)
            {
                float d = Vector3.Distance(p, path[i].position);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot) || path.Length == 0) return DefaultOrder(bot);
            if (!progress.TryGetValue(bot, out int next) || bot.IsRespawning || Vector3.Distance(bot.Feet, path[next].position) > 14f)
                next = Nearest(bot.Feet);                                  // départ, réapparition ou détour : on repart du point le plus proche
            if (Vector3.Distance(bot.Feet, path[next].position) < 1.4f) next = Mathf.Min(next + 1, path.Length - 1);   // progression sans retour en arrière
            progress[bot] = next;
            bool danger = false;
            foreach (var s in snakes) if (s && Vector3.Distance(s.transform.position, bot.Feet) < s.viewDistance + 3f) danger = true;
            return BotOrder.MoveTo(path[next].position + Formation(bot) * 0.5f, 0.8f, camouflage: danger, note: danger ? "camouflé" : "avance");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            foreach (var s in snakes)
                if (s && Vector3.Distance(s.transform.position, c.Feet) < s.viewDistance + 3f)
                    return c.IsCamouflaged ? "Camouflé : les serpents ne te voient pas." : "Maintiens Camouflage pour passer devant les serpents !";
            return null;
        }
    }
}
