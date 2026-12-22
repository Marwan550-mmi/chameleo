using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier 3 — Les stalactites : on franchit le gouffre à la langue jusqu'à la corniche basse. Le dernier anneau, celui de la corniche
    /// haute, est caché dans le noir : l'équipe se retrouve au pied de la paroi, Caléane le révèle pour de bon et chacun s'y hisse.
    /// </summary>
    public class Palier3Stalactites : CrossingCourse, IPowerRelay
    {
        const float RevealPatience = 45f, IdleReveal = 20f, LongWait = 100f;       // une Caléane inactive ne bloque pas l'équipe
        static readonly CharacterId[] Relay = { CharacterId.Caleane };
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => RingFound ? 1 : 0;

        [Tooltip("Dernier anneau, éteint et invisible tant que Caléane ne l'a pas révélé")] public TongueAnchor ring;
        public RevealHint ringHint;
        [Tooltip("Anneau et cristal qui le signale")] public Renderer[] ringRenderers = new Renderer[0];
        [Tooltip("Où l'équipe attend, au pied de la paroi")] public Transform waitPoint;
        public bool RingFound { get; private set; }

        void Start() => ShowRing(IsComplete || !ringHint);

        void ShowRing(bool on)
        {
            RingFound = on;
            if (ring) ring.active = on;
            foreach (var r in ringRenderers) if (r) r.enabled = on;
        }

        static bool CaleaneIdle
        {
            get { var c = ChameleonCharacter.Find(CharacterId.Caleane); return c && c.IsHuman && c.IdleTime > IdleReveal; }
        }

        protected override void Update()
        {
            base.Update();
            if (RingFound || !ringHint) return;
            bool tooLong = IsStarted && (Elapsed > LongWait || Elapsed > RevealPatience && CaleaneIdle);
            if (ringHint.RevealCount == 0 && !IsComplete && !tooLong) return;
            ShowRing(true);
            FxFactory.Burst(FxKind.Sparkle, ring.transform.position, ringHint.color, 1.4f);
            AudioManager.Play(Sfx.Reveal, ring.transform.position);
        }

        protected override void OnForceComplete() { base.OnForceComplete(); ShowRing(true); }

        bool WaitsForRing(ChameleonCharacter c)
        {
            if (RingFound || !ring) return false;
            var x = Next(c);
            return x != null && System.Array.IndexOf(x.anchors, ring) >= 0;
        }

        public override bool WantsReveal => !RingFound && ringHint;

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (!IsPastExit(bot) && bot.Motor.IsGrounded && WaitsForRing(bot))
                return BotOrder.Stay(waitPoint.position + Formation(bot) * 0.5f, ring.transform.position, "attend le prisme de Caléane");
            return base.GetOrder(bot);
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (!IsPastExit(c) && WaitsForRing(c))
                return c.Id == CharacterId.Caleane ? "Caléane : ton prisme montre l'anneau caché au-dessus de la paroi."
                                                   : "Un anneau est caché au-dessus de la paroi : Caléane peut le révéler.";
            return base.HintFor(c);
        }
    }
}
