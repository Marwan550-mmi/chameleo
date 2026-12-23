using System.Linq;
using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier 2 — Les orgues de cristal : l'équipe tient les quatre dalles en même temps (<see cref="ChordLock"/>), le cristal qui ferme le
    /// couloir se fissure, et Caléo le brise.
    /// </summary>
    public class Palier2CristalBloquant : PuzzleZone, IPowerRelay
    {
        static readonly CharacterId[] Relay = { CharacterId.Caleo };
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => WallUp ? 0 : 1;

        public BreakableCrystal wall;
        public ChordLock chord;
        public Transform caleoStand, waitPoint;
        public override int StepsDone => chord && chord.Solved ? 1 : 0;

        protected override void OnForceComplete()
        {
            if (chord) chord.Open(false);
            if (wall && !wall.IsBroken) wall.gameObject.SetActive(false);
        }

        bool WallUp => wall && wall.gameObject.activeInHierarchy && !wall.IsBroken;

        protected override void Update()
        {
            base.Update();
            if (IsStarted && !IsComplete && !chord.Solved && Elapsed > CavePace.NeverStuck && chord.Held > 0) chord.Open(true);
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot) || !WallUp) return DefaultOrder(bot);
            if (!chord.Solved)
            {
                var plate = PlateFor(bot);
                return plate ? BotOrder.MoveTo(plate.transform.position, 0.3f, direct: Flat(plate.transform.position - bot.Feet) < 3f, note: "tient une dalle")
                             : BotOrder.Stay(waitPoint.position + Formation(bot), wall.transform.position, "attend l'accord");
            }
            return bot.Id == CharacterId.Caleo ? BotOrder.Power(caleoStand.position, wall.transform.position, "brise le cristal")
                                               : BotOrder.Stay(waitPoint.position + Formation(bot), wall.transform.position, "attend Caléo");
        }

        /// <summary>Les joueurs choisissent leur dalle ; les bots se partagent celles qui restent, toujours dans le même ordre.</summary>
        PressurePlate PlateFor(ChameleonCharacter bot)
        {
            var free = chord.plates.Where(p => !(p.IsPressed && p.Presser && p.Presser.IsHuman)).ToArray();
            int rank = ChameleonCharacter.All.Where(c => c && !c.IsHuman).OrderBy(c => c.Id).ToList().IndexOf(bot);
            return rank >= 0 && rank < free.Length ? free[rank] : null;
        }

        public override string HintFor(ChameleonCharacter c) => IsPastExit(c) || !WallUp ? null : "Tenez les quatre dalles ensemble, puis Caléo brise le cristal.";
        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
