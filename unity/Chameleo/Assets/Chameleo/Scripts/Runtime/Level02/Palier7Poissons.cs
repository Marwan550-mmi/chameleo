using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level02
{
    /// <summary>Palier 7 — La montée et le fleuve aux poissons : avancer de rocher en rocher en sécurisant les rochers.</summary>
    public class Palier7Poissons : PuzzleZone
    {
        public override bool WaitingOnUnsafeGroundExpected => true;
        public FishRock[] rocks = new FishRock[0];
        public JumpingFish[] fish = new JumpingFish[0];
        public Transform southTakeoff, northLanding;
        public float safeMargin = 1.25f;

        int RockIndex(ChameleonCharacter c)
        {
            for (int i = rocks.Length - 1; i >= 0; i--) if (rocks[i].IsOn(c)) return i;
            return -1;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot)) return DefaultOrder(bot);
            if (!bot.Motor.IsGrounded) return BotOrder.Idle();
            int i = RockIndex(bot);
            int next = i + 1;
            Vector3 landing = next < rocks.Length ? rocks[next].Top : northLanding.position;
            if (i < 0 && Vector3.Distance(bot.Feet, southTakeoff.position) > 2.5f) return BotOrder.MoveTo(southTakeoff.position, 0.4f, note: "vers la rive");
            Vector3 takeoff = i < 0 ? southTakeoff.position : rocks[i].Top + Dir(landing - rocks[i].Top) * 0.3f;
            bool roomy = next >= rocks.Length || rocks[next].Count < 2;
            var f = next < fish.Length ? fish[next] : null;
            bool safe = f == null || f.IsSuppressed || f.TimeToNextJump > safeMargin;
            if (roomy && safe) return BotOrder.Jump(takeoff, landing, next < rocks.Length ? $"saute vers le rocher {next + 1}" : "rejoint la rive");
            return BotOrder.Stay(takeoff, landing, "guette le poisson");
        }

        static Vector3 Dir(Vector3 v) { v.y = 0f; return v.normalized; }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            return "Un rocher occupé est sûr : les poissons ne sautent plus au-dessus. Guettez les bulles !";
        }
    }
}
