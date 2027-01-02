using System;
using System.Collections.Generic;
using Chameleo.Canopee;
using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>
    /// Étape 1, « Le souffle du moulin ». Une pierre bloque le moulin : Caléo la fait sauter et le vent se lève. Caléane montre les trois
    /// rubans de vent ; deux reviennent sur l'île, un seul mène en face. On saute dedans et on vole.
    /// </summary>
    public class Etape1Souffle : EtapeCiel
    {
        public ForcePoint wedge;
        public Transform stone, sails, caleoStand, caleaneStand, waitSpot, landing;
        public RevealPoint veil;
        public Transform[] pads = Array.Empty<Transform>();
        public RubanDeVent[] ribbons = Array.Empty<RubanDeVent>();

        const float PadRadius = 1.15f, StandTime = 0.45f, FlyTime = 2.3f, LoopTime = 2f, HumansFirst = 7f, RefusalGap = 1.4f;

        public bool Freed { get; private set; }
        public bool Shown { get; private set; }
        public int RightPad { get; private set; } = -1;
        public int Flights { get; private set; }
        public int Loops { get; private set; }
        public override int StepsDone => (Freed ? 1 : 0) + (Shown ? 1 : 0) + Flights;
        public override bool WantsReveal => Freed && !Shown;

        float spin, shownAt, stuck;
        Vector3 stoneFrom, stoneVelocity;
        Renderer[][] padGlow;
        readonly Dictionary<ChameleonCharacter, float> standing = new Dictionary<ChameleonCharacter, float>();
        readonly Dictionary<ChameleonCharacter, float> refused = new Dictionary<ChameleonCharacter, float>();

        void Awake()
        {
            padGlow = Array.ConvertAll(pads, p => p.GetComponentsInChildren<Renderer>(true));
            stoneFrom = stone.position;
            veil.relevant = false;
            wedge.Struck += (by, d) => Free(by);
            veil.Revealed += (d, by) => Show(by);
        }

        public override void Begin()
        {
            base.Begin();
            if (RightPad < 0) Choose(UnityEngine.Random.Range(0, pads.Length));
        }

        /// <summary>Trace les trois rubans : le bon va sur l'île d'en face, les deux autres tournent au-dessus du vide et reviennent.</summary>
        public void Choose(int right)
        {
            RightPad = right;
            for (int i = 0; i < pads.Length; i++)
            {
                Vector3 a = pads[i].position;
                if (i == right)
                {
                    Vector3 b = landing.position;
                    ribbons[i].Trace(Courbe.Smooth(new[] { a, a + new Vector3((b.x - a.x) * 0.15f, 2.4f, 3.2f), Vector3.Lerp(a, b, 0.55f) + Vector3.up * 3.6f, b + new Vector3(0f, 1.4f, -2.2f), b }));
                    continue;
                }
                float s = i < right ? -1f : 1f;
                Vector3 back = new Vector3(waitSpot.position.x + 2.2f * s, a.y, waitSpot.position.z + 0.6f * i);
                ribbons[i].Trace(Courbe.Smooth(new[] { a, a + new Vector3(0.6f * s, 2.2f, 2.8f), a + new Vector3(3.4f * s, 3.6f, 4.8f), a + new Vector3(5.2f * s, 3.4f, 1.6f),
                                                       (a + back) * 0.5f + new Vector3(3f * s, 3f, 0f), back }));
            }
        }

        void Free(ChameleonCharacter by)
        {
            if (Freed) return;
            Freed = true;
            wedge.available = false;
            veil.relevant = true;
            foreach (var body in stone.GetComponentsInChildren<Collider>()) body.enabled = false;
            stoneVelocity = new Vector3(2.6f, 5.2f, 3.4f);
            AffectionGauge.Add(3f, by);
            AudioManager.Play(Sfx.Crack, stoneFrom);
            AudioManager.Play(Sfx.LogRoll, stoneFrom, 0.8f);
            FxFactory.Burst(FxKind.Dust, stoneFrom, new Color(0.85f, 0.7f, 0.6f), 1.8f);
            FxFactory.Burst(FxKind.Leaves, sails.position, Wind, 2.2f);
            GroupCamera.Shake(0.12f, 0.3f);
            if (GroupCamera.Main) GroupCamera.Main.Peek(sails.position + Vector3.down * 2f, 1.6f, 0.35f);
            Refine("Trouvez le vent qui traverse, et sautez dedans !");
        }

        void Show(ChameleonCharacter by)
        {
            if (!Freed || Shown) return;
            Shown = true;
            shownAt = Time.time;
            veil.relevant = false;
            foreach (var r in ribbons) r.Shown = true;
            AudioManager.Play(Sfx.Ring, landing.position);
            AffectionGauge.Add(2f, by);
            if (GroupCamera.Main) GroupCamera.Main.Peek(Vector3.Lerp(pads[1].position, landing.position, 0.5f), 2.2f, 0.5f);
        }

        protected override void Update()
        {
            float dt = Time.deltaTime;
            TurnSails(dt);
            RollStone(dt);
            wedge.available = IsStarted && !Freed;
            for (int i = 0; i < pads.Length; i++)
            {
                if (Freed) pads[i].Rotate(0f, (Shown ? 220f : 90f) * dt, 0f, Space.World);
                Cue.Glow(padGlow[i], Wind * (Shown ? 0.35f + 0.45f * Cue.Breath(3f) : Freed ? 0.15f + 0.2f * Cue.Breath(2f) : 0f));
            }
            if (IsStarted && !IsComplete && Freed) foreach (var c in ChameleonCharacter.All) TryRide(c);
            base.Update();
        }

        /// <summary>Bloquées, les ailes forcent contre la pierre ; libérées, elles s'emballent puis tournent rond.</summary>
        void TurnSails(float dt)
        {
            if (Freed)
            {
                spin = Mathf.MoveTowards(spin, 95f, dt * 70f);
                sails.Rotate(0f, 0f, -spin * dt, Space.World);
                return;
            }
            float push = Mathf.Sin(Time.time * 7f) * Mathf.Clamp01(Mathf.Sin(Time.time * 1.1f)) * 1.6f;
            sails.Rotate(0f, 0f, push - stuck, Space.World);
            stuck = push;
        }

        void RollStone(float dt)
        {
            if (!Freed || !stone.gameObject.activeSelf) return;
            stoneVelocity += Vector3.down * 16f * dt;
            stone.position += stoneVelocity * dt;
            stone.Rotate(new Vector3(260f, 0f, -160f) * dt, Space.World);
            if (stone.position.y < 0.9f && stone.position.z < 9.4f) { stone.position = new Vector3(stone.position.x, 0.9f, stone.position.z); stoneVelocity.y = Mathf.Abs(stoneVelocity.y) * 0.5f; }
            if (stone.position.y < -18f) stone.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ vol

        void TryRide(ChameleonCharacter c)
        {
            if (!c || c.IsRespawning || c.State != CharacterState.Normal || IsFlying(c) || IsPastExit(c)) return;
            int pad = Array.FindIndex(pads, p => Cue.Flat(c.Feet, p.position) < PadRadius);
            if (pad < 0 || Mathf.Abs(c.Feet.y - pads[pad].position.y) > 1.8f) { standing.Remove(c); return; }
            if (!standing.TryGetValue(c, out float since)) standing[c] = since = Time.time;
            if (!c.CurrentInput.jumpPressed && Time.time - since < StandTime) return;
            if (!Shown)
            {
                // le vent souffle mais on ne le voit pas : il soulève un peu et repose
                if (refused.TryGetValue(c, out float until) && Time.time < until) return;
                refused[c] = Time.time + RefusalGap;
                FxFactory.Burst(FxKind.Sparkle, pads[pad].position + Vector3.up * 0.4f, Cue.Caleane, 0.9f);
                return;
            }
            standing.Remove(c);
            bool right = pad == RightPad;
            if (!right) Loops++;
            Fly(c, ribbons[pad].Path, right ? FlyTime : LoopTime, who => { if (right) Flights++; });
        }

        protected override void OnForceComplete()
        {
            if (RightPad < 0) Choose(0);
            Freed = Shown = true;
            veil.relevant = false;
            stone.gameObject.SetActive(false);
            foreach (var r in ribbons) r.Shown = true;
        }

        // ------------------------------------------------------------------ bots et indices

        bool AHumanFlew
        {
            get { foreach (var c in ChameleonCharacter.All) if (c && c.IsHuman && (IsPastExit(c) || IsFlying(c))) return true; return !HasHuman; }
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (OuvertureArchipel.TeamWaits) return BotOrder.Idle("découvre l'archipel");
            if (IsPastExit(bot)) return BotOrder.Wait(landing.position + Vector3.forward * 1.2f + Formation(bot), landing.position + Vector3.forward * 20f, "attend les autres");
            if (!Freed)
                return bot.Id == CharacterId.Caleo ? BotOrder.Power(caleoStand.position, stoneFrom, "libère le moulin") : BotOrder.Wait(waitSpot.position + Formation(bot), stoneFrom, "regarde le moulin");
            if (!Shown)
                return bot.Id == CharacterId.Caleane ? BotOrder.Power(caleaneStand.position, pads[1].position, "montre le vent") : BotOrder.Wait(waitSpot.position + Formation(bot), pads[1].position, "attend Caléane");
            if (!AHumanFlew && Time.time - shownAt < HumansFirst + (int)bot.Id) return BotOrder.Wait(waitSpot.position + Formation(bot), pads[1].position, "laisse passer les joueurs");
            return BotOrder.Board(pads[RightPad].position, "saute dans le vent");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (!Freed) return "Caléo : la pierre bloque le moulin.";
            return Shown ? "Suivez les rubans des yeux : un seul traverse !" : "Caléane : montre-nous le vent.";
        }
    }
}
