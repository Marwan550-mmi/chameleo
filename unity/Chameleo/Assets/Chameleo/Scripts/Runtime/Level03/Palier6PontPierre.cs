using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>Palier 6 — Le pont de pierre : Caléane révèle le levier-cristal, Caléo le tire (Force) et le pont remonte du gouffre ;
    /// on franchit ensuite le second gouffre à la langue en passant par le pilier.</summary>
    public class Palier6PontPierre : CrossingCourse, IPowerRelay
    {
        const float RevealPatience = 45f;                                 // une joueuse Caléane inactive ne bloque pas l'équipe
        static readonly CharacterId[] Relay = { CharacterId.Caleane, CharacterId.Caleo };
        [Tooltip("Facultatif : le levier reste caché dans le noir tant que Caléane ne l'a pas révélé")] public RevealHint leverHint;
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => bridge && bridge.IsTight ? 2 : LeverFound ? 1 : 0;
        public bool LeverFound { get; private set; }

        void Start() { if (leverHint) ShowLever(false); else LeverFound = true; }

        void ShowLever(bool on)
        {
            LeverFound = on;
            bridge.Hidden = !on;
            foreach (var r in leverHint.glowRenderers) if (r) r.enabled = on;
        }

        protected override void Update()
        {
            base.Update();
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
            if (IsPastExit(bot) || bridge.IsTight) return base.GetOrder(bot);
            return bot.Id == CharacterId.Caleo && LeverFound ? BotOrder.Power(caleoStand.position, bridge.winch.transform.position, "tire le levier-cristal")
                                               : BotOrder.Stay(waitPoint.position + Formation(bot), bridge.bridge.position, LeverFound ? "attend le pont de pierre" : "attend le prisme de Caléane");
        }

        public override bool WantsReveal => !bridge.IsTight && !(leverHint && LeverFound) && Elapsed > (leverHint ? 2f : 6f);

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (!LeverFound)
                return c.Id == CharacterId.Caleane ? "Caléane : ton prisme montre le levier caché dans le noir." : "Un levier est caché dans le noir : Caléane peut le révéler.";
            if (!bridge.IsTight)
                return c.Id == CharacterId.Caleo ? "Caléo : utilise ta Force sur le levier-cristal pour remonter le pont." :
                       c.Id == CharacterId.Caleane ? "Révéler montre le levier-cristal caché dans la paroi." : "Le pont de pierre est tombé : seul Caléo peut le remonter.";
            return base.HintFor(c);
        }
    }
}
