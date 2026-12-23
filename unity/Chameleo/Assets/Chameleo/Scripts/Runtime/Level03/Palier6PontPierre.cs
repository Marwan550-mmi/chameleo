using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier 6 — Le pont vivant : Caléo lève le pont, puis l'équipe passe les deux trous volcaniques quand ils sont éteints.
    /// </summary>
    public class Palier6PontPierre : CrossingCourse, IPowerRelay
    {
        static readonly CharacterId[] Relay = { CharacterId.Caleo };
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => IsComplete || bridge && bridge.IsTight ? 1 : 0;

        [Tooltip("Trous volcaniques du tablier, dans l'ordre")] public CaveHazard[] vents = new CaveHazard[0];
        public WinchBridge bridge;
        public Transform caleoStand, waitPoint;

        void Start() { foreach (var v in vents) if (v) v.Armed = false; }

        protected override void Update()
        {
            base.Update();
            foreach (var v in vents) if (v) v.Armed = bridge.IsTight;
        }

        protected override void OnForceComplete() { if (bridge) bridge.ForceTight(); }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot)) return DefaultOrder(bot);
            if (bridge.IsTight) return Cross(bot);
            return bot.Id == CharacterId.Caleo ? BotOrder.Power(caleoStand.position, bridge.winch.transform.position, "tire le levier")
                                               : BotOrder.Stay(waitPoint.position + Formation(bot), bridge.bridge.position, "attend le pont de pierre");
        }

        BotOrder Cross(ChameleonCharacter bot)
        {
            Vector3 goal = exitPoint.position, axis = new Vector3(0f, goal.y, Mathf.Min(bot.Feet.z + 3f, goal.z));
            return CaveHazard.MustWait(bot, axis, vents) ? BotOrder.Stay(bot.Feet, goal, "attend que le trou s'éteigne") : base.GetOrder(bot);
        }

        public override string HintFor(ChameleonCharacter c) => IsPastExit(c) ? null : "Caléo lève le pont ; passez quand le trou est éteint.";
    }
}
