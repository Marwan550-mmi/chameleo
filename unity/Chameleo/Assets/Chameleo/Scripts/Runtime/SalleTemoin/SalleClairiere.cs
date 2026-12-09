using UnityEngine;
using Chameleo.Level02;

namespace Chameleo.SalleTemoin
{
    /// <summary>
    /// Palier « La clairière du serpent » : un serpent sentinelle fait sa ronde au milieu d'une clairière. Des touffes de hautes herbes
    /// cachent ceux qui s'y tiennent ; entre deux touffes, à découvert, il faut guetter le moment où il regarde ailleurs, se camoufler
    /// (énergie limitée) ou faire diversion : Caléo frappe la souche creuse, le serpent va voir, l'équipe passe dans son dos.
    /// Repéré : il fond sur sa cible et la renvoie au départ du palier — le bouclier de Caléon absorbe ce coup et l'étourdit.
    /// </summary>
    public class SalleClairiere : PuzzleZone
    {
        public SnakeSentinel snake;
        public HollowStump stump;
        [Tooltip("Touffes du chemin, dans l'ordre de progression")] public TallGrass[] covers = new TallGrass[0];
        [Tooltip("Où Caléo se tient (dans la touffe voisine de la souche) pour frapper")] public Transform lureSpot;

        Vector3 Axis => exitLine ? exitLine.forward : transform.forward;
        float Progress(Vector3 p) => Vector3.Dot(p - transform.position, Axis);

        /// <summary>Dernière touffe atteinte le long du chemin (-1 : encore au départ, à l'abri).</summary>
        int ReachedCover(ChameleonCharacter c)
        {
            float s = Progress(c.Feet) + 0.9f;                       // arrivé au bord de la touffe (décalage de formation) : atteinte
            int at = -1;
            for (int i = 0; i < covers.Length; i++)
                if (covers[i] && (covers[i].Contains(c.Feet) || Progress(covers[i].transform.position) <= s)) at = i;
            return at;
        }

        Vector3 NextGoal(int at, ChameleonCharacter bot)
        {
            if (at + 1 < covers.Length) return covers[at + 1].transform.position + Formation(bot) * 0.35f;
            return exitPoint ? exitPoint.position + Formation(bot) : transform.position;
        }

        /// <summary>Le serpent ne voit aucun point découvert du trajet (marge d'angle : il peut tourner la tête).</summary>
        public bool SafeSegment(Vector3 from, Vector3 to)
        {
            if (!snake) return true;
            for (int k = 1; k <= 6; k++)
            {
                Vector3 p = Vector3.Lerp(from, to, k / 6f);
                if (InCover(p)) continue;
                if (snake.Watches(p)) return false;
            }
            return true;
        }

        bool InCover(Vector3 p)
        {
            foreach (var g in covers) if (g && g.Contains(p)) return true;
            return false;
        }

        bool Hidden(ChameleonCharacter c, int at) => at < 0 || TallGrass.Hides(c);

        /// <summary>Un camarade attend à couvert et le serpent lui barre le passage : une diversion l'aiderait.</summary>
        bool SomeoneBlocked(ChameleonCharacter except)
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (c == except || c.IsRespawning || IsPastExit(c)) continue;
                int at = ReachedCover(c);
                if (Hidden(c, at) && !SafeSegment(c.Feet, NextGoal(at, c))) return true;
            }
            return false;
        }

        bool ShouldLure(ChameleonCharacter bot)
        {
            if (bot.Id != CharacterId.Caleo || !stump || !lureSpot || !snake) return false;
            if (!stump.IsForceAvailable || snake.IsInvestigating || snake.IsAlert || !bot.Power.IsReady) return false;
            if (Progress(bot.Feet) > Progress(lureSpot.position) + 1.5f) return false;
            return SomeoneBlocked(null);
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot)) return DefaultOrder(bot);
            if (ShouldLure(bot)) return BotOrder.Power(lureSpot.position, stump.transform.position + Vector3.up * 0.6f, "frappe la souche");
            int at = ReachedCover(bot);
            Vector3 goal = NextGoal(at, bot);
            bool camo = snake && bot.Camouflage.Energy > 0.3f && Vector3.Distance(snake.transform.position, bot.Feet) < snake.viewDistance + 5f;
            if (!Hidden(bot, at)) return BotOrder.MoveTo(goal, 0.5f, camo, note: "file à couvert");
            if (SafeSegment(bot.Feet, goal)) return BotOrder.MoveTo(goal, 0.5f, camo, note: snake && snake.IsInvestigating ? "profite de la diversion" : "traverse");
            return BotOrder.Stay(bot.Feet, snake ? snake.transform.position : goal, "guette le serpent");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c) || !snake) return null;
            if (c.Id == CharacterId.Caleo && stump && stump.Hits == 0) return "Un coup de Force sur la souche creuse attire le serpent.";
            return TallGrass.Hides(c) ? null : "Les hautes herbes vous cachent du serpent.";
        }
    }
}
