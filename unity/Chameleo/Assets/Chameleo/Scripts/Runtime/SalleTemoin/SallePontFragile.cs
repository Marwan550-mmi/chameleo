using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.SalleTemoin
{
    /// <summary>
    /// Palier « Le pont fragile » : un passage de dalles au-dessus du vide, dont certaines s'effondrent sous le poids.
    /// La Vigilance de Caléa montre lesquelles ; sans elle on peut passer quand même, prudemment (une dalle craque avant de tomber).
    /// Bots : ils laissent Caléa sonder le pont (ou, faute de Vigilance, patientent puis avancent pas à pas), puis suivent un chemin
    /// de dalles qui ne sont pas connues comme fragiles.
    /// </summary>
    public class SallePontFragile : PuzzleZone
    {
        public const int ExitStep = -3, NoPath = -1;
        const float ScoutPatience = 12f;

        [Tooltip("Dalles rangée par rangée depuis le départ, de gauche à droite")] public CollapsingTile[] tiles = new CollapsingTile[0];
        public int columns = 3;
        public Transform startEdge;

        int Rows => columns > 0 ? tiles.Length / columns : 0;

        /// <summary>Au moins une dalle fragile est connue (anticipée par Caléa ou déjà tombée).</summary>
        public bool Scouted
        {
            get
            {
                foreach (var t in tiles) if (t && t.fragile && t.Known) return true;
                return false;
            }
        }

        static bool Walkable(CollapsingTile t) => t && t.IsSolid && !t.IsCracking && !(t.fragile && t.Known);

        int TileUnder(ChameleonCharacter c)
        {
            for (int i = 0; i < tiles.Length; i++) if (tiles[i] && tiles[i].IsOn(c)) return i;
            return -1;
        }

        /// <summary>Dalle solide la plus proche d'un caméléon déjà engagé sur le pont (entre deux dalles, ou en l'air un instant).</summary>
        int TileNear(ChameleonCharacter c)
        {
            int best = -1;
            float bestD = 1.3f;
            for (int i = 0; i < tiles.Length; i++)
            {
                if (!tiles[i] || !tiles[i].IsSolid) continue;
                Vector3 d = tiles[i].transform.position - c.Feet;
                d.y = 0f;
                if (d.magnitude < bestD) { bestD = d.magnitude; best = i; }
            }
            return best;
        }

        Vector3 Forward => exitLine ? exitLine.forward : Vector3.forward;

        bool OnBridge(ChameleonCharacter c, Vector3 edge) => Vector3.Dot(c.Feet - edge, Forward) > 0.3f;

        /// <summary>Au-delà de la dernière rangée : le pont est franchi, on ne revient jamais en arrière à travers les dalles.</summary>
        bool Crossed(ChameleonCharacter c)
        {
            var last = tiles.Length > 0 ? tiles[tiles.Length - 1] : null;
            if (!last) return false;
            return Vector3.Dot(c.Feet - last.transform.position, Forward) > HalfTile - 0.15f;
        }

        float HalfTile => tiles.Length > 0 && tiles[0] ? tiles[0].size.y * 0.5f : 0.9f;

        IEnumerable<int> Neighbours(int i)
        {
            int r = i / columns, c = i % columns;
            if (r + 1 < Rows) yield return i + columns;
            if (c > 0) yield return i - 1;
            if (c + 1 < columns) yield return i + 1;
            if (r > 0) yield return i - columns;
        }

        /// <summary>Prochaine dalle d'un chemin sûr connu jusqu'à la dernière rangée (recherche en largeur) ; ExitStep si on y est.</summary>
        public int NextStep(int from)
        {
            var prev = new int[tiles.Length];
            for (int i = 0; i < prev.Length; i++) prev[i] = -2;
            var queue = new Queue<int>();
            if (from >= 0) { prev[from] = -1; queue.Enqueue(from); }
            else for (int c = 0; c < columns; c++) if (Walkable(tiles[c])) { prev[c] = -1; queue.Enqueue(c); }
            int goal = -1;
            while (queue.Count > 0 && goal < 0)
            {
                int i = queue.Dequeue();
                if (i / columns == Rows - 1) { goal = i; break; }
                foreach (int j in Neighbours(i)) if (prev[j] == -2 && Walkable(tiles[j])) { prev[j] = i; queue.Enqueue(j); }
            }
            if (goal < 0) return NoPath;
            if (goal == from) return ExitStep;
            int step = goal;
            while (prev[step] >= 0 && prev[step] != from) step = prev[step];
            return step;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot)) return DefaultOrder(bot);
            Vector3 edge = startEdge ? startEdge.position : transform.position;
            Vector3 look = tiles.Length > 0 && tiles[tiles.Length / 2] ? tiles[tiles.Length / 2].transform.position : edge + Vector3.forward;
            if (Crossed(bot))
                return BotOrder.MoveTo(exitPoint ? exitPoint.position + Formation(bot) : edge, 0.8f, direct: true, note: "quitte le pont");
            int here = TileUnder(bot);
            if (here < 0 && OnBridge(bot, edge)) here = TileNear(bot);
            if (here < 0 && !Scouted && Elapsed < ScoutPatience)
            {
                if (bot.Id == CharacterId.Calea) return BotOrder.Power(edge, look, "sonde le pont");
                return BotOrder.Stay(edge + Formation(bot) * 0.8f + Vector3.back * 1.4f, look, "attend la Vigilance de Caléa");
            }
            int next = NextStep(here);
            if (next == ExitStep)
                return BotOrder.MoveTo(exitPoint ? exitPoint.position + Formation(bot) : edge, 0.8f, direct: true, note: "quitte le pont");
            Vector3 hold = here >= 0 ? tiles[here].transform.position : edge + Formation(bot) * 0.8f + Vector3.back * 1.4f;
            if (next == NoPath) return Hold(hold, here, look, "attend qu'une dalle se reforme");
            if (!Claim(next, bot)) return Hold(hold, here, look, "attend son tour");
            return BotOrder.MoveTo(tiles[next].transform.position, 0.3f, direct: true, note: "dalle sûre");
        }

        /// <summary>Sur une dalle : rester au centre (pas de « place libre » qui déborderait sur une dalle fragile).</summary>
        static BotOrder Hold(Vector3 point, int here, Vector3 look, string note)
            => here >= 0 ? BotOrder.MoveTo(point, 0.25f, direct: true, note: note) : BotOrder.Stay(point, look, note);

        // ------------------------------------------------------------------ file indienne

        const float ClaimReach = 2.2f;
        readonly Dictionary<int, ChameleonCharacter> claims = new Dictionary<int, ChameleonCharacter>();

        /// <summary>
        /// Une dalle à la fois : on n'y avance que si personne ne s'y tient ni ne l'a réservée en étant encore tout près. L'équipe
        /// passe en file indienne, une dalle d'écart ; sans cela, quatre caméléons sur la même dalle s'écartent les uns des autres
        /// et débordent sur les dalles fragiles voisines.
        /// </summary>
        bool Claim(int tile, ChameleonCharacter bot)
        {
            Vector3 centre = tiles[tile].transform.position;
            foreach (var c in ChameleonCharacter.All)
                if (c != bot && !c.IsRespawning && (tiles[tile].IsOn(c) || Flat(c.Feet - centre) < 1.1f)) return false;
            if (claims.TryGetValue(tile, out var owner) && owner && owner != bot && !owner.IsRespawning && Flat(owner.Feet - centre) < ClaimReach) return false;
            foreach (var key in new List<int>(claims.Keys)) if (claims[key] == bot) claims.Remove(key);
            claims[tile] = bot;
            return true;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c) || Scouted) return null;
            return c.Id == CharacterId.Calea ? "Ta Vigilance montre les dalles fragiles." : "Certaines dalles sont fragiles : Caléa peut les repérer.";
        }
    }
}
