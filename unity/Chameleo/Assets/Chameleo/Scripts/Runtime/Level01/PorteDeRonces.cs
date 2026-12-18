using UnityEngine;
using UnityEngine.AI;

namespace Chameleo.Level01
{
    /// <summary>
    /// Épreuve « La porte de ronces » (map 1, couloir entre les pierres de couleur et la branche) : un mur de ronces ferme le couloir.
    /// Le mécanisme qui l'ouvre est caché : le prisme de Caléane allume la rune de la porte et fait courir une veine de lumière jusqu'à
    /// une roue de pierre invisible. Autour de la roue, des pièges de ronces dorment sous les feuilles : la Vigilance de Caléa les
    /// montre. Caléo fait tourner la roue avec sa Force et la porte s'ouvre lentement ; s'il quitte la roue avant (renvoyé au point
    /// de contrôle par un piège), elle retombe. Depuis décembre 2026 le mur ne tire plus d'épines : plus aucune boule renvoyée.
    /// </summary>
    public class PorteDeRonces : PuzzleZone, IPowerRelay
    {
        public enum Gate { Closed, Opening, Open }

        const float TrapPatience = 10f, StandReach = 0.7f, Detour = 0.45f;

        public HiddenWheel wheel;
        public ThornSnare[] snares = new ThornSnare[0];
        public Transform gate;
        public Collider gateCollider;
        public NavMeshObstacle gateObstacle;
        public float openTime = 5f, gateDrop = 3.2f;
        [Tooltip("Devant la porte : l'équipe y attend")] public Transform head;
        public Transform revealStand, scoutStand, caleoStand;
        [Tooltip("Passage sûr entre les pièges pour rejoindre la roue")] public Transform safeApproach;

        Gate state = Gate.Closed;
        float progress, foundAt = -1f;
        int stepShown;
        Vector3 gateRest;
        ChameleonCharacter turner;

        public Gate State => state;
        public float Progress => progress;
        public int Failures { get; private set; }
        public bool IsOpen => state == Gate.Open;
        bool Found => wheel && wheel.Found;

        // relais : Caléane trouve la roue, Caléa montre les pièges qui l'entourent, Caléo tourne la roue
        static readonly CharacterId[] Relay = { CharacterId.Caleane, CharacterId.Calea, CharacterId.Caleo };
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => IsOpen ? 3 : Found && (TrapsKnown || state == Gate.Opening) ? 2 : Found ? 1 : 0;

        /// <summary>Les pièges sont connus (montrés par Caléa ou déjà déclenchés).</summary>
        public bool TrapsKnown
        {
            get
            {
                foreach (var s in snares) if (s && !s.Known) return false;
                return true;
            }
        }

        void Start()
        {
            if (gate) gateRest = gate.localPosition;
            if (!wheel) return;
            wheel.Revealed += () => foundAt = Time.time;
            wheel.Pushed += StartOpening;
        }

        void StartOpening(ChameleonCharacter by)
        {
            if (state != Gate.Closed) return;
            state = Gate.Opening;
            turner = by;
            wheel.Turning = true;
            AudioManager.Play(Sfx.Alert, gate ? gate.position : transform.position);
            GroupCamera.Shake(0.06f, 0.3f);
        }

        /// <summary>Caléo a quitté la roue avant l'ouverture : la porte retombe.</summary>
        void Fail()
        {
            state = Gate.Closed;
            Failures++;
            wheel.Turning = false;
            AudioManager.Play(Sfx.Wrong, wheel.transform.position);
            CaleaGuide.Say("roue-lachee", GameText.WheelDropped, GuideKind.Tip, ChameleonCharacter.Find(CharacterId.Caleo), 8f);
        }

        void Open()
        {
            state = Gate.Open;
            progress = 1f;
            if (wheel) wheel.Turning = false;
            if (gateCollider) gateCollider.enabled = false;
            if (gateObstacle) gateObstacle.enabled = false;
            Vector3 at = gate ? gate.position : transform.position;
            FxFactory.Burst(FxKind.Leaves, at + Vector3.up, new Color(0.35f, 0.5f, 0.2f), 1.8f);
            FxFactory.Burst(FxKind.Dust, at, new Color(0.6f, 0.52f, 0.4f), 1.4f);
            AudioManager.Play(Sfx.Success, at);
            GroupCamera.Shake(0.1f, 0.35f);
        }

        protected override void OnForceComplete()
        {
            if (wheel) wheel.MarkFound();
            Open();
            if (gate) gate.gameObject.SetActive(false);
        }

