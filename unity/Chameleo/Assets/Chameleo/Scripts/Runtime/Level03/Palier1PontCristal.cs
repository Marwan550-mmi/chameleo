using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>Palier 1 — Le pont de cristal : un seul des quatre cristaux (le violet, que Caléane peut révéler) fait apparaître le pont
    /// tant qu'on le tient. Un caméléon le tient pendant que les autres passent ; de l'autre côté, un frère tient le cristal relais
    /// pour que le dernier traverse à son tour.</summary>
    public class Palier1PontCristal : PuzzleZone, IPowerRelay
    {
        static readonly CharacterId[] Relay_ = { CharacterId.Caleane };
        RevealHint hint;
        public CharacterId[] RelaySteps => Relay_;
        /// <summary>Le prisme a montré le bon cristal, ou l'équipe l'a trouvé seule.</summary>
        public int RelayDone => found ? 1 : 0;
        bool found;

        protected override void Update()
        {
            base.Update();
            if (found) return;
            if (!hint) hint = GetComponentInChildren<RevealHint>();
            found = IsComplete || bridge && bridge.IsActive || hint && hint.RevealCount > 0;
        }

        public HeldBridge bridge;
        public PressurePlate nearPlate, farPlate;
        public PressurePlate[] decoys = new PressurePlate[0];
        public Transform bridgeStart, bridgeEnd;

        void Start()
        {
            foreach (var d in decoys)
                if (d) d.Pressed += c => CaleaGuide.Say("cristal-eteint:" + d.name, GameText.WrongCrystal, GuideKind.Tip, c, 15f);
        }

        protected override void OnForceComplete() { if (bridge) bridge.forcedOn = true; }

        bool Before(ChameleonCharacter c) => c.Feet.z < bridgeStart.position.z + 0.3f;
        bool After(ChameleonCharacter c) => c.Feet.z > bridgeEnd.position.z - 0.3f;
        bool OnBridge(ChameleonCharacter c) => !Before(c) && !After(c);
        Vector3 Across => bridgeEnd.position + Vector3.forward * 1.6f;
        /// <summary>Où patientent ceux qui sont passés : à côté de la sortie du pont, jamais plus loin que le cristal relais. Plus loin, ils
        /// tiraient l'image vers l'avant et le bord arrêtait le porteur du relais avant sa plaque : le dernier restait seul derrière.</summary>
        Vector3 Beside => Across + Vector3.left * 1.8f;

        /// <summary>Un caméléon tient un cristal de chaque côté du gouffre : la caméra recule un peu plus, le temps de l'épreuve.</summary>
        const float BothBanksBonus = 4f;
        public override float CoopSpreadBonus => IsStarted && !IsComplete ? coopSpreadBonus + BothBanksBonus : coopSpreadBonus;

        /// <summary>Le bot qui tient le cristal violet : Caléo de préférence (comme sur la fiche), sinon le dernier bot de ce côté.</summary>
        ChameleonCharacter Keeper()
        {
            ChameleonCharacter best = null;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsHuman || c.IsRespawning || !Before(c)) continue;
                if (c.Id == CharacterId.Caleo) return c;
                if (best == null || (int)c.Id > (int)best.Id) best = c;
            }
            return best;
        }

        /// <summary>Le bot qui tient le cristal relais : Caléon de préférence, sinon le premier bot arrivé de l'autre côté.</summary>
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
                return bot == Relay() ? BotOrder.Stay(farPlate.transform.position, bridgeStart.position, "tient le cristal relais")
                                      : BotOrder.Stay(Beside + Formation(bot) * 0.4f, bridgeStart.position, "attend les autres");
            }
            bool keeper = bot == Keeper();
            if (keeper && CountBefore() > 1) return BotOrder.Stay(nearPlate.transform.position, bridgeEnd.position, "tient le cristal violet");
            bool mayCross = keeper ? farPlate.IsPressed && !SomeoneOnBridge() : bridge.IsActive;
            if (mayCross) return BotOrder.MoveTo(Across, 0.5f, direct: Flat(bot.Feet - bridgeStart.position) < 1.2f, note: "passe sur le pont");
            if (keeper) return BotOrder.Stay(nearPlate.transform.position, bridgeEnd.position, "attend qu'on tienne le cristal relais");
            return BotOrder.Stay(bridgeStart.position - Vector3.forward * 2f + Formation(bot), bridgeEnd.position, "attend le pont de cristal");
        }

        public override bool WantsReveal => !bridge.IsActive && Elapsed > 8f;

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (bridge.IsActive) return After(c) && CountBefore() > 0 ? "Tiens le cristal relais pour que le dernier puisse passer." : "Le pont tient tant qu'un cristal est tenu : traversez !";
            return c.Id == CharacterId.Caleane ? "Révéler montre quel cristal fait apparaître le pont." : "Un seul cristal fait apparaître le pont. Montez dessus et restez-y.";
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
