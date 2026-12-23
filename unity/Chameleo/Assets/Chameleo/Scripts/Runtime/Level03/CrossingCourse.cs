using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>Palier de gouffres : une suite de traversées à la langue (balancement ou traction) dans le sens de la progression (+Z).
    /// Chaque bot prend la première traversée dont il n'a pas encore quitté le point d'élan.</summary>
    public class CrossingCourse : PuzzleZone
    {
        const float PastTakeoff = 1.5f;
        public Crossing[] crossings = new Crossing[0];
        readonly Dictionary<ChameleonCharacter, Crossing> current = new Dictionary<ChameleonCharacter, Crossing>();

        /// <summary>Faux : une autre traversée du même gouffre convient mieux à ce caméléon (piliers jumeaux du palier 3).</summary>
        protected virtual bool Allows(Crossing x, ChameleonCharacter c) => true;

        public Crossing Next(ChameleonCharacter c)
        {
            if (c.Tongue.Target is TongueAnchor anchor)
                foreach (var x in crossings)
                    if (System.Array.IndexOf(x.anchors, anchor) >= 0) return current[c] = x;
            bool airborne = !c.Motor.IsGrounded || c.State != CharacterState.Normal;
            if (airborne && current.TryGetValue(c, out var last) && last != null) return last;
            foreach (var x in crossings)
                if (c.Feet.z < x.takeoff.position.z + PastTakeoff && Allows(x, c)) return current[c] = x;
            return current[c] = null;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot)) return DefaultOrder(bot);
            var x = Next(bot);
            if (x == null) return DefaultOrder(bot);
            bool grounded = bot.State == CharacterState.Normal && bot.Motor.IsGrounded;
            if (grounded && Flat(bot.Feet - x.takeoff.position) > 3f)
                return BotOrder.MoveTo(x.takeoff.position, 0.6f, note: x.grapple ? "vers l'anneau" : "vers le gouffre");
            if (x.grapple) return BotOrder.Tongue(x.takeoff.position, x.anchors[0], "se hisse à la langue");
            return BotOrder.Swing(x.takeoff.position, x.anchors, x.landing.position, "se balance au-dessus du gouffre");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (c.State == CharacterState.Swinging) return "Langue sur le cristal suivant, puis Saut pour lâcher !";
            var x = Next(c);
            return x != null && x.grapple ? "Lance ta langue sur l'anneau : elle te hisse de l'autre côté." : "Lance ta langue vers les cristaux suspendus pour te balancer.";
        }

        /// <summary>
        /// Traversée d'un pont étroit par un bot : s'aligner sur l'axe avant le tablier, attendre son tour, puis passer en suivant
        /// l'axe (le but avance devant lui sur l'axe, la dérive se corrige en marchant). Un bot qui arrivait de biais et visait
        /// directement l'autre bout pouvait sortir du tablier de 2,4 m et tomber.
        /// </summary>
        protected BotOrder CrossNarrowBridge(ChameleonCharacter bot, Transform start, Transform end)
        {
            Vector3 a = start.position, b = end.position, axis = b - a;
            axis.y = 0f;
            float length = axis.magnitude;
            if (length < 0.01f) return DefaultOrder(bot);
            axis /= length;
            Vector3 right = Vector3.Cross(Vector3.up, axis), d = bot.Feet - a;
            float along = Vector3.Dot(d, axis), side = Vector3.Dot(d, right);
            Vector3 entry = a - axis * 0.9f;
            if (along > length + 1.2f) return DefaultOrder(bot);
            if (along < -1.6f) return BotOrder.MoveTo(entry - axis * 0.4f + right * Formation(bot).x * 0.4f, 0.5f, note: "vers le pont-levis");
            if (along < -0.2f)
            {
                if (BridgeBusy(bot, a, b))
                    return BotOrder.Stay(entry - axis * 0.6f + right * Formation(bot).x * 0.5f, b, "attend son tour sur le pont-levis");
                if (Mathf.Abs(side) > 0.3f) return BotOrder.MoveTo(entry, 0.2f, direct: true, note: "s'aligne sur le pont-levis");
            }
            return BotOrder.MoveTo(a + axis * Mathf.Min(along + 1.5f, length + 1.8f), 0.4f, direct: true, note: "traverse le pont-levis");
        }

        /// <summary>
        /// Pont étroit (tablier de 2,4 m) : un caméléon y est déjà, devant soi ? Les bots passent alors un par un — à trois de front,
        /// ils se bousculent et l'un finit par tomber à côté du tablier.
        /// </summary>
        protected static bool BridgeBusy(ChameleonCharacter self, Vector3 start, Vector3 end)
        {
            Vector3 axis = end - start;
            axis.y = 0f;
            float length = axis.magnitude;
            if (length < 0.01f) return false;
            axis /= length;
            float mine = Vector3.Dot(self.Feet - start, axis);
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c == self || c.IsRespawning) continue;
                Vector3 d = c.Feet - start;
                float along = Vector3.Dot(d, axis);
                float side = Flat(d - axis * along);
                if (side >= 2.2f || along >= length + 0.4f) continue;
                if (along > -0.3f && along > mine) return true;                           // déjà sur le tablier, devant soi
                if (along > -1.6f && Mathf.Abs(along - mine) < 0.4f && c.Id < self.Id) return true;   // côte à côte au bord : priorité fixe
            }
            return false;
        }

        protected static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