        protected override void Update()
        {
            if (state == Gate.Opening)
            {
                if (!turner || turner.IsRespawning) Fail();
                else
                {
                    progress = Mathf.Min(1f, progress + Time.deltaTime / Mathf.Max(0.5f, openTime));
                    if (progress >= 1f) Open();
                }
            }
            else if (state == Gate.Closed && progress > 0f) progress = Mathf.Max(0f, progress - Time.deltaTime / 0.8f);
            if (gate && gate.gameObject.activeSelf)
            {
                float e = state == Gate.Open ? 1f : progress;
                Vector3 shake = state == Gate.Opening ? Random.insideUnitSphere * 0.03f : Vector3.zero;
                gate.localPosition = gateRest + Vector3.down * (gateDrop * e * e) + shake;
            }
            if (!IsStarted || IsComplete) return;
            int step = RelayDone;
            if (step > stepShown)
            {
                stepShown = step;
                Refine(step == 1 ? GameText.StepWheelFound : step == 2 ? GameText.StepTrapsShown : GameText.StepGateOpen);
            }
            if (IsOpen) FinishWhenAllOut();
        }

        public override bool WantsReveal => !Found;

        // ------------------------------------------------------------------ bots

        Vector3 Look => gate ? gate.position + Vector3.up : transform.position + Vector3.forward;
        Vector3 WheelAt => wheel ? wheel.transform.position : transform.position;

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsOpen || IsPastExit(bot)) return DefaultOrder(bot);
            if (!Found)
            {
                if (bot.Id == CharacterId.Caleane && bot.Power.IsReady) return BotOrder.Power(revealStand.position, wheel.RevealPosition, "cherche le mécanisme caché");
                return Wait(bot, "attend le prisme de Caléane");
            }
            if (!TrapsKnown && Time.time - foundAt < TrapPatience)
            {
                if (bot.Id == CharacterId.Calea && bot.Power.IsReady) return BotOrder.Power(scoutStand.position, WheelAt, "repère les pièges");
                if (bot.Id == CharacterId.Calea) return BotOrder.Stay(scoutStand.position, WheelAt, "observe la roue");
                return Wait(bot, "attend la Vigilance de Caléa");
            }
            if (bot.Id != CharacterId.Caleo) return Wait(bot, state == Gate.Opening ? "attend que la porte s'ouvre" : "attend Caléo");
            if (!At(bot, caleoStand)) return Approach(bot, caleoStand.position, "va à la roue");
            if (state == Gate.Opening) return BotOrder.Stay(caleoStand.position, WheelAt, "tient la roue");
            if (bot.Power.IsReady && wheel.IsForceAvailable) return BotOrder.Power(caleoStand.position, WheelAt, "tourne la roue");
            return BotOrder.Stay(caleoStand.position, WheelAt, "attend sa Force");
        }

        BotOrder Wait(ChameleonCharacter bot, string note) => BotOrder.Stay(head.position + Formation(bot) * 0.7f, Look, note);

        static bool At(ChameleonCharacter bot, Transform stand) => Flat(bot.Feet - stand.position) < StandReach;

        /// <summary>Vers la roue sans marcher sur un piège : détour par le passage sûr si la ligne droite en frôle un.</summary>
        BotOrder Approach(ChameleonCharacter bot, Vector3 target, string note)
        {
            if (safeApproach && Crosses(bot.Feet, target) && Flat(bot.Feet - safeApproach.position) > 0.6f)
                return BotOrder.MoveTo(safeApproach.position, 0.45f, direct: true, note: note + " (évite les pièges)");
            return BotOrder.MoveTo(target, 0.35f, direct: true, note: note);
        }

        bool Crosses(Vector3 from, Vector3 to)
        {
            foreach (var s in snares)
            {
                if (!s) continue;
                Vector3 a = from, b = to, p = s.transform.position;
                a.y = b.y = p.y = 0f;
                Vector3 ab = b - a;
                float t = ab.sqrMagnitude > 0.001f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                if (Vector3.Distance(a + ab * t, p) < s.radius + Detour) return true;
            }
            return false;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        // ------------------------------------------------------------------ indications (télé)

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsOpen || IsPastExit(c)) return null;
            switch (c.Id)
            {
                case CharacterId.Caleane: return Found ? null : "Caléane : ton prisme peut trouver le mécanisme caché.";
                case CharacterId.Calea: return !Found || TrapsKnown ? null : "Caléa : des pièges dorment autour de la roue.";
                case CharacterId.Caleo: return Found ? "Caléo : tourne la roue avec ta Force." : null;
                default: return null;
            }
        }
    }
}
