using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>Palier 2 — Le cristal bloquant : un amas de cristal ferme le couloir ; seul Caléo peut le briser (Force, au contact).</summary>
    public class Palier2CristalBloquant : PuzzleZone
    {
        public BreakableCrystal wall;
        public Transform caleoStand, waitPoint;

        protected override void OnForceComplete() { if (wall && !wall.IsBroken) wall.gameObject.SetActive(false); }

        bool WallUp => wall && wall.gameObject.activeInHierarchy && !wall.IsBroken;

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot) || !WallUp) return DefaultOrder(bot);
            return bot.Id == CharacterId.Caleo ? BotOrder.Power(caleoStand.position, wall.transform.position, "brise le cristal")
                                               : BotOrder.Stay(waitPoint.position + Formation(bot), wall.transform.position, "attend Caléo");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c) || !WallUp) return null;
            return c.Id == CharacterId.Caleo ? "Caléo : approche-toi du cristal et utilise ta Force pour le briser !" : "Ce cristal est trop solide… seul Caléo peut le briser.";
        }
    }
}
