using UnityEngine;

namespace Chameleo.Level04
{
    /// <summary>Palier 1 — Les feuilles du vide : une seule feuille verte (solide) par rangée, les fanées cèdent (Caléane révèle la
    /// verte, Caléa signale les fanées), puis Caléo abaisse la branche flexible à la langue.</summary>
    public class Palier1Feuilles : PuzzleZone, IPowerRelay
    {
        static readonly CharacterId[] Relay = { CharacterId.Caleane };
        RevealHint[] hints;
        public CharacterId[] RelaySteps => Relay;
        /// <summary>La feuille verte révélée, ou trouvée sans aide.</summary>
        public int RelayDone
        {
            get
            {
                hints ??= GetComponentsInChildren<RevealHint>(true);
                foreach (var h in hints) if (h && h.RevealCount > 0) return 1;
                foreach (var c in ChameleonCharacter.All) if (LeafIndex(c) >= 0) return 1;
                return branch && branch.IsLowered ? 1 : 0;
            }
        }

        public Transform[] solidLeaves = new Transform[0];
        public Transform startTakeoff, branchTop;
        public BendableBranch branch;

        protected override void OnForceComplete() { if (branch) branch.ForceLower(); }

        /// <summary>Les feuilles qui tiennent sont d'un vert franc (les fanées se teintent elles-mêmes, voir <see cref="FragileLeaf"/>).</summary>
        void Awake()
        {
            title = GameText.Map4LeavesTitle;
            foreach (var leaf in solidLeaves) if (leaf) FragileLeaf.Paint(leaf.GetComponent<Renderer>(), FragileLeaf.Healthy);
            foreach (var d in GetComponentsInChildren<DangerMarker>(true)) if (d.label == "Feuille fragile") d.label = "Feuille fanée";
        }

        int LeafIndex(ChameleonCharacter c)
        {
            for (int i = solidLeaves.Length - 1; i >= 0; i--)
            {
                Vector3 d = c.Feet - solidLeaves[i].position;
                if (Mathf.Abs(d.x) < 1.5f && Mathf.Abs(d.z) < 1.9f && d.y > -0.6f && d.y < 1f) return i;
            }
            return -1;
        }

        int Count(int leaf)
        {
            int n = 0;
            foreach (var c in ChameleonCharacter.All) if (LeafIndex(c) == leaf) n++;
            return n;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot)) return DefaultOrder(bot);
            if (!bot.Motor.IsGrounded) return BotOrder.Idle();
            int i = LeafIndex(bot), last = solidLeaves.Length - 1;
            if (i < 0 && bot.Feet.z > solidLeaves[last].position.z + 1f)      // déjà sur la branche abaissée : on continue vers l'arbre suivant
                return BotOrder.MoveTo(branchTop.position + Formation(bot) * 0.4f, 0.7f, direct: true, note: "monte sur la branche");
            if (i == last)
            {
                if (branch.IsLowered) return BotOrder.MoveTo(branchTop.position + Formation(bot) * 0.4f, 0.7f, direct: true, note: "monte sur la branche");
                if (bot.Id == CharacterId.Caleo) return BotOrder.Tongue(solidLeaves[i].position, branch, "abaisse la branche");
                return BotOrder.Stay(solidLeaves[i].position + Formation(bot) * 0.35f, branch.AttachPoint, "attend la branche");
            }
            if (i < 0 && Vector3.Distance(bot.Feet, startTakeoff.position) > 2.5f) return BotOrder.MoveTo(startTakeoff.position, 0.4f, note: "vers les feuilles");
            int next = i + 1;
            if (next < last && Count(next) >= 2) return BotOrder.Idle("attend une place sur la feuille");
            Vector3 from = i < 0 ? startTakeoff.position : solidLeaves[i].position;
            Vector3 dir = solidLeaves[next].position - from;
            dir.y = 0f;
            dir.Normalize();
            // feuilles en quinconce à 4,8 m entre centres : élan près du bord, réception avant le centre (saut de ~2,3 m ≤ 3 m)
            Vector3 landing = solidLeaves[next].position - dir * 0.9f + Vector3.up * 0.1f;
            Vector3 takeoff = i < 0 ? startTakeoff.position : from + dir * 1.6f;
            return BotOrder.Jump(takeoff, landing, $"saute sur la feuille {next + 1}");
        }

        public override bool WantsReveal
        {
            get { foreach (var c in ChameleonCharacter.All) if (c.IsHuman && !IsPastExit(c)) return true; return false; }
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (LeafIndex(c) == solidLeaves.Length - 1 && !branch.IsLowered)
                return c.Id == CharacterId.Caleo ? "Caléo : lance ta langue au bout de la branche pour l'abaisser !" : "Seul Caléo est assez fort pour abaisser la branche.";
            return c.Id == CharacterId.Caleane ? "Révéler montre la feuille verte qui tient." : "Seules les feuilles vertes tiennent : les fanées cèdent.";
        }
    }
}
