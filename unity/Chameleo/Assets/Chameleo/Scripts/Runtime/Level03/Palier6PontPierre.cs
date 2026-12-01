using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>Palier 6 — Le pont de pierre : Caléane révèle le levier-cristal, Caléo le tire (Force) et le pont remonte du gouffre ;
    /// on franchit ensuite le second gouffre à la langue en passant par le pilier.</summary>
    public class Palier6PontPierre : CrossingCourse
    {
        public WinchBridge bridge;
        public Transform caleoStand, waitPoint;

        protected override void OnForceComplete() { if (bridge) bridge.ForceTight(); }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot) || bridge.IsTight) return base.GetOrder(bot);
            return bot.Id == CharacterId.Caleo ? BotOrder.Power(caleoStand.position, bridge.winch.transform.position, "tire le levier-cristal")
                                               : BotOrder.Stay(waitPoint.position + Formation(bot), bridge.bridge.position, "attend le pont de pierre");
        }

        public override bool WantsReveal => !bridge.IsTight && Elapsed > 6f;

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (!bridge.IsTight)
                return c.Id == CharacterId.Caleo ? "Caléo : utilise ta Force sur le levier-cristal pour remonter le pont." :
                       c.Id == CharacterId.Caleane ? "Révéler montre le levier-cristal caché dans la paroi." : "Le pont de pierre est tombé : seul Caléo peut le remonter.";
            return base.HintFor(c);
        }
    }
}
