using UnityEngine;
using Chameleo.Level03;

namespace Chameleo.Level01
{
    /// <summary>
    /// Palier 2 de la grande forêt — La branche : un trou de 4 m coupe le sentier. Un premier caméléon se balance à la langue sous la
    /// branche, tire le levier de l'autre côté (à la langue) et le pont-levis s'abaisse pour les autres. On y apprend la langue.
    /// </summary>
    public class Palier2Branche : CrossingCourse
    {
        public Lever lever;
        public Drawbridge bridge;
        public Transform leverStand, waitPoint, bridgeStart, bridgeEnd;
        static readonly CharacterId[] SwingOrder = { CharacterId.Caleon, CharacterId.Calea, CharacterId.Caleane, CharacterId.Caleo };

        void Start()
        {
            if (lever) lever.Toggled += _ => { if (bridge) bridge.Lower(); };
        }

        bool bridgeAnnounced;

        protected override void Update()
        {
            base.Update();
            if (bridgeAnnounced || !IsStarted || IsComplete || !bridge || !bridge.IsDown) return;
            bridgeAnnounced = true;
            Refine(GameText.StepBridgeDown);
        }

        protected override void OnForceComplete() { if (bridge) bridge.ForceDown(); }

        bool Across(ChameleonCharacter c) => c.Feet.z > bridgeEnd.position.z + 0.3f;

        static ChameleonCharacter FirstBot(CharacterId[] order, System.Func<ChameleonCharacter, bool> ok)
        {
            foreach (var id in order)
            {
                var c = ChameleonCharacter.Find(id);
                if (c && !c.IsHuman && ok(c)) return c;
            }
            return null;
        }

        protected BotOrder WalkAcross(ChameleonCharacter bot)
        {
            float z = bot.Feet.z;
            if (z < bridgeStart.position.z - 0.6f) return BotOrder.MoveTo(bridgeStart.position + Formation(bot) * 0.3f, 0.5f, note: "vers le pont-levis");
            if (z < bridgeEnd.position.z + 1.2f) return BotOrder.MoveTo(bridgeEnd.position + Vector3.forward * 1.8f, 0.5f, direct: true, note: "traverse le pont-levis");
            return DefaultOrder(bot);
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (bridge && bridge.IsDown) return IsPastExit(bot) ? DefaultOrder(bot) : WalkAcross(bot);
            if (bot.State == CharacterState.Swinging || bot.Tongue.Target is TongueAnchor || !bot.Motor.IsGrounded) return base.GetOrder(bot);
            if (Across(bot))
            {
                var puller = FirstBot(SwingOrder, Across);
                if (puller == bot) return BotOrder.Tongue(leverStand.position, lever, "tire le levier à la langue");
                return BotOrder.Stay(waitPoint.position + Formation(bot), lever.transform.position, "attend le pont-levis");
            }
            bool someoneAcross = false;
            foreach (var c in ChameleonCharacter.All) if (Across(c)) someoneAcross = true;
            if (!someoneAcross && FirstBot(SwingOrder, c => !Across(c)) == bot && !HumanTrying()) return base.GetOrder(bot);
            return BotOrder.Stay(bridgeStart.position - Vector3.forward * 2.2f + Formation(bot), bridgeEnd.position, "attend le pont-levis");
        }

        /// <summary>Un joueur humain est déjà au bord du trou ou se balance : on lui laisse le premier essai.</summary>
        bool HumanTrying()
        {
            foreach (var c in ChameleonCharacter.All)
                if (c.IsHuman && (c.State == CharacterState.Swinging || Flat(c.Feet - bridgeStart.position) < 2.5f) && Elapsed < 25f) return true;
            return false;
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (bridge && bridge.IsDown) return null;
            if (c.State == CharacterState.Swinging) return "Saute pour lâcher la branche au-dessus de l'autre rive !";
            if (Across(c)) return "Tire le levier avec ta langue : le pont-levis va s'abaisser.";
            return "Lance ta langue sur la branche pour te balancer de l'autre côté !";
        }
    }
}
