using UnityEngine;

namespace Chameleo.SalleTemoin
{
    /// <summary>
    /// Palier « La porte aux symboles » : énigme qui combine deux pouvoirs. Caléane révèle l'ordre gravé sur la porte (trois symboles
    /// parmi quatre) ; une des plaques de cet ordre est prise dans une cage de cristal que Caléo brise par la Force. Puis quelqu'un
    /// marche sur les plaques dans l'ordre. Erreur : la porte gronde et tout recommence, sans dégât.
    /// Bots : Caléane révèle, Caléo brise la cage quand c'est le tour de cette plaque, un seul bot marche sur les plaques ;
    /// les autres attendent au centre, loin des plaques.
    /// </summary>
    public class SallePorteSymboles : PuzzleZone
    {
        public SymbolDoor door;
        public BreakableCrystal cage;
        [Tooltip("Où l'équipe attend, à l'écart des plaques")] public Transform waitSpot;
        [Tooltip("Où Caléane se place pour révéler l'ordre gravé sur la porte")] public Transform revealSpot;
        const float CageStand = 1.75f;

        int mistakesAtReveal, revealsSeen;

        bool CageBlocks => door && cage && !cage.IsBroken && door.NextSymbol == door.cagedPlate;

        /// <summary>Caléane révèle quand l'ordre n'a jamais été vu, ou quand on s'est trompé depuis la dernière révélation.</summary>
        public override bool WantsReveal => door && !door.IsOpen && !door.IsRevealed && (!door.KnowsSequence || door.Mistakes > mistakesAtReveal);

        protected override void Update()
        {
            base.Update();
            if (!door || door.RevealCount == revealsSeen) return;
            revealsSeen = door.RevealCount;
            mistakesAtReveal = door.Mistakes;
        }

        protected override void OnForceComplete()
        {
            if (cage && !cage.IsBroken) cage.gameObject.SetActive(false);
            if (door) door.ForceOpen();
        }

        /// <summary>Le bot qui marche sur les plaques : le plus proche de la prochaine plaque parmi les bots disponibles.</summary>
        ChameleonCharacter Presser(PressurePlate plate)
        {
            ChameleonCharacter best = null;
            float bestD = float.MaxValue;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsHuman || c.IsRespawning || c.State != CharacterState.Normal) continue;
                float d = Vector3.Distance(c.Feet, plate.transform.position);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (!door || door.IsOpen || IsPastExit(bot)) return DefaultOrder(bot);
            Vector3 centre = waitSpot ? waitSpot.position : transform.position;
            Vector3 wait = centre + Formation(bot) * 1.1f;
            Vector3 look = door.transform.position + Vector3.up;
            if (WantsReveal || !door.KnowsSequence)
            {
                if (bot.Id == CharacterId.Caleane && WantsReveal && revealSpot) return BotOrder.Power(revealSpot.position, look, "révèle l'ordre");
                return BotOrder.Stay(wait, look, "attend la révélation");
            }
            if (door.IsLocked) return BotOrder.Stay(wait, look, "la porte gronde");
            if (CageBlocks)
            {
                if (bot.Id != CharacterId.Caleo) return BotOrder.Stay(wait, look, "attend Caléo");
                Vector3 c = cage.transform.position;
                Vector3 side = centre - c;
                side.y = 0f;
                Vector3 stand = c + (side.sqrMagnitude > 0.01f ? side.normalized : Vector3.back) * CageStand;
                return BotOrder.Power(stand, c + Vector3.up * 0.8f, "brise la cage");
            }
            var plate = door.NextPlate;
            if (Presser(plate) != bot) return BotOrder.Stay(wait, look, "laisse faire");
            return BotOrder.MoveTo(plate.transform.position, 0.3f, direct: true, note: "plaque " + SymbolDoor.SymbolNames[door.NextSymbol]);
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (!door || door.IsOpen || IsPastExit(c)) return null;
            if (!door.KnowsSequence) return c.Id == CharacterId.Caleane ? "Révèle l'ordre gravé sur la porte." : "L'ordre des symboles est gravé sur la porte, invisible.";
            if (CageBlocks) return c.Id == CharacterId.Caleo ? "Brise la cage de cristal avec ta Force." : null;
            return null;
        }
    }
}
