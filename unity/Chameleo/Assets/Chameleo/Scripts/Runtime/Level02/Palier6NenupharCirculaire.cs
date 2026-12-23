using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>
    /// Palier 6 — Le lotus des quatre pouvoirs. On y va à pied, de feuille en feuille ; une place s'allume à la couleur de chaque
    /// caméléon arrivé : on voit qui manque. Réunis, les quatre donnent leur pouvoir dans l'ordre que montre le cœur
    /// (<see cref="powerSteps"/>), puis la feuille de sortie remonte et on repart à pied.
    /// Retour d'un essai avec des débutants (décembre 2026) : tant que l'épreuve n'est pas finie, on ne peut ni sauter ni tomber du lotus,
    /// un appui sur Saut fait seulement frémir la fleur ; plus de chronomètre, plus de chute collective.
    /// </summary>
    public class Palier6NenupharCirculaire : PuzzleZone, IPowerRelay
    {
        const float SlotRadius = 1.25f, RippleTime = 0.45f, RippleSize = 0.05f, ExitPulseEvery = 1.4f, SunkDepth = 0.9f, SlotReach = 0.45f, RiseSpeed = 1.5f;
        static readonly Color EmptySlot = new Color(1f, 0.93f, 0.78f), Petal = new Color(1f, 0.72f, 0.85f), Gold = new Color(1f, 0.85f, 0.45f);

        [Tooltip("Pouvoirs attendus par le cœur du lotus, dans l'ordre (vide : être réunis suffit)")] public CharacterId[] powerSteps = new CharacterId[0];
        public LotusHeart heart;
        public WaterVolume pond;
        public Transform padA, padB, center, nearStand, farStand;
        public float padRadius = 1.55f, centerRadius = 2.15f;
        [Tooltip("Une place par caméléon, dans l'ordre des prénoms")] public Renderer[] slotLights = new Renderer[0];
        [Tooltip("Fleur visible : elle frémit quand on appuie sur Saut")] public Transform blossom;
        [Tooltip("Ferme le côté de la sortie tant que l'épreuve n'est pas finie")] public Collider exitGate;

        readonly Dictionary<ChameleonCharacter, Action> refusals = new Dictionary<ChameleonCharacter, Action>();
        int given;
        bool gathered, padBReady;
        float rippleAt = -10f, nextExitPulse;
        Vector3 padBRest, blossomScale;

        public CharacterId[] RelaySteps => powerSteps;
        public int RelayDone => given;
        /// <summary>L'épreuve est réussie : le saut est rendu et la feuille de sortie est là.</summary>
        public bool ExitOpen { get; private set; }
        /// <summary>Appuis sur Saut auxquels le lotus a répondu (tests).</summary>
        public int Ripples { get; private set; }
        public override bool WaitingOnUnsafeGroundExpected => true;
        public override bool WantsReveal => Wanted == CharacterId.Caleane;
        /// <summary>Le caméléon dont le lotus attend le pouvoir (aucun si l'équipe n'est pas réunie).</summary>
        CharacterId? Wanted => gathered && !ExitOpen && given < powerSteps.Length ? powerSteps[given] : (CharacterId?)null;

        void Awake()
        {
            if (blossom) blossomScale = blossom.localScale;
        }

        void OnEnable() => GameEvents.PowerUsed += OnPower;

        void OnDisable()
        {
            GameEvents.PowerUsed -= OnPower;
            ReleaseEveryone();
        }

        void Start() => InitPadB();

        void InitPadB()
        {
            if (padBReady || !padB) return;
            padBReady = true;
            padBRest = padB.position;
            SetExit(false, true);
        }

        public override void Begin()
        {
            base.Begin();
            InitPadB();
        }

        protected override void OnForceComplete()
        {
            InitPadB();
            SetExit(true, true);
        }

        void OnPower(ChameleonCharacter c, PowerType type)
        {
            if (!IsStarted || IsComplete || Wanted != c.Id || !On(c, center, centerRadius)) return;
            given++;
            FxFactory.Burst(FxKind.Sparkle, center.position + Vector3.up * 0.6f, c.Definition.color, 1.6f);
            FxFactory.Pulse(center.position + Vector3.up * 0.1f, 2.6f, c.Definition.color);
            AudioManager.Play(Sfx.Ring, center.position);
        }

        protected override void Update()
        {
            base.Update();
            AnimateBlossom();
            if (!IsStarted) return;
            int here = 0, active = 0;
            foreach (var c in ChameleonCharacter.All)
            {
                bool on = On(c, center, centerRadius);
                HoldJump(c, on && !ExitOpen && !IsComplete);
                if (c.IsRespawning || IsPastExit(c)) continue;               // déjà sur l'autre rive : le lotus ne l'attend plus
                active++;
                if (on) here++;
            }
            LightSlots();
            if (IsComplete) return;
            gathered = active > 0 && here == active;
            while (gathered && given < powerSteps.Length && HasCrossed(powerSteps[given])) given++;   // il a donné son pouvoir avant de passer
            if (heart) heart.Wanted = Wanted;
            if (!ExitOpen && gathered && given >= powerSteps.Length)
            {
                SetExit(true, false);
                FxFactory.Opened(center.position, UITheme.Success);
            }
            if (!ExitOpen || Time.time < nextExitPulse) return;
            nextExitPulse = Time.time + ExitPulseEvery;                      // la sortie appelle : on voit où repartir
            FxFactory.Pulse(padBRest + Vector3.up * 0.12f, padRadius, Gold);
        }

        // ------------------------------------------------------------------ rester sur le lotus

        void HoldJump(ChameleonCharacter c, bool hold)
        {
            if (hold == refusals.ContainsKey(c)) return;
            c.JumpHeld = hold;
            if (hold)
            {
                Action refused = () => Ripple(c);
                refusals[c] = refused;
                c.JumpRefused += refused;
                return;
            }
            c.JumpRefused -= refusals[c];
            refusals.Remove(c);
        }

        void ReleaseEveryone()
        {
            foreach (var kv in refusals)
            {
                if (!kv.Key) continue;
                kv.Key.JumpRefused -= kv.Value;
                kv.Key.JumpHeld = false;
            }
            refusals.Clear();
        }

        /// <summary>Le lotus répond à l'appui : une onde sous les pieds, la fleur frémit. Pas de message d'erreur.</summary>
        void Ripple(ChameleonCharacter c)
        {
            Ripples++;
            rippleAt = Time.time;
            FxFactory.Pulse(c.Feet + Vector3.up * 0.06f, 1.1f, Petal);
            AudioManager.Play(Sfx.Plate, c.Feet, 0.35f);
        }

        void AnimateBlossom()
        {
            if (!blossom) return;
            float k = (Time.time - rippleAt) / RippleTime;
            blossom.localScale = k >= 1f ? blossomScale : blossomScale * (1f + RippleSize * Mathf.Sin(k * Mathf.PI * 3f) * (1f - k));
        }

        /// <summary>Une place par caméléon : pâle et battante tant qu'il manque, allumée à sa couleur quand il est là.</summary>
        void LightSlots()
        {
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.2f);
            foreach (var c in ChameleonCharacter.All)
            {
                if ((int)c.Id >= slotLights.Length || !slotLights[(int)c.Id]) continue;
                bool filled = ExitOpen || IsPastExit(c) || On(c, center, centerRadius);
                MaterialLibrary.SetEmission(slotLights[(int)c.Id], filled ? c.Definition.color * 1.6f : EmptySlot * (0.15f + 0.45f * beat));
            }
        }

        public static bool On(ChameleonCharacter c, Transform pad, float radius)
        {
            Vector3 d = c.Feet - pad.position;
            float y = d.y;
            d.y = 0f;
            return !c.IsRespawning && d.magnitude <= radius && y > -0.4f && y < 0.8f && c.Motor.IsGrounded;
        }

        // ------------------------------------------------------------------ sortie

        void SetExit(bool open, bool instant)
        {
            ExitOpen = open;
            if (exitGate) exitGate.enabled = !open;
            if (!padB) return;
            foreach (var col in padB.GetComponentsInChildren<Collider>()) col.enabled = open;
            Vector3 goal = padBRest + (open ? Vector3.zero : Vector3.down * SunkDepth);
            if (instant) padB.position = goal;
            else StartCoroutine(MovePadB(goal));
        }

        IEnumerator MovePadB(Vector3 goal)
        {
            while ((padB.position - goal).sqrMagnitude > 0.0001f)
            {
                padB.position = Vector3.MoveTowards(padB.position, goal, Time.deltaTime * RiseSpeed);
                yield return null;
            }
        }

        bool HasCrossed(CharacterId id)
        {
            foreach (var c in ChameleonCharacter.All)
                if (c.Id == id) return IsPastExit(c);
            return false;
        }

        // ------------------------------------------------------------------ bots

        public static Vector3 SlotOffset(int id)
        {
            float a = id * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * SlotRadius;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        Vector3 Slot(ChameleonCharacter c) => center.position + SlotOffset((int)c.Id);

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot)) return DefaultOrder(bot);
            if (On(bot, center, centerRadius + 0.3f))
            {
                if (!ExitOpen && Flat(Slot(bot) - bot.Feet) > SlotReach) return BotOrder.MoveTo(Slot(bot), 0.3f, direct: true, note: "prend sa place sur le lotus");
                if (Wanted == bot.Id) return BotOrder.Power(Slot(bot), center.position, "donne son pouvoir au lotus");
                if (!ExitOpen) return BotOrder.Stay(Slot(bot), center.position, "tient sa place sur le lotus");
                bool atPassage = Mathf.Abs(bot.Feet.z - center.position.z) < 0.6f || bot.Feet.x > center.position.x + centerRadius * 0.7f;
                if (!atPassage) return BotOrder.MoveTo(center.position, 0.3f, direct: true, note: "va vers la sortie");
                return BotOrder.MoveTo(farStand.position, 0.4f, direct: true, note: "repart à pied");
            }
            if (On(bot, padB, padRadius + 0.3f) || ExitOpen && On(bot, padA, padRadius + 0.3f)) return BotOrder.MoveTo(farStand.position, 0.4f, direct: true, note: "repart à pied");
            if (On(bot, padA, padRadius + 0.3f)) return BotOrder.MoveTo(Slot(bot), 0.35f, direct: true, note: "rejoint le lotus");
            Vector3 toStand = nearStand.position - bot.Feet;
            bool onDock = Mathf.Abs(toStand.y) < 0.4f && Mathf.Abs(toStand.z) < 1.2f && toStand.x < 0.7f;
            return onDock ? BotOrder.MoveTo(padA.position, 0.4f, direct: true, note: "marche sur la feuille") : BotOrder.MoveTo(nearStand.position, 0.5f, note: "vers le ponton");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c) || ExitOpen) return null;
            if (!On(c, center, centerRadius)) return "Rejoins le lotus à pied, par la grande feuille.";
            return Wanted == null ? "Le lotus attend les quatre caméléons."
                 : Wanted == c.Id ? "C'est ton tour : donne ton pouvoir au lotus !" : "Le lotus attend le pouvoir de sa couleur.";
        }
    }
}
