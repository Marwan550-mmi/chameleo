using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Palier 7 de la grande forêt — Le réveil du gardien (refonte de décembre 2026). Une petite salle devant le pont ; un géant de
    /// pierre endormi en ferme le passage. Chaque pouvoir compte, et tout le monde joue :
    /// Caléa trouve le mécanisme caché (dalles, rainure, encoche, bloc), Caléane en révèle les symboles (la combinaison au-dessus
    /// du gardien), les quatre recopient la combinaison en montant sur les dalles, Caléo pousse le bloc dans l'encoche — le géant
    /// se réveille et lance des rochers — et le dôme de Caléon protège l'équipe : quand ses rochers s'écrasent sur le dôme, le
    /// gardien s'apaise, s'écarte et laisse passer. Aucune cinématique ne bloque les commandes.
    /// </summary>
    public class Palier5Gardien : PuzzleZone, IPowerRelay
    {
        /// <summary>Rochers arrêtés par le dôme pour apaiser le gardien.</summary>
        public const int CalmAfter = 2;
        const float OffDial = 1.4f, ApproachRange = 1.6f, ShelterRadius = 1.8f, EscortTolerance = 0.45f;

        public StoneGiant giant;
        public StoneGuardian guardian;
        public GuardianMechanism mechanism;
        [Tooltip("D'où Caléa cherche, Caléane révèle, Caléo pousse ; où l'équipe s'abrite sous le dôme")]
        public Transform scoutStand, revealStand, pushStand, shelter;

        int stepShown, blockedAtWake;

        public bool IsOpen => !giant || giant.PassageOpen;
        bool Calmed => !giant || giant.State >= StoneGiant.Mood.Calming;
        GuardianMechanism.Stage Stage => mechanism ? mechanism.State : GuardianMechanism.Stage.Seated;

        // relais : Caléa trouve, Caléane révèle, (les quatre recopient), Caléo pousse, Caléon protège
        static readonly CharacterId[] Relay = { CharacterId.Calea, CharacterId.Caleane, CharacterId.Caleo, CharacterId.Caleon };
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => Calmed ? 4 : Stage >= GuardianMechanism.Stage.Sliding ? 3 : Stage >= GuardianMechanism.Stage.Revealed ? 2 : Stage >= GuardianMechanism.Stage.Found ? 1 : 0;

        void Start()
        {
            if (giant) giant.WokeUp += () => blockedAtWake = guardian ? guardian.Blocked : 0;
            if (mechanism && giant) mechanism.Revealed += () => giant.quietSnores = true;   // la combinaison s'affiche au-dessus de lui
        }

        protected override void OnForceComplete()
        {
            if (mechanism) mechanism.ForceSeat();
            if (giant) giant.SnapCalm();
            if (guardian) guardian.Silenced = true;
        }

        protected override void Update()
        {
            if (!IsStarted || IsComplete) return;
            if (giant && guardian && giant.State == StoneGiant.Mood.Awake && guardian.Blocked - blockedAtWake >= CalmAfter) giant.Calm();
            int step = Calmed ? 5 : giant && giant.State != StoneGiant.Mood.Asleep ? 4 : Stage >= GuardianMechanism.Stage.Unlocked ? 3
                : Stage == GuardianMechanism.Stage.Revealed ? 2 : Stage == GuardianMechanism.Stage.Found ? 1 : 0;
            if (step > stepShown)
            {
                stepShown = step;
                Refine(step == 1 ? GameText.StepMechanismFound : step == 2 ? GameText.StepCopySymbols : step == 3 ? GameText.StepPushBlock
                    : step == 4 ? GameText.StepGuardianAwake : GameText.StepGuardianCalm);
            }
            if (IsOpen) FinishWhenAllOut();
        }

        public override bool WantsReveal => Stage == GuardianMechanism.Stage.Found;

        // ------------------------------------------------------------------ bots

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsOpen || IsPastExit(bot) || !mechanism || !giant) return DefaultOrder(bot);
            Vector3 look = giant.HeadPosition;
            switch (Stage)
            {
                case GuardianMechanism.Stage.Hidden:
                    if (bot.Id == CharacterId.Calea && bot.Power.IsReady) return BotOrder.Power(scoutStand.position, look, "cherche le mécanisme caché");
                    return Wait(bot, look);
                case GuardianMechanism.Stage.Found:
                    if (bot.Id == CharacterId.Caleane && bot.Power.IsReady) return BotOrder.Power(revealStand.position, mechanism.RevealPosition, "révèle les symboles");
                    return Wait(bot, look);
                case GuardianMechanism.Stage.Revealed:
                    return Dials(bot, look);
                case GuardianMechanism.Stage.Unlocked:
                    if (bot.Id == CharacterId.Caleo)
                        return TeamSheltered()
                            ? BotOrder.Power(pushStand.position, mechanism.block.transform.position + Vector3.up * 0.5f, "pousse le bloc dans l'encoche")
                            : BotOrder.Stay(pushStand.position + Vector3.left * 0.6f, look, "attend que l'équipe soit à l'abri");
                    return Shelter(bot);
                default:
                    return Shelter(bot);
            }
        }

        BotOrder Wait(ChameleonCharacter bot, Vector3 look)
        {
            Vector3 home = checkpoint ? checkpoint.transform.position : transform.position;
            return BotOrder.Stay(home + Vector3.forward * 1.2f + Formation(bot) * 0.7f, look, "observe le gardien");
        }

        /// <summary>Énigme : chacun sa dalle (de gauche à droite : Caléa, Caléane, Caléo, Caléon) ; on monte, on descend, jusqu'au bon symbole.</summary>
        BotOrder Dials(ChameleonCharacter bot, Vector3 look)
        {
            var dial = DialFor(bot);
            if (!dial || dial.IsRight) return Wait(bot, look);
            Vector3 center = dial.transform.position, off = center + Vector3.right * OffDial;
            if (dial.Contains(bot, 0.3f)) return BotOrder.MoveTo(off, 0.3f, direct: true, note: "descend de la dalle");
            Vector3 d = bot.Feet - center;
            d.y = 0f;
            // on rejoint d'abord le bord côté caméra : en longeant la rangée, on ferait tourner les dalles des autres
            if (d.magnitude > ApproachRange) return BotOrder.MoveTo(off, 0.35f, note: "rejoint sa dalle");
            return BotOrder.MoveTo(center, 0.25f, direct: true, note: "monte sur la dalle");
        }

        RuneDial DialFor(ChameleonCharacter bot)
        {
            var dials = mechanism.dials;
            if (dials.Length == 0) return null;
            int own = System.Array.IndexOf(RuneDial.Symbols, bot.Id) % dials.Length;
            if (own >= 0 && !dials[own].IsRight) return dials[own];
            for (int i = 0; i < dials.Length; i++)                         // sa dalle est juste : il aide celle d'un joueur humain
            {
                var owner = ChameleonCharacter.Find(RuneDial.Symbols[i % RuneDial.Symbols.Length]);
                if (!dials[i].IsRight && owner && owner.IsHuman) return dials[i];
            }
            return own >= 0 ? dials[own] : null;
        }

        /// <summary>Les bots (sauf Caléo) attendent sous l'abri, Caléon prêt à déployer son dôme.</summary>
        bool TeamSheltered()
        {
            var caleon = ChameleonCharacter.Find(CharacterId.Caleon);
            if (caleon && !caleon.IsHuman && !caleon.IsRespawning && !caleon.Power.IsReady) return false;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsHuman || c.IsRespawning || c.Id == CharacterId.Caleo) continue;
                Vector3 d = c.Feet - shelter.position;
                d.y = 0f;
                if (d.magnitude > ShelterRadius) return false;
            }
            return true;
        }

        /// <summary>Le gardien se réveille : Caléon déploie le dôme (pas avant : il durerait moins que l'attaque), les autres s'y serrent.</summary>
        BotOrder Shelter(ChameleonCharacter bot)
        {
            var caleon = ChameleonCharacter.Find(CharacterId.Caleon);
            bool threat = giant.State == StoneGiant.Mood.Awake || giant.State == StoneGiant.Mood.Waking && giant.EyesOpen > 0.5f;
            if (bot.Id == CharacterId.Caleon)
            {
                if (threat && !bot.Power.IsActive && bot.Power.IsReady) return BotOrder.Power(shelter.position, giant.HeadPosition, "déploie le dôme");
                return BotOrder.MoveTo(shelter.position, 0.4f, note: "attend le réveil du gardien");
            }
            if (!caleon || caleon.IsRespawning) return BotOrder.MoveTo(shelter.position + Formation(bot) * 0.8f, 0.4f, note: "s'abrite");
            return BotOrder.MoveTo(caleon.Feet + Escort(bot), EscortTolerance, direct: true, note: "sous le dôme de Caléon");
        }

        static Vector3 Escort(ChameleonCharacter bot)
        {
            switch (bot.Id)
            {
                case CharacterId.Caleo: return new Vector3(-0.6f, 0f, 0.8f);
                case CharacterId.Calea: return new Vector3(0.8f, 0f, 0.3f);
                default: return new Vector3(-0.3f, 0f, -0.9f);
            }
        }

        // ------------------------------------------------------------------ indications (télé)

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsOpen || !mechanism) return null;
            switch (Stage)
            {
                case GuardianMechanism.Stage.Hidden:
                    return c.Id == CharacterId.Calea ? "Caléa : ta Vigilance trouve ce qui est caché autour du gardien." : null;
                case GuardianMechanism.Stage.Found:
                    return c.Id == CharacterId.Caleane ? "Caléane : révèle les symboles du mécanisme." : null;
                case GuardianMechanism.Stage.Revealed:
                    return "Monte sur une dalle pour tourner son symbole : recopiez ceux du gardien, de 1 à 4 !";
                case GuardianMechanism.Stage.Unlocked:
                    return c.Id == CharacterId.Caleo ? "Caléo : pousse le bloc dans l'encoche avec ta Force !"
                        : c.Id == CharacterId.Caleon ? "Caléon : prépare ton dôme, le gardien va se réveiller !" : null;
                default:
                    return c.Id == CharacterId.Caleon ? "Caléon : ton dôme arrête les rochers du gardien !" : "Restez sous le dôme de Caléon !";
            }
        }
    }
}
