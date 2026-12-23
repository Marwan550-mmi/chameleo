using System.Collections;
using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier 5 — Le nid de la Lucioche. Trois éclats de sa lumière dorment dans des cocons de cristal, un par paire. À chaque manche,
    /// les quatre pouvoirs s'enchaînent : Caléane voit quel cocon renferme la lumière, Caléa voit où la Lucioche va frapper, Caléon l'arrête
    /// de son dôme, et Caléo n'a que le temps où elle est sonnée pour briser le cocon. Un cocon vide la réveille.
    /// Au troisième éclat, elle est libre : elle ouvre le rideau de cristal et guide l'équipe jusqu'au bout.
    /// </summary>
    public class NidLucioche : PuzzleZone, IPowerRelay
    {
        static readonly CharacterId[] Relay = { CharacterId.Caleane, CharacterId.Calea, CharacterId.Caleon, CharacterId.Caleo };
        const float RevealPatience = 45f, NextRoundReveal = 7f, StandOff = 1.95f, Dodge = 3.4f, CurtainTime = 1.6f, Spacing = 0.75f;

        public LuciocheDuNid lucioche;
        [Tooltip("Cocons par paires (gauche, droite), dans l'ordre des manches")] public Cocoon[] cocoons = new Cocoon[0];
        public RevealHint hint;
        public Transform curtain;
        public Collider curtainBody;

        public int Round { get; private set; }
        public int Rounds => cocoons.Length / 2;
        public bool Freed { get; private set; }
        public bool Seen { get; private set; }
        public Cocoon Truth { get; private set; }
        public override int StepsDone => Round;
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => Freed ? 4 : !Seen ? 0 : lucioche.Stunned ? 3 : lucioche.Foreseen ? 2 : 1;
        float roundSince;
        int revealsBefore;

        Vector3 Center => (cocoons[Round * 2].transform.position + cocoons[Round * 2 + 1].transform.position) * 0.5f;

        void Start()
        {
            foreach (var c in cocoons) c.Opened += OnOpened;
            if (!Freed) Prepare(0);
        }

        void Prepare(int round)
        {
            Round = round;
            Seen = false;
            roundSince = Time.time;
            revealsBefore = hint.RevealCount;
            Truth = cocoons[round * 2 + Random.Range(0, 2)];
            Truth.Holds = true;
            hint.transform.position = Truth.transform.position + Vector3.up;
            lucioche.Nest = Center;
        }

        public override void Begin()
        {
            base.Begin();
            roundSince = Time.time;
            if (!Freed) lucioche.Wake();
        }

        static bool CaleaneIdle
        {
            get { var c = ChameleonCharacter.Find(CharacterId.Caleane); return !c || c.IsHuman && c.IdleTime > 20f; }
        }

        protected override void Update()
        {
            base.Update();
            if (Freed || !IsStarted) return;
            if (!Seen && (hint.RevealCount > revealsBefore || Time.time - roundSince > RevealPatience && CaleaneIdle))
            {
                Seen = true;
                AudioManager.Play(Sfx.Reveal, Truth.transform.position);
                FxFactory.Burst(FxKind.Sparkle, Truth.transform.position + Vector3.up, hint.color, 1.6f);
            }
            bool open = lucioche.Stunned;
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);
            for (int i = 0; i < 2; i++)
            {
                var c = cocoons[Round * 2 + i];
                c.Unlocked = open;
                Color glow = Seen && c == Truth ? hint.color * (0.4f + 0.2f * beat) : Color.black;
                if (open && (!Seen || c == Truth)) glow = Color.Lerp(glow, Level01.PowerColors.Orange * 0.9f, beat);        // orange : à Caléo, maintenant
                c.Glow(glow);
            }
        }

        void OnOpened(Cocoon c)
        {
            foreach (var other in cocoons) other.Unlocked = false;
            if (!c.Holds)
            {
                lucioche.Rouse();
                c.CloseWhenClear();
                return;
            }
            StartCoroutine(GiveBack(c));
        }

        /// <summary>L'éclat de lumière rejoint la Lucioche ; au dernier, elle est libre.</summary>
        IEnumerator GiveBack(Cocoon c)
        {
            int done = Round + 1;
            bool last = done >= Rounds;
            var heart = c.heart;
            Vector3 from = heart ? heart.position : c.transform.position;
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                if (heart) heart.position = Vector3.Lerp(from, lucioche.transform.position, t / 0.9f) + Vector3.up * Mathf.Sin(t / 0.9f * Mathf.PI) * 1.6f;
                yield return null;
            }
            if (heart) heart.gameObject.SetActive(false);
            lucioche.rig.Shine(0.45f + 0.15f * done);
            FxFactory.Burst(FxKind.Sparkle, lucioche.transform.position, lucioche.light_, 1.8f);
            AudioManager.Play(Sfx.Ring, lucioche.transform.position);
            if (last) { Free(true); yield break; }
            Prepare(done);
            lucioche.Rouse();
            Refine(done == 1 ? "Encore deux éclats de lumière à lui rendre !" : "Plus qu'un éclat de lumière !");
        }

        void Free(bool show)
        {
            Freed = true;
            Round = Rounds - 1;
            foreach (var c in cocoons) { c.Unlocked = false; c.Glow(Color.black); }
            hint.gameObject.SetActive(false);
            lucioche.SetFree(show);
            if (curtainBody) curtainBody.enabled = false;
            if (show && isActiveAndEnabled) { StartCoroutine(OpenCurtain()); Refine("La Lucioche est libre ! Suivez-la."); }
            else if (curtain) curtain.gameObject.SetActive(false);
        }

        IEnumerator OpenCurtain()
        {
            AudioManager.Play(Sfx.Rumble, curtain.position);
            Vector3 full = curtain.localScale;
            for (float t = 0f; t < CurtainTime; t += Time.deltaTime)
            {
                curtain.localScale = new Vector3(full.x, full.y * Mathf.Max(0.01f, 1f - Mathf.SmoothStep(0f, 1f, t / CurtainTime)), full.z);
                yield return null;
            }
            curtain.gameObject.SetActive(false);
        }

        protected override void OnForceComplete() { StopAllCoroutines(); Free(false); }

        // ------------------------------------------------------------------ bots, indices

        public override bool WantsReveal => IsStarted && !Freed && !Seen && (CavePace.BotsMaySolve && (Round == 0 || Time.time - roundSince > NextRoundReveal));

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (Freed || IsPastExit(bot)) return DefaultOrder(bot);
            Vector3 center = Center;
            Vector3 place = center + (bot.Id == CharacterId.Caleon ? Vector3.zero : Formation(bot) * Spacing);
            if (lucioche.Stunned)
            {
                if (bot.Id == CharacterId.Caleo && Seen && !Truth.IsOpen)
                {
                    Vector3 at = Truth.transform.position;
                    return BotOrder.Power(at + Vector3.right * Mathf.Sign(center.x - at.x) * StandOff, at, "brise le cocon");
                }
                return BotOrder.Stay(place, lucioche.transform.position, "laisse faire Caléo");
            }
            bool aimed = lucioche.TimeToImpact < 90f;
            if (aimed && bot.Id == CharacterId.Calea && !lucioche.Foreseen && bot.Power.IsReady && CavePace.BotsMaySolve)
                return BotOrder.Power(bot.Feet, lucioche.Impact, "voit venir la Lucioche");
            if (aimed && lucioche.MarkVisible && !DomeComing(bot))
            {
                Vector3 away = bot.Feet - lucioche.Impact;
                away.y = 0f;
                if (away.magnitude < lucioche.impactRadius + 0.5f)
                {
                    if (away.sqrMagnitude < 0.05f) away = Formation(bot);
                    return BotOrder.MoveTo(lucioche.Impact + away.normalized * Dodge, 0.4f, direct: true, note: "esquive la Lucioche");
                }
                return BotOrder.Stay(bot.Feet, lucioche.transform.position, "guette la Lucioche");
            }
            return BotOrder.MoveTo(place, 0.5f, note: "reste près du dôme");
        }

        /// <summary>Un dôme couvre ce bot, ou Caléon tout proche peut le lever à temps : inutile de fuir.</summary>
        static bool DomeComing(ChameleonCharacter bot)
        {
            if (bot.IsShielded) return true;
            var guard = ChameleonCharacter.Find(CharacterId.Caleon);
            return guard && !guard.IsRespawning && !guard.IsHuman && guard.Power.IsReady && Vector3.Distance(guard.Feet, bot.Feet) < 2.8f;
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (Freed) return null;
            if (!Seen) return c.Id == CharacterId.Caleane ? "Caléane : ton prisme voit quel cocon garde la lumière." : "Un des deux cocons garde sa lumière : Caléane peut le voir.";
            if (lucioche.Stunned) return c.Id == CharacterId.Caleo ? "Caléo : maintenant, brise le cocon qui luit !" : "Elle est sonnée : à Caléo !";
            return c.Id == CharacterId.Caleon ? "Caléon : lève ton dôme quand elle plonge, elle sera sonnée."
                 : c.Id == CharacterId.Calea ? "Caléa : ta Vigilance montre où elle va plonger." : "Restez sous le dôme de Caléon quand elle plonge.";
        }
    }
}
