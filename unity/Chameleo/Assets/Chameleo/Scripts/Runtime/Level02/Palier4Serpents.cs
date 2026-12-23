using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>
    /// Palier 4 — Les serpents : se camoufler (maintenir le bouton) pour passer sans être repéré. La sortie est tenue par un serpent
    /// caché : la Vigilance de Caléa le démasque, puis la Force de Caléo l'assomme et libère le passage (refonte, décembre 2026).
    /// </summary>
    public class Palier4Serpents : PuzzleZone, IPowerRelay
    {
        const float GuardReach = 9f, StrikeRange = 1.5f, FreshCamouflage = 0.9f, PlanPatience = 40f, ScoutAdvance = 3f;
        const int Shelter = 3;                                             // repère du chemin hors de portée de tous les serpents
        float shelteredSince = -1f;
        bool striking, scouting;
        bool spotted;

        static readonly CharacterId[] Steps = { CharacterId.Calea, CharacterId.Caleo };
        public CharacterId[] RelaySteps => Steps;
        public int RelayDone => !spotted ? 0 : Guard && Guard.Stuns > 0 ? 2 : 1;

        /// <summary>Le serpent caché qui tient la sortie.</summary>
        public SnakeSentinel Guard
        {
            get { foreach (var s in snakes) if (s && s.hidden) return s; return null; }
        }

        const float GuardSpreadBonus = 12f;
        /// <summary>
        /// L'équipe attend à l'abri pendant que Caléo va assommer le gardien, 12 m plus loin : le cadre s'élargit le temps du coup.
        /// En 16:9, le bord de l'image l'arrêtait 3 m trop tôt, sous les yeux du serpent (vu dans Chrome le 22/12).
        /// </summary>
        public override float CoopSpreadBonus => IsStarted && !IsComplete && spotted && Guard && Guard.Stuns == 0 ? coopSpreadBonus + GuardSpreadBonus : coopSpreadBonus;

        protected override void Update()
        {
            base.Update();
            if (!IsStarted || IsComplete || spotted || !Guard || !Guard.IsAnticipated) return;
            spotted = true;
            Refine("Caléo, assomme le serpent qui garde la sortie !");
        }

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
            if (GuardOrder(bot, next, out var plan)) return plan;
            // camouflage économe (jauge limitée) : dans le regard possible d'un serpent seulement, ou à l'approche s'il reste de l'énergie ;
            // jauge vide près d'un serpent : on recule d'un repère et on attend qu'elle remonte, comme un joueur prudent
            bool near = false, watched = false;
            foreach (var s in snakes)
            {
                if (!s || s.IsStunned) continue;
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

        /// <summary>
        /// Franchir le gardien se joue à trois temps, depuis l'abri : Caléa s'avance et le démasque, Caléo part camouflé (jauge pleine)
        /// et l'assomme, les autres passent pendant qu'il est étourdi. Si un joueur tient l'un de ces rôles et ne s'en sert pas, les bots
        /// finissent par passer chacun pour soi, au camouflage.
        /// </summary>
        bool GuardOrder(ChameleonCharacter bot, int next, out BotOrder order)
        {
            order = default;
            var guard = Guard;
            if (!guard || guard.Stuns > 0 || next <= Shelter || path.Length <= Shelter + 1) return false;
            if (shelteredSince < 0f) shelteredSince = Time.time;
            if (Time.time - shelteredSince > PlanPatience) return false;
            Vector3 at = guard.transform.position;
            var camo = bot.Camouflage;
            bool fresh = camo == null || camo.Energy >= FreshCamouflage;
            if (bot.Id == CharacterId.Calea && (spotted || camo != null && camo.Locked)) scouting = false;
            else if (bot.Id == CharacterId.Calea && bot.Power.IsReady && fresh) scouting = true;                       // jamais à découvert sans pouvoir prêt ni jauge pleine
            if (bot.Id == CharacterId.Calea && scouting)
            {
                order = BotOrder.Power(Vector3.MoveTowards(path[Shelter + 1].position, at, ScoutAdvance), at, "cherche le danger caché");
                order.tolerance = 0.6f;
                order.camouflage = true;
                return true;
            }
            if (bot.Id == CharacterId.Caleo && spotted && (striking || fresh))
            {
                striking = camo == null || !camo.Locked;
                Vector3 from = Vector3.ProjectOnPlane(bot.Feet - at, Vector3.up).normalized;
                order = BotOrder.Power(at + from * StrikeRange, at, "assomme le gardien");
                order.tolerance = 0.35f;
                order.camouflage = true;
                return true;
            }
            order = BotOrder.Stay(path[Shelter].position + Formation(bot) * 0.6f, at, spotted ? "attend que Caléo assomme le gardien" : "attend la Vigilance de Caléa");
            return true;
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
            if (Guard && Guard.Stuns == 0 && Vector3.Distance(Guard.transform.position, c.Feet) < GuardReach + 2f)
            {
                if (!spotted && c.Id == CharacterId.Calea) return "Caléa : tu sens un danger caché, utilise ta Vigilance !";
                if (spotted && c.Id == CharacterId.Caleo) return "Caléo : approche camouflé et assomme le gardien !";
            }
            foreach (var s in snakes)
                if (s && Vector3.Distance(s.transform.position, c.Feet) < s.viewDistance + 3f)
                    return c.IsCamouflaged ? "Camouflé : les serpents ne te voient pas." : "Maintiens Camouflage pour passer devant les serpents !";
            return null;
        }
    }
}
