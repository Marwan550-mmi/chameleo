using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier 3 — Les piliers jumeaux. Deux piliers identiques au milieu du gouffre, l'un est creux et s'effondre sous le poids (tiré au
    /// sort à chaque partie) : la Vigilance de Caléa montre lequel. On passe de l'un à l'autre bord à la langue, puis Caléane révèle le
    /// dernier anneau, celui de la corniche haute, caché dans le noir.
    /// </summary>
    public class Palier3Stalactites : CrossingCourse, IPowerRelay
    {
        const float RevealPatience = 45f, IdleReveal = 20f, LongWait = 100f;       // une Caléane inactive ne bloque pas l'équipe
        static readonly CharacterId[] Relay = { CharacterId.Calea, CharacterId.Caleane };
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => RingFound ? 2 : PillarKnown ? 1 : 0;

        [Tooltip("Chapeaux des deux piliers (gauche, droite)")] public CollapsingTile[] pillars = new CollapsingTile[0];
        [Tooltip("Où l'équipe se tient devant le gouffre")] public Transform edge;
        /// <summary>Le pilier creux de cette partie.</summary>
        public CollapsingTile Hollow { get; private set; }
        /// <summary>L'équipe sait lequel est creux : Caléa l'a vu, ou quelqu'un y est tombé.</summary>
        public bool PillarKnown => !Hollow || Hollow.Known;

        [Tooltip("Dernier anneau, éteint et invisible tant que Caléane ne l'a pas révélé")] public TongueAnchor ring;
        public RevealHint ringHint;
        [Tooltip("Anneau et cristal qui le signale")] public Renderer[] ringRenderers = new Renderer[0];
        [Tooltip("Où l'équipe attend, au pied de la paroi")] public Transform waitPoint;
        public bool RingFound { get; private set; }

        void Start()
        {
            ShowRing(IsComplete || !ringHint);
            if (pillars.Length == 0) return;
            Hollow = pillars[Random.Range(0, pillars.Length)];
            Hollow.enabled = false;                                   // réinscrit parmi les dangers en tant que dalle fragile
            Hollow.fragile = true;
            Hollow.enabled = true;
        }

        CollapsingTile Under(Vector3 p)
        {
            CollapsingTile best = null;
            foreach (var t in pillars) if (!best || Mathf.Abs(t.transform.position.x - p.x) < Mathf.Abs(best.transform.position.x - p.x)) best = t;
            return best;
        }

        protected override bool Allows(Crossing x, ChameleonCharacter c)
        {
            if (pillars.Length == 0) return true;
            bool outbound = System.Array.Exists(pillars, t => Flat(t.transform.position - x.landing.position) < 1f);
            if (outbound) return Under(x.landing.position) != Hollow;                               // consulté seulement une fois le creux connu
            bool leaving = System.Array.Exists(pillars, t => Flat(t.transform.position - x.takeoff.position) < 1.5f);
            return !leaving || Under(x.takeoff.position) == Under(c.Feet);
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
        public override bool HoldsVigilance => !PillarKnown && !CavePace.BotsMaySolve;

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (!PillarKnown && edge && bot.Motor.IsGrounded && bot.State == CharacterState.Normal && bot.Feet.z < edge.position.z + 1.5f)
            {
                Vector3 look = (pillars[0].transform.position + pillars[1].transform.position) * 0.5f;
                bool scout = bot.Id == CharacterId.Calea && CavePace.BotsMaySolve;
                if (scout) return BotOrder.Power(edge.position, look, "sonde les piliers");
                if (Elapsed < CavePace.NeverStuck) return BotOrder.Stay(edge.position - Vector3.forward * 1.6f + Formation(bot), look, "attend la Vigilance de Caléa");
            }
            if (!IsPastExit(bot) && bot.Motor.IsGrounded && WaitsForRing(bot))
                return BotOrder.Stay(waitPoint.position + Formation(bot) * 0.5f, ring.transform.position, "attend le prisme de Caléane");
            return base.GetOrder(bot);
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (!PillarKnown && edge && c.Feet.z < edge.position.z + 1.5f)
                return c.Id == CharacterId.Calea ? "Caléa : ta Vigilance sent lequel des deux piliers est creux." : "L'un des deux piliers est creux : Caléa peut le sentir.";
            if (!IsPastExit(c) && WaitsForRing(c))
                return c.Id == CharacterId.Caleane ? "Caléane : ton prisme montre l'anneau caché au-dessus de la paroi."
                                                   : "Un anneau est caché au-dessus de la paroi : Caléane peut le révéler.";
            return base.HintFor(c);
        }
    }
}
