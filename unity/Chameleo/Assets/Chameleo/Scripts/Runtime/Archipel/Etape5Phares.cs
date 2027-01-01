using System;
using System.Collections;
using System.Collections.Generic;
using Chameleo.Canopee;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo.Archipel
{
    /// <summary>
    /// Étape 5, « Les phares endormis ». La foudre frappe le cercle de pierre. Caléa sent où ; Caléon pose son dôme dessous : l'éclair
    /// rebondit jusqu'à un phare éteint et le rallume. Trois phares, et le rideau d'orage s'ouvre sur le ponton.
    /// </summary>
    public class Etape5Phares : EtapeCiel
    {
        public enum Temps { Calme, Annonce }

        public Transform ring, waitSpot, curtain;
        public Transform[] lamps = Array.Empty<Transform>();
        public HiddenDanger bolt;
        public Collider barrier;
        public NavMeshObstacle gap;

        public const float Blast = 2.1f, Cover = 3.2f;
        const float CalmTime = 5.5f, WarnTime = 7f, LateWarning = 1.6f, Knock = 6.5f, Arena = 3.4f, RaiseShield = 4f, Patience = 1.6f;

        public Temps Phase { get; private set; } = Temps.Calme;
        public int Lit { get; private set; }
        public int Missed { get; private set; }
        public bool Open => Lit >= lamps.Length;
        public Vector3 Target => bolt.transform.position;
        public bool Known => Phase == Temps.Annonce && (bolt.IsKnown || Left < LateWarning);
        public override int StepsDone => Lit;

        float Left => phaseEnd - Time.time;
        float phaseEnd = -1f, warn = WarnTime, opening, nextFarFlash;
        CercleFoudre sign;
        Eclair strike, bounce;
        Renderer[][] lampGlow;
        Faisceau[] beams;
        Vector3 curtainSize;

        void Awake()
        {
            lampGlow = Array.ConvertAll(lamps, l => l.GetComponentsInChildren<Renderer>(true));
            beams = new Faisceau[lamps.Length];
            for (int i = 0; i < lamps.Length; i++) beams[i] = Faisceau.Create(lamps[i], 50f * i, i);
            curtainSize = curtain.localScale;
            bolt.armed = false;
            bolt.label = "foudre";
            bolt.threatens = (p, horizon) => Left < horizon && Cue.Flat(p, Target) < Blast + 0.3f;
            sign = CercleFoudre.Create(transform, Blast);
            strike = Eclair.Create(transform);
            bounce = Eclair.Create(transform);
        }

        protected override void Update()
        {
            if (IsStarted && !IsComplete && !Open) Storm();
            sign.Visible = Known;
            sign.Filled = 1f - Mathf.Clamp01(Left / warn);
            sign.transform.position = Target + Vector3.up * 0.06f;
            for (int i = 0; i < lamps.Length; i++) beams[i].Lit = i < Lit;
            for (int i = 0; i < lamps.Length; i++)
                Cue.Glow(lampGlow[i], i < Lit ? new Color(1.9f, 1.35f, 0.6f) * (0.9f + 0.1f * Mathf.Sin(Time.time * 5f + i)) : new Color(-0.5f, -0.5f, -0.3f));
            Part();
            base.Update();
        }

        void Storm()
        {
            if (phaseEnd < 0f) phaseEnd = Time.time + CalmTime;
            if (Time.time > nextFarFlash && AmbianceArchipel.Main)
            {
                nextFarFlash = Time.time + UnityEngine.Random.Range(1.2f, 3f);
                AmbianceArchipel.Main.Flash(0.6f);
            }
            if (Time.time < phaseEnd) return;
            if (Phase == Temps.Calme)
            {
                Phase = Temps.Annonce;
                warn = WarnTime + Mathf.Min(3, Missed) * Patience;                        // après un raté, on laisse plus de temps
                phaseEnd = Time.time + warn;
                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                bolt.transform.position = ring.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * UnityEngine.Random.Range(1.2f, Arena);
                bolt.armed = true;
                AudioManager.Play(Sfx.Charge, Target, 0.5f);
                return;
            }
            Phase = Temps.Calme;
            phaseEnd = Time.time + CalmTime;
            Hit();
        }

        static ShieldPool Dome(Vector3 p)
        {
            foreach (var s in ShieldPool.Live) if (s != null && s.Active && s.guardian && Cue.Flat(s.guardian.Feet, p) < Cover) return s;
            return null;
        }

        void Hit()
        {
            bolt.armed = false;
            var dome = Dome(Target);
            Vector3 at = dome != null ? dome.guardian.Feet + Vector3.up * 2.6f : Target;
            strike.Strike(at + new Vector3(4f, 24f, 14f), at);
            if (AmbianceArchipel.Main) AmbianceArchipel.Main.Flash(1f);
            AudioManager.Play(Sfx.Crack, at);
            AudioManager.Play(Sfx.Rumble, at, 0.9f);
            GroupCamera.Shake(0.2f, 0.4f);
            if (dome != null) { StartCoroutine(Bounce(at, dome.guardian)); return; }
            Missed++;
            FxFactory.Burst(FxKind.Dust, Target, new Color(0.6f, 0.5f, 0.8f), 2f);
            FxFactory.Pulse(Target + Vector3.up * 0.05f, Blast * 1.6f, new Color(0.75f, 0.6f, 1f));
            foreach (var c in new List<ChameleonCharacter>(ChameleonCharacter.All))
                if (c && !c.IsRespawning && !c.IsShielded && Cue.Flat(c.Feet, Target) < Blast) c.ReceiveHit(new HitInfo { origin = Inward(c), source = "foudre", knockback = Knock });
        }

        /// <summary>Le souffle pousse vers le cœur de l'île, jamais vers le vide.</summary>
        Vector3 Inward(ChameleonCharacter c)
        {
            Vector3 away = Vector3.ProjectOnPlane(c.Feet - ring.position, Vector3.up);
            return away.magnitude > 2f ? c.Feet + away.normalized : Target;
        }

        IEnumerator Bounce(Vector3 from, ChameleonCharacter by)
        {
            int i = Lit;
            FxFactory.Burst(FxKind.ShieldPop, from, Cue.Caleon, 1.8f);
            yield return new WaitForSeconds(0.16f);
            bounce.Strike(from, lamps[i].position + Vector3.up * 0.5f);
            AudioManager.Play(Sfx.Zip, from);
            yield return new WaitForSeconds(0.2f);
            Lit = Mathf.Max(Lit, i + 1);
            AffectionGauge.Add(3f, by);
            AudioManager.Play(Sfx.Success, lamps[i].position);
            FxFactory.Burst(FxKind.Sparkle, lamps[i].position + Vector3.up * 0.5f, new Color(1f, 0.85f, 0.4f), 3f);
            FxFactory.Burst(FxKind.Confetti, lamps[i].position + Vector3.up, new Color(1f, 0.8f, 0.3f), 1f);
            if (!Open)
            {
                if (GroupCamera.Main) GroupCamera.Main.Peek(lamps[i].position, 1.9f, 0.55f);       // on voit le phare se rallumer
                yield break;
            }
            barrier.enabled = false;
            if (gap) gap.enabled = false;
            Refine("Le rideau d'orage s'ouvre : au ponton !");
            if (GroupCamera.Main) GroupCamera.Main.Peek(curtain.position, 1.8f, 0.5f);
        }

        /// <summary>Le rideau s'écarte des deux côtés et se dissout.</summary>
        void Part()
        {
            if (!Open || !curtain.gameObject.activeSelf) return;
            opening = Mathf.MoveTowards(opening, 1f, Time.deltaTime / 1.6f);
            float k = Cue.Smooth(opening);
            curtain.localScale = new Vector3(curtainSize.x * (1f + 0.7f * k), curtainSize.y * (1f - k), curtainSize.z);
            if (opening >= 1f) curtain.gameObject.SetActive(false);
        }

        protected override void OnForceComplete()
        {
            Lit = lamps.Length;
            barrier.enabled = false;
            if (gap) gap.enabled = false;
            curtain.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ bots et indices

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (Open) return DefaultOrder(bot);
            Vector3 rest = waitSpot.position + Formation(bot) * 1.2f;
            if (Phase != Temps.Annonce) return BotOrder.Wait(bot.Id == CharacterId.Caleon ? ring.position : rest, ring.position, "guette la foudre");
            if (!Known)
                return bot.Id == CharacterId.Calea ? BotOrder.Power(ring.position + Vector3.back * 2f, ring.position, "sent la foudre") : BotOrder.Wait(bot.Id == CharacterId.Caleon ? ring.position : rest, ring.position, "attend Caléa");
            if (bot.Id == CharacterId.Caleon)
                return Left < RaiseShield && bot.Power.IsReady && Cue.Flat(bot.Feet, Target) < Cover - 1f
                    ? BotOrder.Power(bot.Feet, Target + Vector3.forward, "pose son dôme") : BotOrder.MoveTo(Target, 0.4f, false, false, "court sous l'éclair");
            return BotOrder.MoveTo(Cue.Flat(bot.Feet, Target) < Blast + 1.2f && Dome(Target) == null ? rest : bot.Feet, 0.5f, false, false, "s'écarte du cercle");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (Open) return null;
            return Known ? "Caléon : ton dôme dans le cercle rouge !" : "Caléa : où va tomber la foudre ?";
        }
    }
}
