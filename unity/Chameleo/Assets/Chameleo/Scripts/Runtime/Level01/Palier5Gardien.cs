using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Palier 5 de la grande forêt — Le gardien du pont. Un menhir du cercle est un gardien de pierre : dès qu'un caméléon pose le
    /// pied sur le pont de planches, il tire des graines de pierre. Un barrage de pierre ferme le bout du pont ; une rune cachée y
    /// est gravée. Chaque pouvoir compte :
    /// Caléa repère le gardien et montre ses tirs, Caléon couvre la traversée de son dôme, Caléane révèle la rune, Caléo la brise
    /// (avant la révélation, sa Force rebondit sur le barrage). La rune brisée, le gardien s'endort et le passage s'ouvre.
    /// </summary>
    public class Palier5Gardien : PuzzleZone, IPowerRelay
    {
        const float GatherRadius = 3f, AssaultWindow = 8f;
        static readonly Vector3 Up = Vector3.up;

        public StoneGuardian guardian;
        public BreakableCrystal barrier;
        public SleepRune rune;
        [Tooltip("Tête du pont, hors de portée du gardien : l'équipe s'y prépare")] public Transform head;
        public Transform domeStand, revealStand, caleonStand, caleoStand;

        float assaultUntil;
        int stepShown;

        public bool IsOpen => !barrier || barrier.IsBroken || !barrier.gameObject.activeInHierarchy;
        bool RuneFound => !rune || rune.Found;

        // relais : Caléa repère le gardien, Caléon tient le dôme, Caléane révèle la rune, Caléo la brise
        static readonly CharacterId[] Relay = { CharacterId.Calea, CharacterId.Caleon, CharacterId.Caleane, CharacterId.Caleo };
        bool spotted, domed;
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone
        {
            get
            {
                if (IsOpen) return 4;
                if (RuneFound) return 3;
                spotted |= guardian && guardian.IsAnticipated;
                var caleon = ChameleonCharacter.Find(CharacterId.Caleon);
                domed |= spotted && caleon && caleon.Power.IsActive;
                return domed ? 2 : spotted ? 1 : 0;
            }
        }

        void Start()
        {
            if (barrier)
            {
                barrier.locked = !RuneFound;
                barrier.Broken += _ => Open();
                barrier.Repelled += _ => CaleaGuide.Say("rune-cachee", GameText.RuneHidden, GuideKind.Tip, ChameleonCharacter.Find(CharacterId.Caleane), 10f);
            }
            if (rune) rune.Revealed += () => { if (barrier) barrier.locked = false; };
        }

        /// <summary>La rune brisée endort le gardien : ses yeux s'éteignent, il ne tire plus.</summary>
        void Open()
        {
            if (!guardian || guardian.Silenced) return;
            guardian.Silenced = true;
            FxFactory.Pulse(guardian.transform.position + Up * 0.1f, 4f, new Color(0.72f, 0.42f, 1f));
            FxFactory.Burst(FxKind.Dust, guardian.transform.position + Up, new Color(0.75f, 0.72f, 0.68f), 1.6f);
            GroupCamera.Shake(0.12f, 0.35f);
        }

        protected override void OnForceComplete()
        {
            if (rune) rune.MarkFound();
            if (barrier && !barrier.IsBroken) barrier.gameObject.SetActive(false);
            if (guardian) guardian.Silenced = true;
        }

        protected override void Update()
        {
            if (!IsStarted || IsComplete) return;
            int step = IsOpen ? 2 : RuneFound ? 1 : 0;
            if (step > stepShown)
            {
                stepShown = step;
                Refine(step == 1 ? GameText.StepRuneFound : GameText.StepGuardianAsleep);
            }
            if (IsOpen) FinishWhenAllOut();
        }

        public override bool WantsReveal => !IsOpen && !RuneFound;

        // ------------------------------------------------------------------ bots

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsOpen || IsPastExit(bot)) return DefaultOrder(bot);
            var caleon = ChameleonCharacter.Find(CharacterId.Caleon);
            bool dome = caleon && !caleon.IsRespawning && caleon.Power.IsActive;
            if (!dome && Time.time >= assaultUntil && ReadyToCross(caleon)) assaultUntil = Time.time + AssaultWindow;
            return dome || Time.time < assaultUntil ? Assault(bot, caleon, dome) : Prepare(bot);
        }

        Vector3 Look => guardian ? guardian.transform.position + Up * 1.5f : barrier ? barrier.transform.position : head.position + Vector3.forward;

        /// <summary>À la tête du pont : Caléa repère d'abord le gardien, tout le monde attend le dôme.</summary>
        BotOrder Prepare(ChameleonCharacter bot)
        {
            if (bot.Id == CharacterId.Calea && guardian && !guardian.IsAnticipated && bot.Power.IsReady)
                return BotOrder.Power(head.position + Vector3.forward * 0.8f, Look, "repère le gardien");
            return BotOrder.Stay(head.position + Formation(bot) * 0.6f, Look, "attend le dôme de Caléon");
        }

        /// <summary>On s'élance quand les bots sont réunis, le gardien repéré et les pouvoirs utiles rechargés.</summary>
        bool ReadyToCross(ChameleonCharacter caleon)
        {
            if (!caleon || caleon.IsRespawning || caleon.IsHuman || !caleon.Power.IsReady) return false;
            var calea = ChameleonCharacter.Find(CharacterId.Calea);
            if (guardian && !guardian.IsAnticipated && calea && !calea.IsHuman && !calea.IsRespawning) return false;
            var caleane = ChameleonCharacter.Find(CharacterId.Caleane);
            if (!RuneFound && caleane && !caleane.IsHuman && !caleane.IsRespawning && !caleane.Power.IsReady) return false;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsHuman || c.IsRespawning) continue;
                Vector3 d = c.Feet - head.position;
                d.y = 0f;
                if (d.magnitude > GatherRadius) return false;
            }
            return true;
        }

        /// <summary>Traversée sous le dôme : Caléon avance, les autres restent sous sa protection ; Caléane révèle, Caléo brise.</summary>
        BotOrder Assault(ChameleonCharacter bot, ChameleonCharacter caleon, bool dome)
        {
            switch (bot.Id)
            {
                case CharacterId.Caleon:
                    if (dome) return BotOrder.MoveTo(RuneFound ? caleonStand.position : revealStand.position + Vector3.forward * 0.6f, 0.4f, direct: true, note: "couvre l'équipe");
                    if (bot.Power.IsReady) return BotOrder.Power(domeStand.position, Look, "déploie le dôme");
                    break;
                case CharacterId.Caleane:
                    if (dome && !RuneFound && bot.Power.IsReady) return BotOrder.Power(revealStand.position, rune.RevealPosition, "révèle la rune");
                    break;
                case CharacterId.Caleo:
                    if (dome && RuneFound && barrier) return BotOrder.Power(caleoStand.position, barrier.transform.position + Up, "brise la rune");
                    break;
            }
            if (!dome || !caleon) return BotOrder.Stay(head.position + Formation(bot) * 0.6f, Look, "se replie à la tête du pont");
            return BotOrder.MoveTo(Escort(bot, caleon), 0.35f, direct: true, note: "sous le dôme");
        }

        /// <summary>Place sous le dôme, près de Caléon (pont étroit : petit écart latéral).</summary>
        static Vector3 Escort(ChameleonCharacter bot, ChameleonCharacter caleon)
        {
            Vector3 offset;
            switch (bot.Id)
            {
                case CharacterId.Caleo: offset = new Vector3(-0.5f, 0f, 1.0f); break;
                case CharacterId.Calea: offset = new Vector3(0.5f, 0f, 0.4f); break;
                default: offset = new Vector3(-0.4f, 0f, -0.7f); break;
            }
            return caleon.Feet + offset;
        }

        // ------------------------------------------------------------------ indications (télé)

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsOpen) return null;
            switch (c.Id)
            {
                case CharacterId.Calea: return guardian && guardian.IsAnticipated ? null : "Caléa : ta Vigilance montre les tirs du gardien.";
                case CharacterId.Caleon: return "Caléon : ton dôme protège l'équipe sur le pont.";
                case CharacterId.Caleane: return RuneFound ? null : "Caléane : révèle la rune cachée dans le barrage.";
                case CharacterId.Caleo: return RuneFound ? "Caléo : brise la rune avec ta Force !" : "Caléo : le barrage résiste tant que la rune est cachée.";
                default: return null;
            }
        }
    }
}
