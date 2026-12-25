using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier 1 — Le pont des deux rives : le pont de cristal n'existe que tant que quelqu'un reste sur une dalle. L'un tient la première
    /// pendant que les autres passent, puis un frère tient celle de l'autre rive pour que le dernier traverse à son tour.
    /// </summary>
    public class Palier1PontCristal : PuzzleZone
    {
        public HeldBridge bridge;
        [Tooltip("Dalle de la première rive, puis celle de l'autre")] public PressurePlate nearPlate, farPlate;
        public Transform bridgeStart, bridgeEnd;

        protected override void OnForceComplete() { if (bridge) bridge.forcedOn = true; }

        bool Before(ChameleonCharacter c) => c.Feet.z < bridgeStart.position.z + 0.3f;
        bool After(ChameleonCharacter c) => c.Feet.z > bridgeEnd.position.z - 0.3f;
        bool OnBridge(ChameleonCharacter c) => !Before(c) && !After(c);
        Vector3 Across => bridgeEnd.position + Vector3.forward * 1.6f;
        /// <summary>Où patientent ceux qui sont passés : à côté de la sortie du pont, jamais plus loin que le cristal relais. Plus loin, ils
        /// tiraient l'image vers l'avant et le bord arrêtait le porteur du relais avant sa plaque : le dernier restait seul derrière.</summary>
        Vector3 Beside => Across + Vector3.left * 1.8f;

        /// <summary>Un caméléon tient un cristal de chaque côté du gouffre : la caméra recule un peu plus, le temps de l'épreuve.</summary>
        const float BothBanksBonus = 8f;
        public override float CoopSpreadBonus => IsStarted && !IsComplete ? coopSpreadBonus + BothBanksBonus : coopSpreadBonus;

        /// <summary>Un joueur tient la première dalle : les bots passent tous, ils ne l'attendent pas et ne la tiennent pas avec lui.</summary>
        public override bool HoldsForTheOthers(ChameleonCharacter c) => c.IsHuman && Before(c) && nearPlate.IsOnPlate(c);

        /// <summary>Le bot qui tient la dalle du pont : Caléo de préférence (comme sur la fiche), sinon le dernier bot de ce côté ; personne si un joueur la tient.</summary>
        ChameleonCharacter Keeper()
        {
            foreach (var c in ChameleonCharacter.All) if (HoldsForTheOthers(c)) return null;
            ChameleonCharacter best = null;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsHuman || c.IsRespawning || !Before(c)) continue;
                if (c.Id == CharacterId.Caleo) return c;
                if (best == null || (int)c.Id > (int)best.Id) best = c;
            }
            return best;
        }

        /// <summary>Le bot qui tient la dalle relais : Caléon de préférence, sinon le premier bot arrivé de l'autre côté.</summary>
        ChameleonCharacter Relay()
        {
            ChameleonCharacter best = null;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsHuman || !After(c)) continue;
                if (c.Id == CharacterId.Caleon) return c;
                if (best == null || (int)c.Id < (int)best.Id) best = c;
            }
            return best;
        }

        int CountBefore()
        {
            int n = 0;
            foreach (var c in ChameleonCharacter.All) if (Before(c)) n++;
            return n;
        }

        bool SomeoneOnBridge()
        {
            foreach (var c in ChameleonCharacter.All) if (OnBridge(c)) return true;
            return false;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (OnBridge(bot)) return BotOrder.MoveTo(Across, 0.5f, direct: true, note: "traverse le pont de cristal");
            if (After(bot))
            {
                if (CountBefore() == 0 && !SomeoneOnBridge()) return DefaultOrder(bot);
                return bot == Relay() ? BotOrder.Stay(farPlate.transform.position, bridgeStart.position, "tient la dalle relais")
                                      : BotOrder.Stay(Beside + Formation(bot) * 0.4f, bridgeStart.position, "attend les autres");
            }
            bool keeper = bot == Keeper();
            if (keeper && CountBefore() > 1) return BotOrder.Stay(nearPlate.transform.position, bridgeEnd.position, "tient la dalle du pont");
            bool mayCross = keeper ? farPlate.IsPressed && !SomeoneOnBridge() : bridge.IsActive;
            if (mayCross) return BotOrder.MoveTo(Across, 0.5f, direct: Flat(bot.Feet - bridgeStart.position) < 1.2f, note: "passe sur le pont");
            if (keeper) return BotOrder.Stay(nearPlate.transform.position, bridgeEnd.position, "attend qu'on tienne la dalle relais");
            return BotOrder.Stay(bridgeStart.position - Vector3.forward * 2f + Formation(bot), bridgeEnd.position, "attend le pont de cristal");
        }

        public override string HintFor(ChameleonCharacter c) => IsPastExit(c) ? null : "Le pont tient tant que quelqu'un reste sur une dalle.";

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
