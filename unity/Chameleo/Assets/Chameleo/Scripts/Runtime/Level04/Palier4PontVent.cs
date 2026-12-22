using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level04
{
    /// <summary>Palier 4 — Le pont dans le vent : Caléo tend le pont au treuil ; on traverse pendant l'accalmie (Caléa l'annonce)
    /// ou sous le bouclier de Caléon.</summary>
    public class Palier4PontVent : PuzzleZone, IPowerRelay
    {
        static readonly CharacterId[] Relay = { CharacterId.Caleo, CharacterId.Caleon };
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => IsComplete ? 2 : bridge && bridge.IsTight ? 1 : 0;

        public WinchBridge bridge;
        public WindGust gust;
        public Transform caleoStand, bridgeStart;
        public Transform[] bridgePath = new Transform[0];
        readonly Dictionary<ChameleonCharacter, int> progress = new Dictionary<ChameleonCharacter, int>();
        [Tooltip("Temps de calme nécessaire pour traverser le pont (20 m à 4 m/s, avec marge)")] public float CrossingTime = 6f;

        protected override void OnForceComplete() { if (bridge) bridge.ForceTight(); }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot)) return DefaultOrder(bot);
            if (!bridge.IsTight)
                return bot.Id == CharacterId.Caleo ? BotOrder.Power(caleoStand.position, bridge.winch.transform.position, "tend le pont au treuil")
                                                   : BotOrder.Stay(bridgeStart.position - bridgeStart.forward * 2f + Formation(bot), bridgeStart.position, "attend que Caléo tende le pont");
            progress.TryGetValue(bot, out int next);
            if (Vector3.Dot(bot.Feet - bridgeStart.position, bridgeStart.forward) < -0.5f) next = 0;   // retombé au point de contrôle
            bool onBridge = next > 0;
            if (!onBridge && !bot.IsShielded && (gust.IsGusting || gust.TimeToNextGust < CrossingTime))
                return BotOrder.Stay(bridgeStart.position - bridgeStart.forward * 1.2f + Formation(bot) * 0.5f, bridgeStart.position, "attend l'accalmie");
            if (Vector3.Distance(bot.Feet, bridgePath[next].position) < 1.2f) next = Mathf.Min(next + 1, bridgePath.Length - 1);
            progress[bot] = next;
            return BotOrder.MoveTo(bridgePath[next].position, 0.6f, direct: true, note: "traverse le pont");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (!bridge.IsTight) return c.Id == CharacterId.Caleo ? "Caléo : utilise ta Force sur le treuil pour tendre le pont." : "Le pont est détendu : Caléo doit le tendre.";
            return gust.IsGusting ? "Rafale ! Attendez l'accalmie… ou le bouclier de Caléon." : "Traversez pendant l'accalmie.";
        }
    }
}
