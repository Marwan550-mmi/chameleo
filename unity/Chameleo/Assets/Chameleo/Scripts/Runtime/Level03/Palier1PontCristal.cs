using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier 1 — Le pont des deux rives. Trois gangues identiques : le prisme de Caléane montre celle qui abrite la dalle du pont,
    /// Caléo la brise. Le pont n'existe que tant qu'on tient une dalle : l'un reste pendant que les autres passent, puis un frère tient
    /// la dalle de l'autre rive pour que le dernier traverse à son tour. La bonne gangue change à chaque partie.
    /// </summary>
    public class Palier1PontCristal : PuzzleZone, IPowerRelay
    {
        static readonly CharacterId[] Relay_ = { CharacterId.Caleane, CharacterId.Caleo };
        public CharacterId[] RelaySteps => Relay_;
        public int RelayDone => IsComplete || Freed ? 2 : Found ? 1 : 0;

        const float StandBack = 1.95f, TryAlone = 45f, TryEvery = 9f;
        public Gangue[] gangues = new Gangue[0];
        public RevealHint hint;
        public HeldBridge bridge;
        public PressurePlate farPlate;
        public Transform bridgeStart, bridgeEnd;

        public Gangue Truth { get; private set; }
        /// <summary>Le prisme a montré la bonne gangue : elle garde une lueur violette pour toute l'équipe.</summary>
        public bool Found { get; private set; }
        /// <summary>La dalle est dégagée.</summary>
        public bool Freed => Truth && Truth.IsOpen;
        /// <summary>Dalle de la première rive : celle que cachait la bonne gangue.</summary>
        [System.NonSerialized] public PressurePlate nearPlate;

        void Start()
        {
            if (gangues.Length == 0) return;
            Truth = gangues[Random.Range(0, gangues.Length)];
            Truth.Holds = true;
            nearPlate = Truth.plate;
            bridge.plates = new[] { nearPlate, farPlate };
            if (hint) hint.transform.position = Truth.transform.position + Vector3.up;
            Truth.Opened += _ => { if (!IsComplete && IsStarted) Refine("Tenez la dalle : le pont apparaît !"); };
            if (IsComplete) Truth.Open(false);
        }

        protected override void Update()
        {
            base.Update();
            if (!Truth || Freed) return;
            if (!Found && hint && hint.RevealCount > 0)
            {
                Found = true;
                FxFactory.Burst(FxKind.Sparkle, Truth.transform.position + Vector3.up, hint.color, 1.6f);
            }
            // violet : Caléane l'a vue ; le battement orange appelle Caléo
            if (Found) Truth.Glow(Color.Lerp(hint.color * 0.45f, Level01.PowerColors.Orange * 0.8f, 0.5f + 0.5f * Mathf.Sin(Time.time * 4f)));
        }

        protected override void OnForceComplete()
        {
            if (Truth) Truth.Open(false);
            if (bridge) bridge.forcedOn = true;
        }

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

        /// <summary>Le bot qui tient la dalle du pont : Caléo de préférence (comme sur la fiche), sinon le dernier bot de ce côté.</summary>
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
            if (!Freed) return BeforeTheBridge(bot);
            bool keeper = bot == Keeper();
            if (keeper && CountBefore() > 1) return BotOrder.Stay(nearPlate.transform.position, bridgeEnd.position, "tient la dalle du pont");
            bool mayCross = keeper ? farPlate.IsPressed && !SomeoneOnBridge() : bridge.IsActive;
            if (mayCross) return BotOrder.MoveTo(Across, 0.5f, direct: Flat(bot.Feet - bridgeStart.position) < 1.2f, note: "passe sur le pont");
            if (keeper) return BotOrder.Stay(nearPlate.transform.position, bridgeEnd.position, "attend qu'on tienne la dalle relais");
            return BotOrder.Stay(bridgeStart.position - Vector3.forward * 2f + Formation(bot), bridgeEnd.position, "attend le pont de cristal");
        }

        /// <summary>La dalle est encore cachée : Caléo brise la gangue que le prisme a montrée ; sans prisme, il finit par les essayer une à une.</summary>
        BotOrder BeforeTheBridge(ChameleonCharacter bot)
        {
            Vector3 wait = bridgeStart.position - Vector3.forward * 7.6f + Formation(bot);
            if (bot.Id != CharacterId.Caleo) return BotOrder.Stay(wait, bridgeEnd.position, Found ? "attend la Force de Caléo" : "cherche la dalle du pont");
            Gangue target = Found ? Truth : null;
            if (!target && Elapsed > TryAlone)
            {
                target = gangues[(int)((Elapsed - TryAlone) / TryEvery) % gangues.Length];
                if (target.IsOpen) target = null;
            }
            if (!target) return BotOrder.Stay(wait, bridgeEnd.position, "attend le prisme de Caléane");
            Vector3 at = target.transform.position;
            return BotOrder.Power(at - Vector3.forward * StandBack, at, "brise la gangue");
        }

        public override bool WantsReveal => !Found && !Freed && CavePace.BotsMaySolve;

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (bridge.IsActive) return After(c) && CountBefore() > 0 ? "Tiens la dalle de cette rive pour que le dernier puisse passer." : "Le pont tient tant qu'une dalle est tenue : traversez !";
            if (Freed) return "Le pont apparaît tant que quelqu'un reste sur la dalle.";
            if (Found) return c.Id == CharacterId.Caleo ? "Caléo : brise la gangue qui luit !" : "La dalle est sous la gangue qui luit : à Caléo !";
            return c.Id == CharacterId.Caleane ? "Caléane : ton prisme voit à travers la roche." : "L'une des trois roches cache la dalle du pont : Caléane peut la voir.";
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
