using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Palier 7 de la grande forêt — Le réveil du gardien. Une petite salle devant le pont ; un géant de pierre endormi en ferme le
    /// passage. Depuis le 18/12/2026 (audit UX du niveau 1), c'est un jeu de mémoire (<see cref="GuardianMemory"/>) : à l'arrivée,
    /// le géant remue et montre une suite de signes de pouvoirs ; l'équipe la refait en marchant sur les quatre pierres, en trois
    /// manches très courtes. Réussi, il se réveille apaisé, s'écarte et salue. L'ancienne énigme (Vigilance, Révélation, dalles,
    /// bloc, dôme) reste dans le code, derrière <see cref="GuardianMechanism.memoryGame"/>.
    /// Ce qui a changé pour le joueur : plus de frise de pouvoirs ni de repère au sol ici (leurs ronds colorés se mêlaient aux
    /// pierres, et les icônes de pouvoirs y voulaient dire deux choses) ; une seule consigne courte ; tout le reste se voit.
    /// </summary>
    public class Palier5Gardien : PuzzleZone
    {
        /// <summary>Rochers arrêtés par le dôme pour apaiser le gardien (ancienne version).</summary>
        public const int CalmAfter = 2;
        const float OffStone = 1.4f, ApproachRange = 1.6f;

        public StoneGiant giant;
        public StoneGuardian guardian;
        public GuardianMechanism mechanism;
        [Tooltip("Places de l'ancienne énigme (gardées pour la scène)")]
        public Transform scoutStand, revealStand, pushStand, shelter;

        bool announced;

        public bool IsOpen => !giant || giant.PassageOpen;
        public GuardianMemory Memory => mechanism ? mechanism.Memory : null;
        public override int StepsDone => Memory ? Memory.Round : 0;

        void Start()
        {
            // les repères au sol de ce palier montraient les pouvoirs de l'ancienne énigme, au milieu des pierres
            foreach (var sign in FindObjectsByType<PowerFloorSign>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (sign.zone == this) sign.gameObject.SetActive(false);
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
            var memory = Memory;
            if (memory && memory.State == GuardianMemory.Phase.Waiting) memory.Begin();
            if (memory && memory.IsSolved && !announced)
            {
                announced = true;
                Refine(GameText.StepGuardianCalm);
            }
            if (IsOpen) FinishWhenAllOut();
        }

        // ------------------------------------------------------------------ bots

        /// <summary>
        /// Avec un joueur humain, les bots regardent depuis le bord de leur pierre (côté caméra) : ils ne jouent pas à sa place.
        /// Sans humain (démo, tests), chaque bot marche sur la pierre de sa couleur quand vient son signe, puis en redescend.
        /// </summary>
        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            var memory = Memory;
            if (IsOpen || IsPastExit(bot) || !memory || !giant) return DefaultOrder(bot);
            Vector3 look = giant.HeadPosition;
            var own = StoneOf(bot);
            // un joueur humain joue : les bots restent en retrait, avant la rangée de pierres (vu en test : en rejoignant le bord de
            // leur pierre, ils marchaient sur celles des autres et les faisaient briller)
            if (!own || GuardianMemory.HumansPlay)
                return own && own.Contains(bot, 0.3f) ? BotOrder.MoveTo(Home(bot), 0.4f, note: "laisse les pierres au joueur")
                                                      : BotOrder.Stay(Home(bot), look, "regarde le gardien");
            Vector3 center = own.transform.position, off = center + Vector3.right * OffStone;
            bool myTurn = !GuardianMemory.HumansPlay && memory.NextStone == own;
            if (own.Contains(bot, 0.3f) && !myTurn) return BotOrder.MoveTo(off, 0.3f, direct: true, note: "descend de la pierre");
            if (!myTurn) return BotOrder.Stay(off, look, "retient les signes du gardien");
            Vector3 d = bot.Feet - center;
            d.y = 0f;
            // on rejoint d'abord le bord côté caméra : en longeant la rangée, on marcherait sur les pierres des autres
            if (d.magnitude > ApproachRange) return BotOrder.MoveTo(off, 0.35f, note: "rejoint sa pierre");
            return BotOrder.MoveTo(center, 0.25f, direct: true, note: "marche sur sa pierre");
        }

        RuneDial StoneOf(ChameleonCharacter bot)
        {
            var stones = mechanism ? mechanism.dials : null;
            if (stones == null || stones.Length == 0) return null;
            int i = System.Array.IndexOf(RuneDial.Symbols, bot.Id);
            return i >= 0 && i < stones.Length ? stones[i] : null;
        }

        Vector3 Home(ChameleonCharacter bot)
        {
            Vector3 home = checkpoint ? checkpoint.transform.position : transform.position;
            var memory = Memory;
            Vector3 back = Vector3.zero;
            if (memory && memory.stones.Length > 0 && memory.stones[0])
            {
                Vector3 sum = Vector3.zero;
                foreach (var st in memory.stones) if (st) sum += st.transform.position;
                back = home - sum / memory.stones.Length;
                back.y = 0f;
                back = back.sqrMagnitude > 0.01f ? back.normalized : Vector3.zero;
            }
            return home + back * 0.8f + Formation(bot) * 0.5f;
        }

        // ------------------------------------------------------------------ indications (télé) : une seule, courte, au bon moment

        /// <summary>Demandé par Radouan (01/01/2027) : on sait quoi faire en arrivant devant le gardien, et la consigne reste le temps de jouer.</summary>
        public override string ArrivalHint => !IsOpen && Memory && !Memory.IsSolved && GuardianMemory.HumansPlay ? ObjectiveTracker.Text.instruction : null;

        public override string HintFor(ChameleonCharacter c)
        {
            var memory = Memory;
            if (IsOpen || !memory) return null;
            return memory.State == GuardianMemory.Phase.Listening && memory.Round == 0 && memory.Progress == 0
                ? "À toi : marche sur les pierres dans l'ordre du gardien !" : null;
        }
    }
}
