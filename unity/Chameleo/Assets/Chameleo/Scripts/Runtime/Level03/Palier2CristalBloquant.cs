using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier 2 — Le cristal bloquant : un amas de cristal ferme le couloir. Il joue une suite de couleurs : chaque frère répond sur
    /// sa dalle, dans l'ordre (<see cref="ColorLock"/>) ; le cristal se fissure, et Caléo le brise (Force, au contact).
    /// </summary>
    public class Palier2CristalBloquant : PuzzleZone, IPowerRelay
    {
        static readonly CharacterId[] Relay = { CharacterId.Caleo };
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => WallUp ? 0 : 1;

        const float PadsBeforeWall = 3.6f, WaitBehind = 1.5f;
        public BreakableCrystal wall;
        public Transform caleoStand, waitPoint;
        public ColorLock Lock { get; private set; }
        [Tooltip("Orgues de cristal, dans l'ordre des caméléons")] public Transform[] organs = new Transform[0];
        public Mesh slab;
        public override int StepsDone => Lock ? Lock.Step + (Lock.Chord ? 1 : 0) : 0;

        Vector3 Forward => exitLine ? exitLine.forward : Vector3.forward;

        void Start()
        {
            if (!wall || !caleoStand) return;
            Lock = ColorLock.Build(this, wall, caleoStand.position - Forward * (PadsBeforeWall - 0.75f), Forward, organs, slab);
            if (IsComplete) Lock.Open();
        }

        protected override void OnForceComplete()
        {
            if (Lock) Lock.Open();
            if (wall && !wall.IsBroken) wall.gameObject.SetActive(false);
        }

        bool WallUp => wall && wall.gameObject.activeInHierarchy && !wall.IsBroken;

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot) || !WallUp) return DefaultOrder(bot);
            if (Lock && !Lock.Solved)
            {
                Vector3 pad = Lock.PadOf(bot.Id);
                if (Lock.Chord) return BotOrder.MoveTo(pad, 0.3f, direct: true, note: "tient l'accord");
                return Lock.IsTurnOf(bot.Id) ? BotOrder.MoveTo(pad, 0.3f, direct: true, note: "répond au cristal")
                                             : BotOrder.Stay(pad - Forward * WaitBehind, wall.transform.position, "écoute le cristal");
            }
            return bot.Id == CharacterId.Caleo ? BotOrder.Power(caleoStand.position, wall.transform.position, "brise le cristal")
                                               : BotOrder.Stay(waitPoint.position - Forward * 1.5f + Formation(bot), wall.transform.position, "attend Caléo");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c) || !WallUp) return null;
            if (Lock && Lock.Chord && !Lock.Solved) return "L'accord ! Tous sur vos dalles, en même temps.";
            if (Lock && !Lock.Solved) return "Écoutez les orgues, puis chacun sa dalle, dans le même ordre.";
            return c.Id == CharacterId.Caleo ? "Le cristal est fissuré : brise-le, Caléo !" : "Le cristal est fissuré : à Caléo !";
        }
    }
}
