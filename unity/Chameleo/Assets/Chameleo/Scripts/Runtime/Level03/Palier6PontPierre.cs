using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier 6 — Le pont vivant : Caléane révèle le levier-cristal, Caléo le tire (Force) et le pont remonte de l'abîme ; la braise jaillit
    /// alors par deux évents du tablier : Caléa voit venir les jets, Caléon abrite l'équipe sous son dôme. Les quatre pouvoirs à la suite.
    /// </summary>
    public class Palier6PontPierre : CrossingCourse, IPowerRelay
    {
        const float RevealPatience = 45f;                                 // une joueuse Caléane inactive ne bloque pas l'équipe
        static readonly CharacterId[] Relay = { CharacterId.Caleane, CharacterId.Caleo, CharacterId.Calea, CharacterId.Caleon };
        [Tooltip("Évents de braise du tablier")] public CaveHazard[] vents = new CaveHazard[0];
        [Tooltip("Devant le premier évent, sur la terre ferme")] public Transform bridgeHead;
        bool Foreseen => System.Array.Exists(vents, v => v && v.Foreseen);
        [Tooltip("Facultatif : le levier reste caché dans le noir tant que Caléane ne l'a pas révélé")] public RevealHint leverHint;
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => IsComplete ? 4 : bridge && bridge.IsTight ? !Foreseen ? 2 : ShieldPool.LiveCount > 0 ? 4 : 3 : LeverFound ? 1 : 0;
        public bool LeverFound { get; private set; }

        void Start()
        {
            foreach (var v in vents) if (v) v.Armed = false;
            if (leverHint) ShowLever(false); else LeverFound = true;
        }

        void ShowLever(bool on)
        {
            LeverFound = on;
            bridge.Hidden = !on;
            foreach (var r in leverHint.glowRenderers) if (r) r.enabled = on;
        }

        protected override void Update()
        {
            base.Update();
            foreach (var v in vents) if (v) v.Armed = bridge.IsTight;
            if (LeverFound || !leverHint) return;
            if (leverHint.RevealCount == 0 && !bridge.IsTight && !IsComplete && !(IsStarted && Elapsed > RevealPatience)) return;
            ShowLever(true);
            FxFactory.Burst(FxKind.Sparkle, leverHint.transform.position, leverHint.color, 1.4f);
            if (IsStarted && !IsComplete && !bridge.IsTight) Refine("Caléo, tire le levier de cristal !");
        }

        public WinchBridge bridge;
        public Transform caleoStand, waitPoint;

        protected override void OnForceComplete() { if (leverHint) ShowLever(true); if (bridge) bridge.ForceTight(); }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot)) return DefaultOrder(bot);
            if (bridge.IsTight) return Cross(bot);
            return bot.Id == CharacterId.Caleo && LeverFound ? BotOrder.Power(caleoStand.position, bridge.winch.transform.position, "tire le levier-cristal")
                                               : BotOrder.Stay(waitPoint.position + Formation(bot), bridge.bridge.position, LeverFound ? "attend le pont de pierre" : "attend le prisme de Caléane");
        }

        /// <summary>Sur le pont : Caléa regarde d'abord les évents ; chacun passe entre deux jets, ou sous le dôme.</summary>
        BotOrder Cross(ChameleonCharacter bot)
        {
            Vector3 goal = exitPoint.position;
            if (bridgeHead && bot.Id == CharacterId.Calea && !Foreseen && CavePace.BotsMaySolve && bot.Feet.z < bridgeHead.position.z + 1f)
                return BotOrder.Power(bridgeHead.position, vents[0].transform.position, "guette la braise");
            Vector3 axis = new Vector3(bridgeHead ? bridgeHead.position.x : 0f, goal.y, Mathf.Min(bot.Feet.z + 3f, goal.z));
            if (CaveHazard.MustWait(bot, axis, vents)) return BotOrder.Stay(bot.Feet, goal, "laisse passer le jet");
            return base.GetOrder(bot);
        }

        public override bool WantsReveal => !bridge.IsTight && !(leverHint && LeverFound) && (CavePace.BotsMaySolve || Elapsed > RevealPatience);

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (!LeverFound)
                return c.Id == CharacterId.Caleane ? "Caléane : ton prisme montre le levier caché dans le noir." : "Un levier est caché dans le noir : Caléane peut le révéler.";
            if (!bridge.IsTight)
                return c.Id == CharacterId.Caleo ? "Caléo : utilise ta Force sur le levier-cristal pour remonter le pont." :
                       c.Id == CharacterId.Caleane ? "Révéler montre le levier-cristal caché dans la paroi." : "Le pont de pierre est tombé : seul Caléo peut le remonter.";
            return c.Id == CharacterId.Caleon ? "Caléon : ton dôme arrête la braise, avance avec l'équipe."
                 : c.Id == CharacterId.Calea ? "Caléa : ta Vigilance montre quand la braise va jaillir." : "Passez juste après un jet, ou sous le dôme de Caléon.";
        }
    }
}
