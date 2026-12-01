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

        public Crossing Next(ChameleonCharacter c)
        {
            if (c.Tongue.Target is TongueAnchor anchor)
                foreach (var x in crossings)
                    if (System.Array.IndexOf(x.anchors, anchor) >= 0) return current[c] = x;
            bool airborne = !c.Motor.IsGrounded || c.State != CharacterState.Normal;
            if (airborne && current.TryGetValue(c, out var last) && last != null) return last;
            foreach (var x in crossings)
                if (c.Feet.z < x.takeoff.position.z + PastTakeoff) return current[c] = x;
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

        protected static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
