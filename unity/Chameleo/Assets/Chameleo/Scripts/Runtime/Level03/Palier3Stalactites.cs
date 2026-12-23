using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier 3 — Les deux piliers : on passe le gouffre à la langue, d'un pilier (au choix) à l'autre bord, puis Caléane révèle le dernier
    /// anneau, celui de la corniche haute, caché dans le noir.
    /// </summary>
    public class Palier3Stalactites : CrossingCourse, IPowerRelay
    {
        const float RevealPatience = 45f, IdleReveal = 20f, LongWait = 100f;       // une Caléane inactive ne bloque pas l'équipe
        static readonly CharacterId[] Relay = { CharacterId.Caleane };
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => RingFound ? 1 : 0;

        [Tooltip("Sommets des deux piliers (gauche, droite)")] public Transform[] pillars = new Transform[0];
        [Tooltip("Dernier anneau, éteint et invisible tant que Caléane ne l'a pas révélé")] public TongueAnchor ring;
        public RevealHint ringHint;
        [Tooltip("Anneau et cristal qui le signale")] public Renderer[] ringRenderers = new Renderer[0];
        [Tooltip("Où l'équipe attend, au pied de la paroi")] public Transform waitPoint;
        public bool RingFound { get; private set; }

        void Start() => ShowRing(IsComplete || !ringHint);

        /// <summary>Un bot sur deux par pilier à l'aller ; au retour, l'anneau du pilier où l'on se tient.</summary>
        protected override bool Allows(Crossing x, ChameleonCharacter c)
        {
            if (pillars.Length < 2) return true;
            foreach (var p in pillars)
            {
                if (Flat(p.position - x.landing.position) < 1f) return p == pillars[(int)c.Id % 2];
                if (Flat(p.position - x.takeoff.position) < 1.5f) return Mathf.Sign(p.position.x) == Mathf.Sign(c.Feet.x);
            }
            return true;
        }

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

        public override bool WantsReveal => !RingFound && ringHint && (CavePace.BotsMaySolve || Elapsed > RevealPatience);

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (!IsPastExit(bot) && bot.Motor.IsGrounded && WaitsForRing(bot))
                return BotOrder.Stay(waitPoint.position + Formation(bot) * 0.5f, ring.transform.position, "attend le prisme de Caléane");
            return base.GetOrder(bot);
        }

        public override string HintFor(ChameleonCharacter c) => IsPastExit(c) ? null : "Passez à la langue ; Caléane révèle le dernier anneau.";
    }
}
