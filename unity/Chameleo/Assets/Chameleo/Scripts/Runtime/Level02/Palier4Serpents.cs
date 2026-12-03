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
            // camouflage économe (jauge limitée) : dans le regard possible d'un serpent seulement, ou à l'approche s'il reste de l'énergie ;
            // jauge vide près d'un serpent : on recule d'un repère et on attend qu'elle remonte, comme un joueur prudent
            bool near = false, watched = false;
            foreach (var s in snakes)
            {
                if (!s) continue;
                Vector3 to = bot.Center - s.transform.position;
                if (Vector3.ProjectOnPlane(to, Vector3.up).magnitude > s.viewDistance + 1.5f) continue;
                near = true;
                if (Vector3.Angle(s.transform.forward, Vector3.ProjectOnPlane(to, Vector3.up)) <= s.viewAngle * 0.5f + 25f) watched = true;
            }
            var camo = bot.Camouflage;
            if (near && camo != null && camo.Locked)
                return BotOrder.Stay(SafeWaypoint(next) + Formation(bot) * 0.5f, path[next].position, "attend que le camouflage se recharge");
            bool hide = watched || near && camo != null && camo.Energy > 0.6f;
            return BotOrder.MoveTo(path[next].position + Formation(bot) * 0.5f, 0.8f, camouflage: hide, note: hide ? "camouflé" : "avance");
        }

        /// <summary>Où attendre la recharge : le repère précédent, ou celui d'avant s'il est hors de portée des serpents (jamais plus loin :
        /// un repli trop long épuisait de nouveau le camouflage au retour).</summary>
        Vector3 SafeWaypoint(int next)
        {
            int back = Mathf.Max(0, next - 1);
            for (int i = back; i >= Mathf.Max(0, next - 2); i--)
            {
                bool safe = true;
                foreach (var s in snakes)
                    if (s && Vector3.ProjectOnPlane(path[i].position - s.transform.position, Vector3.up).magnitude < s.viewDistance + 1f) safe = false;
                if (safe) return path[i].position;
            }
            return path[back].position;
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
