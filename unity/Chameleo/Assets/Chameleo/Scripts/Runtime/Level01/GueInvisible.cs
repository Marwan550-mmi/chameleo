using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Épreuve « Le gué invisible » (map 1, entre la clairière de l'esprit et les trois leviers) : la passerelle du ruisseau s'est
    /// effondrée. Un gué de pierres enchantées dort au fond de la gorge. Le prisme de Caléane les fait surgir, rangée après rangée,
    /// pour quelques secondes ; certaines sont fragiles et s'effondrent sous le poids : la Vigilance de Caléa les montre. L'équipe
    /// s'entraide : Caléane rallume le gué quand il faiblit (même depuis une pierre), Caléa guide les pas, les autres passent un par un.
    /// Bots : Caléane révèle, Caléa sonde, puis chacun suit un chemin de pierres non fragiles connues (file indienne) ; Caléane passe
    /// en dernier et relance le prisme si les pierres vont replonger.
    /// </summary>
    public class GueInvisible : PuzzleZone, IRevealable, IPowerRelay
    {
        public const int ExitStep = -3, NoPath = -1, BankStep = -4;
        const float ScoutPatience = 10f, MinTimeToStep = 3f, ClaimReach = 2.2f, ClaimHold = 0.6f, BankMargin = 0.05f;

        [Tooltip("Pierres rangée par rangée depuis la rive de départ, de gauche à droite")] public FordStone[] stones = new FordStone[0];
        public int columns = 3;
        [Tooltip("Bord de la rive de départ")] public Transform startEdge;
        [Tooltip("Place de Caléane pour révéler le gué")] public Transform revealStand;
        public float hold = 20f, rowStagger = 0.3f, columnStagger = 0.08f;

        int stepShown;
        float firstRevealAt = -1f;
        readonly Dictionary<int, (ChameleonCharacter bot, float at)> claims = new Dictionary<int, (ChameleonCharacter, float)>();

        public int RevealCount { get; private set; }
        int Rows => columns > 0 ? stones.Length / columns : 0;
        Vector3 Forward => exitLine ? exitLine.forward : Vector3.forward;
        Vector3 Edge => startEdge ? startEdge.position : transform.position;

        // relais : Caléane fait surgir le gué, Caléa repère les pierres fragiles
        static readonly CharacterId[] Relay = { CharacterId.Caleane, CharacterId.Calea };
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => RevealCount == 0 ? 0 : Scouted ? 2 : 1;

        /// <summary>Au moins une pierre fragile est connue (montrée par Caléa ou déjà effondrée).</summary>
        public bool Scouted
        {
            get
            {
                foreach (var s in stones) if (s && s.fragile && s.Known) return true;
                return false;
            }
        }

        /// <summary>Le gué est là (au moins une pierre surgie et encore solide pour un moment).</summary>
        public bool FordStanding
        {
            get
            {
                foreach (var s in stones) if (s && s.TimeLeft > MinTimeToStep) return true;
                return false;
            }
        }

        void OnEnable() => Registry<IRevealable>.Add(this);
        void OnDisable() => Registry<IRevealable>.Remove(this);

        // ------------------------------------------------------------------ prisme de Caléane

        public Vector3 RevealPosition
        {
            get
            {
                if (stones.Length == 0) return transform.position + Vector3.up;
                var a = stones[0] ? stones[0].transform.position : transform.position;
                var b = stones[stones.Length - 1] ? stones[stones.Length - 1].transform.position : a;
                return (a + b) * 0.5f + Vector3.up * 0.8f;
            }
        }

        /// <summary>Utile tant que des pierres dorment ou vont bientôt replonger, et que tout le monde n'a pas traversé.</summary>
        public bool IsRevealRelevant
        {
            get
            {
                if (!isActiveAndEnabled || IsComplete) return false;
                foreach (var s in stones) if (s && !(s.fragile && s.Known) && (s.IsHidden || s.TimeLeft < MinTimeToStep)) return true;
                return false;
            }
        }

        public int RevealPriority => 3;
        /// <summary>Rien n'est visible au départ : c'est le seul moment de la map où le décor ne peut pas dire qui est attendu.</summary>
        public override DemoBeat? Demo => IsStarted && RevealCount == 0 && stones.Length > 0 && stones[0]
            ? new DemoBeat(CharacterId.Caleane, revealStand ? revealStand.position : Edge - Forward * 0.6f, stones[0].transform.position) : (DemoBeat?)null;

        /// <summary>Les pierres surgissent rangée après rangée depuis la rive de Caléane (aucune n'est désignée comme la bonne).</summary>
        public void Reveal(float duration, ChameleonCharacter by)
        {
            RevealCount++;
            if (firstRevealAt < 0f) firstRevealAt = Time.time;
            for (int i = 0; i < stones.Length; i++)
            {
                if (!stones[i]) continue;
                int r = columns > 0 ? i / columns : 0, c = columns > 0 ? i % columns : 0;
                stones[i].Show(0.35f + r * rowStagger + c * columnStagger, hold);
            }
            FxFactory.Pulse(RevealPosition - Vector3.up * 0.8f, 3.5f, by ? by.Definition.color : new Color(0.66f, 0.38f, 0.98f));
        }

        // ------------------------------------------------------------------ déroulé

        protected override void OnForceComplete()
        {
            foreach (var s in stones) if (s && !s.fragile) s.ShowNow(hold);
        }

        protected override void Update()
        {
            if (!IsStarted || IsComplete) return;
            int step = Scouted ? 2 : RevealCount > 0 ? 1 : 0;
            if (step > stepShown)
            {
                stepShown = step;
                Refine(step == 1 ? GameText.StepFordShown : GameText.StepFordScouted);
            }
            FinishWhenAllOut();
        }

        public override bool WantsReveal => !IsComplete && !FordStanding;
        public override bool WaitingOnUnsafeGroundExpected => true;

        // ------------------------------------------------------------------ bots

        static bool Walkable(FordStone s) => s && s.IsSolid && !s.IsCracking && !(s.fragile && s.Known) && s.TimeLeft > 1.2f;

        int StoneUnder(ChameleonCharacter c)
        {
            for (int i = 0; i < stones.Length; i++) if (stones[i] && stones[i].IsOn(c)) return i;
            return -1;
        }

        int StoneNear(ChameleonCharacter c)
        {
            int best = -1;
            float bestD = 1.2f;
            for (int i = 0; i < stones.Length; i++)
            {
                if (!stones[i] || !stones[i].IsSolid) continue;
                float d = Flat(stones[i].transform.position - c.Feet);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        bool OnFord(ChameleonCharacter c) => Vector3.Dot(c.Feet - Edge, Forward) > 0.3f;

        /// <summary>Au-delà de la dernière rangée : le gué est franchi.</summary>
        bool Crossed(ChameleonCharacter c)
        {
            var last = stones.Length > 0 ? stones[stones.Length - 1] : null;
            if (!last) return false;
            return Vector3.Dot(c.Feet - last.transform.position, Forward) > last.size.y * 0.5f + 0.1f;
        }

        IEnumerable<int> Neighbours(int i)
        {
            int r = i / columns, c = i % columns;
            if (r + 1 < Rows) yield return i + columns;
            if (c > 0) yield return i - 1;
            if (c + 1 < columns) yield return i + 1;
            if (r > 0) yield return i - columns;
        }

        /// <summary>
        /// Prochaine pierre d'un chemin sûr connu jusqu'à la dernière rangée (largeur d'abord) ; ExitStep si on y est ; BankStep s'il
        /// faut d'abord revenir sur la rive (pierre de la première rangée sans issue, une fois les pierres fragiles connues). La rive
        /// est un nœud de plus, relié aux pierres de la première rangée.
        /// </summary>
        public int NextStep(int from)
        {
            int bank = stones.Length;
            var prev = new int[stones.Length + 1];
            for (int i = 0; i < prev.Length; i++) prev[i] = -2;
            int start = from >= 0 ? from : bank;
            var queue = new Queue<int>();
            prev[start] = -1;
            queue.Enqueue(start);
            int goal = -1;
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                if (i != bank && i / columns == Rows - 1) { goal = i; break; }
                foreach (int j in Links(i, bank)) if (prev[j] == -2 && (j == bank || Walkable(stones[j]))) { prev[j] = i; queue.Enqueue(j); }
            }
            if (goal < 0) return NoPath;
            if (goal == start) return ExitStep;
            int step = goal;
            while (prev[step] >= 0 && prev[step] != start) step = prev[step];
            return step == bank ? BankStep : step;
        }

        IEnumerable<int> Links(int i, int bank)
        {
            if (i == bank)
            {
                for (int c = 0; c < columns && c < stones.Length; c++) yield return c;
                yield break;
            }
            foreach (int j in Neighbours(i)) yield return j;
            if (i / columns == 0) yield return bank;
        }

        /// <summary>Sur la rive, juste derrière une pierre de la première rangée : on y monte tout droit, sans frôler ses voisines.</summary>
        Vector3 Approach(int stone)
        {
            var s = stones[stone];
            return s.transform.position - Forward * (s.size.y * 0.5f + 0.75f);
        }

        float Lateral(ChameleonCharacter bot, int stone)
        {
            var right = Vector3.Cross(Vector3.up, Forward);
            return Mathf.Abs(Vector3.Dot(bot.Feet - stones[stone].transform.position, right));
        }

        bool OthersAcross(ChameleonCharacter self)
        {
            foreach (var c in ChameleonCharacter.All)
                if (c != self && !c.IsRespawning && !Crossed(c) && !IsPastExit(c) && StoneUnder(c) < 0) return false;
            return true;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot)) return DefaultOrder(bot);
            Vector3 look = RevealPosition;
            if (Crossed(bot)) return Leave(bot);
            int here = StoneUnder(bot);
            if (here < 0 && OnFord(bot)) here = StoneNear(bot);
            bool caleane = bot.Id == CharacterId.Caleane;
            if (caleane && bot.Power.IsReady && IsRevealRelevant && (here >= 0 || !FordStanding))
                return BotOrder.Power(here >= 0 ? stones[here].transform.position : RevealStand(bot), look, "fait surgir le gué");
            if (here < 0)
            {
                if (!FordStanding) return BotOrder.Wait(Wait(bot), look, "attend le prisme de Caléane");
                if (!Scouted && Time.time - firstRevealAt < ScoutPatience)
                {
                    if (bot.Id == CharacterId.Calea && bot.Power.IsReady) return BotOrder.Power(Edge, look, "sonde les pierres");
                    return BotOrder.Wait(Wait(bot), look, "attend la Vigilance de Caléa");
                }
                if (caleane && !OthersAcross(bot)) return BotOrder.Stay(Wait(bot), look, "passera en dernier");
            }
            int next = NextStep(here);
            if (next == ExitStep) return Leave(bot);
            // pierre sans issue (ses voisines sont fragiles) : on redescend tout droit sur la rive, puis on reprend le bon chemin
            if (next == BankStep) return BotOrder.MoveTo(Approach(here), 0.3f, direct: true, note: "revient sur la rive");
            if (next == NoPath)
                return here >= 0 ? BotOrder.MoveTo(stones[here].transform.position, 0.25f, direct: true, note: "attend une pierre sûre")
                                 : BotOrder.Stay(Wait(bot), look, "attend une pierre sûre");
            if (!Claim(next, bot))
                return here >= 0 ? BotOrder.MoveTo(stones[here].transform.position, 0.25f, direct: true, note: "attend son tour")
                                 : BotOrder.Stay(Wait(bot), look, "attend son tour");
            // depuis la rive, on se place d'abord face à la pierre : une diagonale frôlerait une pierre fragile, qui cède au moindre contact
            if (here < 0 && next < columns && Lateral(bot, next) > 0.3f)
            {
                // trop près du bord : il recule d'abord tout droit, sans longer les pierres (une fragile céderait sous son pied)
                float excess = Vector3.Dot(bot.Feet - Edge, Forward);
                if (excess > BankMargin)
                    return BotOrder.MoveTo(bot.Feet - Forward * (excess + 0.6f), 0.2f, direct: true, note: "s'écarte du bord");
                return BotOrder.MoveTo(Approach(next), 0.2f, direct: true, note: "se place face à la pierre sûre");
            }
            return BotOrder.MoveTo(stones[next].transform.position, 0.3f, direct: true, note: "pierre sûre");
        }

        BotOrder Leave(ChameleonCharacter bot) =>
            BotOrder.MoveTo(exitPoint ? exitPoint.position + Formation(bot) : Edge, 0.8f, direct: true, note: "quitte le gué");

        Vector3 Wait(ChameleonCharacter bot) => Edge + Formation(bot) * 0.8f - Forward * 1.3f;
        Vector3 RevealStand(ChameleonCharacter bot) => revealStand ? revealStand.position : Edge - Forward * 0.6f;

        /// <summary>Une pierre à la fois : personne dessus ni réservée par un frère tout proche (file indienne).</summary>
        bool Claim(int stone, ChameleonCharacter bot)
        {
            Vector3 centre = stones[stone].transform.position;
            foreach (var c in ChameleonCharacter.All)
                if (c != bot && !c.IsRespawning && (stones[stone].IsOn(c) || Flat(c.Feet - centre) < 1.0f)) return false;
            // la réservation tient tant que son propriétaire la renouvelle, même depuis le fond de la rive : sinon deux bots se la
            // reprenaient à chaque image et hésitaient entre attendre et avancer
            if (claims.TryGetValue(stone, out var owner) && owner.bot && owner.bot != bot && !owner.bot.IsRespawning
                && (Time.time - owner.at < ClaimHold || Flat(owner.bot.Feet - centre) < ClaimReach)) return false;
            foreach (var key in new List<int>(claims.Keys)) if (claims[key].bot == bot) claims.Remove(key);
            claims[stone] = (bot, Time.time);
            return true;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        // ------------------------------------------------------------------ indications (télé)

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            switch (c.Id)
            {
                case CharacterId.Caleane: return FordStanding ? null : "Caléane : ton prisme fait surgir le gué invisible.";
                case CharacterId.Calea: return !FordStanding || Scouted ? null : "Caléa : ta Vigilance montre les pierres fragiles.";
                default: return FordStanding ? (Scouted ? null : "Certaines pierres sont fragiles : Caléa peut les repérer.") : "Le gué est invisible : Caléane peut le faire apparaître.";
            }
        }
    }
}
