using UnityEngine;
using Chameleo.Level03;

namespace Chameleo.Level01
{
    /// <summary>
    /// Palier 4 de la grande forêt — Les trois leviers : un ravin de 5 m. Caléo s'y hisse à la langue jusqu'à l'anneau du poteau
    /// d'en face ; là, trois leviers lourds, un seul abaisse le pont-levis. Caléane le révèle, Caléo le tire avec sa Force.
    /// </summary>
    public class Palier4Leviers : CrossingCourse
    {
        public Lever good;
        public Lever[] decoys = new Lever[0];
        public Drawbridge bridge;
        public Transform caleoStand, waitPoint, bridgeStart, bridgeEnd;

        void Start()
        {
            if (good) good.Toggled += _ => { if (bridge) bridge.Lower(); };
            foreach (var d in decoys)
            {
                if (!d) continue;
                var lever = d;
                lever.Toggled += _ =>
                {
                    FxFactory.Burst(FxKind.Dust, lever.transform.position + Vector3.up, new Color(0.8f, 0.7f, 0.55f));
                    CaleaGuide.Say("levier-faux:" + lever.name, GameText.WrongLever, GuideKind.Tip, ChameleonCharacter.Find(CharacterId.Caleo), 12f);
                };
            }
        }

        protected override void OnForceComplete() { if (bridge) bridge.ForceDown(); }

        bool Across(ChameleonCharacter c) => c.Feet.z > bridgeEnd.position.z + 0.3f;

        BotOrder WalkAcross(ChameleonCharacter bot)
        {
            float z = bot.Feet.z;
            if (z < bridgeStart.position.z - 0.6f) return BotOrder.MoveTo(bridgeStart.position + Formation(bot) * 0.3f, 0.5f, note: "vers le pont-levis");
            if (z < bridgeEnd.position.z + 1.2f) return BotOrder.MoveTo(bridgeEnd.position + Vector3.forward * 1.8f, 0.5f, direct: true, note: "traverse le pont-levis");
            return DefaultOrder(bot);
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (bridge && bridge.IsDown) return IsPastExit(bot) ? DefaultOrder(bot) : WalkAcross(bot);
            if (bot.Id == CharacterId.Caleo)
            {
                if (bot.State == CharacterState.Swinging || bot.Tongue.Target is TongueAnchor || !bot.Motor.IsGrounded || !Across(bot)) return base.GetOrder(bot);
                return BotOrder.Power(caleoStand.position, good.AttachPoint, "tire le bon levier");
            }
            return BotOrder.Stay(waitPoint.position + Formation(bot), bridgeEnd.position, "attend que Caléo baisse le pont");
        }

        public override bool WantsReveal => bridge && !bridge.IsDown;

        public override string HintFor(ChameleonCharacter c)
        {
            if (bridge && bridge.IsDown) return null;
            if (c.Id == CharacterId.Caleo)
                return Across(c) ? "Caléo : utilise ta Force sur le levier qui brille !" : "Caléo : vise l'anneau du poteau avec ta langue pour passer le ravin !";
            if (c.Id == CharacterId.Caleane) return "Révéler montre à Caléo le bon levier.";
            return "Ces leviers sont trop lourds : seul Caléo peut les tirer.";
        }
    }
}
