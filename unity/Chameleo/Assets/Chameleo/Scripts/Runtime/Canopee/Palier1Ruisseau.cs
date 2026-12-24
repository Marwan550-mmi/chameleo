using System;
using System.Collections;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Palier 1, « Le ruisseau tari ». Caléo brise le bouchon de roches : l'eau revient, mais fuit par la grille. Deux caméléons tiennent
    /// les corolles qui ferment la grille, Caléane réveille les nénuphars endormis dans le lit : le bassin monte et porte l'équipe.
    /// Chaque effet reste acquis ; l'ordre est libre.
    /// </summary>
    public class Palier1Ruisseau : PuzzleZone
    {
        public ForcePoint dam;
        public RevealPoint buds;
        public TreadFlower[] corollas = Array.Empty<TreadFlower>();
        public Transform[] boulders = Array.Empty<Transform>(), pads = Array.Empty<Transform>(), budModels = Array.Empty<Transform>();
        public Collider[] padColliders = Array.Empty<Collider>();
        public Transform gate, pool, caleoStand, revealStand;
        public Renderer[] budGlow = Array.Empty<Renderer>(), jet = Array.Empty<Renderer>(), stream = Array.Empty<Renderer>();
        public WaterVolume water;
        public float dryY = -2.15f, fullY = -0.22f, fillTime = 5f;

        const float SeepEvery = 0.55f, PeekAfter = 1.2f, PeekNear = 10f, PeekLatest = 7f, PeekTime = 3f, PeekPull = 0.75f;
        const float Trickle = 0.16f, HeldOnly = 0.62f, GateOpen = -1.9f, Caught = 0.45f, PadSolid = 0.93f;

        public bool Broken { get; private set; }
        public bool Woken { get; private set; }
        public bool Risen { get; private set; }
        public float Level { get; private set; }
        public override int StepsDone => (Broken ? 1 : 0) + (Woken ? 1 : 0) + (Risen ? 1 : 0);
        bool GateHeld => Risen || corollas.Length > 0 && Array.TrueForAll(corollas, c => c.IsPressed);

        float gateK, flowK, bloom, nextSeep;
        bool shown;
        Vector3 gateRest;
        Vector3[] padRest, budRest;

        void Awake()
        {
            gateRest = gate.position;
            padRest = Array.ConvertAll(pads, p => p.position);
            budRest = Array.ConvertAll(budModels, p => p.position);
            dam.Struck += (by, dir) => StartCoroutine(BreakDam(by));
            buds.Revealed += (d, by) => WakeBuds();
            Cue.Show(jet, false);
            Cue.Show(stream, false);
            Apply();
        }

        /// <summary>L'eau suinte entre les rochers fendus et la caméra y jette un œil : on voit où elle est retenue, sans un mot.</summary>
        void Seep()
        {
            if (!IsStarted || Broken) return;
            if (!shown && Elapsed > PeekAfter && (Elapsed > PeekLatest || SomeoneNear()))        // de trop loin, le barrage serait coupé en haut de l'image
            {
                shown = true;
                if (GroupCamera.Main) GroupCamera.Main.Peek(dam.transform.position, PeekTime, PeekPull);
            }
            if (Time.time < nextSeep) return;
            nextSeep = Time.time + SeepEvery;
            Vector3 crack = dam.transform.position + new Vector3(0.9f, UnityEngine.Random.Range(-0.3f, 0.8f), UnityEngine.Random.Range(-1.1f, 1.1f));
            FxFactory.Burst(FxKind.Splash, crack, new Color(0.75f, 0.95f, 1f), 0.7f);
        }

        bool SomeoneNear()
        {
            foreach (var c in ChameleonCharacter.All) if (c && Cue.Flat(c.Feet, dam.transform.position) < PeekNear) return true;
            return false;
        }

        IEnumerator BreakDam(ChameleonCharacter by)
        {
            dam.available = false;
            Broken = true;
            AudioManager.Play(Sfx.Crumble, dam.transform.position);
            GroupCamera.Shake(0.16f, 0.4f);
            AffectionGauge.Add(3f, by);
            Cue.Show(jet, true);
            var from = Array.ConvertAll(boulders, b => b.position);
            StartCoroutine(Cue.Over(1.1f, k =>
            {
                for (int i = 0; i < boulders.Length; i++)
                {
                    Vector3 push = new Vector3(3.2f + i * 0.7f, 0f, (i - 2) * 1.1f + 2.5f);
                    boulders[i].position = from[i] + push * k + Vector3.up * (5f * k * (1f - k) - 3.6f * k * k);
                    boulders[i].Rotate(new Vector3(160f, 60f * i, 90f) * Time.deltaTime, Space.World);
                }
            }));
            for (int i = 0; i < 3; i++)
            {
                FxFactory.Burst(FxKind.Splash, dam.transform.position + new Vector3(1.2f + i, 0.6f, 0.6f * i), Color.white, 1.8f);
                FxFactory.Burst(FxKind.Dust, dam.transform.position + Vector3.up * i * 0.6f, new Color(0.75f, 0.65f, 0.5f), 1.6f);
                yield return new WaitForSeconds(0.22f);
            }
            AudioManager.Play(Sfx.Splash, pool.position);
            Cue.Show(stream, true);
        }

        void WakeBuds()
        {
            if (Woken) return;
            Woken = true;
            buds.relevant = false;
            AudioManager.Play(Sfx.Success, buds.transform.position, 0.5f);
            foreach (var b in budRest) FxFactory.Burst(FxKind.Sparkle, b + Vector3.up * 0.8f, Cue.Caleane, 1.4f);
        }

        protected override void Update()
        {
            float dt = Time.deltaTime;
            Seep();
            bool held = GateHeld;
            gateK = Mathf.MoveTowards(gateK, held ? 1f : 0f, dt * 1.4f);
            flowK = Mathf.MoveTowards(flowK, Broken ? 1f : 0f, dt / 3f);
            float goal = !Broken ? 0f : !held ? Trickle : Woken ? 1f : HeldOnly;
            Level = Mathf.MoveTowards(Level, goal, dt / fillTime * (goal < Level ? 0.7f : 1f));
            bloom = Mathf.MoveTowards(bloom, Woken ? Mathf.InverseLerp(0.3f, 0.95f, Level) : 0f, dt * 0.8f);
            foreach (var c in corollas) c.Calls = IsStarted && Broken && !Risen;
            if (!Risen && Level > 0.995f && bloom > 0.99f) StartCoroutine(Settle());
            Apply();
            base.Update();
        }

        /// <summary>Les racines se nouent : la grille reste fermée, plus rien ne redescend.</summary>
        IEnumerator Settle()
        {
            Risen = true;
            foreach (var c in corollas) c.Kept = true;
            AudioManager.Play(Sfx.Success, pool.position);
            foreach (var p in pads)
            {
                FxFactory.Burst(FxKind.Leaves, p.position + Vector3.up * 0.4f, new Color(0.6f, 0.9f, 0.4f), 1.2f);
                FxFactory.Pulse(p.position + Vector3.up * 0.15f, 2.4f, new Color(0.7f, 1f, 0.8f));
                yield return new WaitForSeconds(0.18f);
            }
        }

        void Apply()
        {
            float y = Mathf.Lerp(dryY - 0.1f, fullY, Level);
            pool.position = new Vector3(pool.position.x, y, pool.position.z);
            gate.position = gateRest + Vector3.up * (GateOpen * (1f - Cue.Smooth(gateK)));
            Cue.Flow(stream, flowK);
            for (int i = 0; i < pads.Length; i++)
            {
                float k = Mathf.Clamp01(bloom * 1.5f - i * 0.12f);
                pads[i].position = padRest[i] + Vector3.down * ((1f - Level) * (fullY - dryY) + (1f - k) * 0.5f);
                pads[i].localScale = Vector3.one * Mathf.Max(0.02f, Cue.Pop(k));
                bool solid = Level > PadSolid && k > 0.98f;
                if (padColliders[i].enabled != solid) padColliders[i].enabled = solid;
            }
            for (int i = 0; i < budModels.Length; i++)
            {
                budModels[i].localScale = Vector3.one * Mathf.Max(0.02f, Woken ? 1.15f * (1f - bloom) : 0.35f);
                budModels[i].position = budRest[i] + Vector3.up * (Woken ? 0.15f : -0.25f);
            }
            Cue.Glow(budGlow, Woken ? Cue.Caleane * (1.1f * (1f - bloom)) : IsStarted ? Cue.Caleane * (0.25f * Cue.Breath()) : Color.black);
            water.surfaceY = y;
            water.enabled = Level > Caught;
        }

        protected override void OnForceComplete()
        {
            Broken = Woken = Risen = true;
            dam.available = buds.relevant = false;
            Level = bloom = gateK = flowK = 1f;
            foreach (var b in boulders) b.gameObject.SetActive(false);
            foreach (var c in corollas) c.Kept = true;
            Cue.Show(jet, true);
            Cue.Show(stream, true);
            Apply();
        }

        // ------------------------------------------------------------------ bots et indices

        static readonly CharacterId[] Keepers = { CharacterId.Calea, CharacterId.Caleon, CharacterId.Caleo, CharacterId.Caleane };
        public override bool WantsReveal => Broken && !Woken;

        /// <summary>Corolle confiée à ce bot : les frères disponibles se partagent celles qu'aucun humain ne tient.</summary>
        TreadFlower Post(ChameleonCharacter bot)
        {
            int rank = 0;
            foreach (var id in Keepers)
            {
                var c = ChameleonCharacter.Find(id);
                if (!c || c.IsHuman || id == CharacterId.Caleane && !Woken) continue;
                if (c == bot) break;
                rank++;
            }
            foreach (var f in corollas)
                if (!(f.Presser && f.Presser.IsHuman) && rank-- == 0) return f;
            return null;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (Risen) return DefaultOrder(bot);
            if (!Broken && bot.Id == CharacterId.Caleo) return BotOrder.Power(caleoStand.position, dam.transform.position, "brise le bouchon");
            if (Broken && !Woken && bot.Id == CharacterId.Caleane) return BotOrder.Power(revealStand.position, buds.transform.position, "réveille les nénuphars");
            var post = Broken ? Post(bot) : null;
            if (post) return BotOrder.Stay(post.transform.position, pool.position, "tient la corolle");
            return BotOrder.Wait(revealStand.position + Formation(bot), pool.position, "attend l'eau");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (Risen) return null;
            if (!Broken) return "Caléo : l'eau dort derrière les rochers fendus.";
            return Woken ? "Tenez les deux corolles ensemble !" : "Caléane : quelque chose dort au fond du bassin.";
        }
    }
}
