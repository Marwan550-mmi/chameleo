using System;
using System.Collections;
using System.Collections.Generic;
using Chameleo.Canopee;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo.Archipel
{
    /// <summary>
    /// Étape 4, « Les moutons de nuage ». Le calme avant l'orage : on guide cinq petits nuages-moutons vers l'arche en marchant derrière
    /// eux ; chacun devient une marche du pont. Deux dorment, cachés : Caléane les réveille.
    /// </summary>
    public class Etape4Moutons : EtapeCiel
    {
        public Transform gate, waitSpot;
        [Tooltip("Voûte de l'arche : elle s'envole quand le pont est fini, la vue reste libre")] public Transform crown;
        public MoutonNuage[] sheep = Array.Empty<MoutonNuage>();
        public Transform[] steps = Array.Empty<Transform>();
        public Collider[] stepFloors = Array.Empty<Collider>();
        public NavMeshObstacle gap;

        const float GateRadius = 1.9f, Behind = 1.55f, AroundAt = 3.5f, BotsWait = 5f, CallAfter = 30f;
        const int BotsAtWork = 2;

        public int Done { get; private set; }
        public bool Open => Done >= steps.Length;
        public int Hidden { get { int n = 0; foreach (var s in sheep) if (s.State == MoutonNuage.Etat.Cache) n++; return n; } }
        public override int StepsDone => Done;
        public override bool WantsReveal => Hidden > 0;

        int promised;
        float flown;
        Vector3 crownRest;
        float lastDone, nextSparkle;
        Vector3[] stepSize;
        readonly Dictionary<ChameleonCharacter, MoutonNuage> minded = new Dictionary<ChameleonCharacter, MoutonNuage>();

        void Awake()
        {
            stepSize = Array.ConvertAll(steps, s => s.localScale);
            if (crown) crownRest = crown.position;
            for (int i = 0; i < steps.Length; i++) { steps[i].gameObject.SetActive(false); stepFloors[i].enabled = false; }
        }

        void Start()
        {
            foreach (var s in sheep)
            {
                if (!s.veil || IsComplete) continue;
                var it = s;
                s.State = MoutonNuage.Etat.Cache;
                s.Show(false);
                s.veil.Revealed += (d, by) => Wake(it, by);
            }
        }

        void Wake(MoutonNuage s, ChameleonCharacter by)
        {
            if (s.State != MoutonNuage.Etat.Cache) return;
            s.veil.relevant = false;
            s.State = MoutonNuage.Etat.Pre;
            s.Show(true);
            FxFactory.Burst(FxKind.Mist, s.transform.position + Vector3.up * 0.6f, Cue.Caleane, 1.2f);
            FxFactory.Burst(FxKind.Sparkle, s.transform.position + Vector3.up * 0.6f, Color.white, 1.2f);
            AudioManager.Play(Sfx.Reveal, s.transform.position, 0.7f);
            if (by) AffectionGauge.Add(1f, by);
        }

        protected override void Update()
        {
            float dt = Time.deltaTime, still = IsStarted && !Open ? Time.time - Mathf.Max(StartTime, lastDone) : 0f, call = Mathf.InverseLerp(CallAfter, CallAfter + 15f, still);
            if (still > CallAfter + 15f && Hidden > 0 && !Array.Exists(sheep, s => s.Roams || s.State == MoutonNuage.Etat.Saute))
            {
                lastDone = Time.time;
                Wake(Array.Find(sheep, s => s.State == MoutonNuage.Etat.Cache), null);          // personne ne les a trouvés : l'un d'eux s'éveille
            }
            foreach (var s in sheep)
            {
                if (!s.Roams) continue;
                s.Graze(gate, dt, call);
                if (IsStarted && !Open && promised < steps.Length && Cue.Flat(s.transform.position, gate.position) < GateRadius) Send(s);
            }
            if (Time.time > nextSparkle)
            {
                nextSparkle = Time.time + 1.6f;
                foreach (var s in sheep) if (s.State == MoutonNuage.Etat.Cache) 
                {
                    FxFactory.Burst(FxKind.Sparkle, s.transform.position + Vector3.up * 0.5f, Cue.Caleane, 0.5f);
                    FxFactory.Burst(FxKind.Mist, s.transform.position + Vector3.up * 0.3f, new Color(0.96f, 0.86f, 0.9f), 0.8f);       // une brume basse trahit les dormeurs
                }
            }
            for (int i = 0; i < Done && i < steps.Length; i++)
                steps[i].localScale = Vector3.MoveTowards(steps[i].localScale, stepSize[i], dt * 2.4f);
            FlyCrown(dt);
            base.Update();
        }

        /// <summary>La voûte, légère comme un nuage, monte en tournant et disparaît dans le ciel.</summary>
        void FlyCrown(float dt)
        {
            if (!Open || !crown || !crown.gameObject.activeSelf) return;
            if (flown == 0f) FxFactory.Burst(FxKind.Sparkle, crown.position, Cue.Caleane, 2.2f);
            flown = Mathf.MoveTowards(flown, 1f, dt / 2.2f);
            crown.position = crownRest + Vector3.up * (7.5f * flown * flown);
            crown.rotation = Quaternion.Euler(0f, 200f * flown * flown, 0f);
            crown.localScale = Vector3.one * (1f - Cue.Smooth(Mathf.InverseLerp(0.45f, 1f, flown)));
            if (flown >= 1f) crown.gameObject.SetActive(false);
        }

        void Send(MoutonNuage s)
        {
            int mine = promised++;
            var route = new List<Vector3>();
            for (int i = 0; i <= mine; i++) route.Add(steps[i].position);
            StartCoroutine(s.Become(gate.position, route, () => Settle(mine)));
        }

        void Settle(int i)
        {
            Done++;
            lastDone = Time.time;
            steps[i].gameObject.SetActive(true);
            steps[i].localScale = stepSize[i] * 0.3f;
            stepFloors[i].enabled = true;
            FxFactory.Pulse(gate.position + Vector3.up * 0.05f, 3f, Wind);
            if (!Open) return;
            if (gap) gap.enabled = false;
            Refine("Le pont de nuages est prêt : traversez !");
            AudioManager.Play(Sfx.Ring, gate.position);
        }

        protected override void OnForceComplete()
        {
            promised = Done = steps.Length;
            for (int i = 0; i < steps.Length; i++) { steps[i].gameObject.SetActive(true); steps[i].localScale = stepSize[i]; stepFloors[i].enabled = true; }
            foreach (var s in sheep) { s.State = MoutonNuage.Etat.Nuage; s.Show(false); }
            if (gap) gap.enabled = false;
            if (crown) crown.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ bots et indices

        MoutonNuage Mind(ChameleonCharacter bot)
        {
            if (minded.TryGetValue(bot, out var mine) && mine && mine.Roams) return mine;
            minded.Remove(bot);
            MoutonNuage best = null;
            float near = float.MaxValue;
            foreach (var s in sheep)
            {
                if (!s.Roams || minded.ContainsValue(s)) continue;
                float d = Cue.Flat(s.transform.position, bot.Feet) + 0.6f * Cue.Flat(s.transform.position, gate.position);
                if (d < near) { near = d; best = s; }
            }
            if (best) minded[bot] = best;
            return best;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (Open) return DefaultOrder(bot);
            if (bot.Id == CharacterId.Caleane && Hidden > 0)
            {
                foreach (var s in sheep)
                    if (s.State == MoutonNuage.Etat.Cache) return BotOrder.Power(waitSpot.position + (s.transform.position - waitSpot.position) * 0.55f, s.transform.position, "réveille un mouton");
            }
            Vector3 rest = waitSpot.position + Formation(bot) * 1.6f;
            int rank = 0;
            foreach (var c in ChameleonCharacter.All) if (c && !c.IsHuman && (int)c.Id < (int)bot.Id) rank++;
            bool idle = !bot.IsHuman && HasHuman && (rank >= BotsAtWork || Time.time - Mathf.Max(StartTime, lastDone) < BotsWait);      // on laisse les enfants mener le jeu
            var it = idle ? null : Mind(bot);
            if (!it) return BotOrder.Wait(rest, gate.position, "regarde les moutons");
            Vector3 p = it.transform.position, back = Vector3.ProjectOnPlane(p - gate.position, Vector3.up).normalized, at = Vector3.ProjectOnPlane(bot.Feet - p, Vector3.up);
            p.y = gate.position.y;
            if (Vector3.Dot(at.normalized, back) > 0.45f) return BotOrder.MoveTo(p + back * Behind, 0.15f, false, false, "pousse un mouton");
            Vector3 side = Vector3.Cross(Vector3.up, back);                                              // il contourne au large, sans l'effrayer
            if (Vector3.Dot(at, side) < 0f) side = -side;
            return BotOrder.MoveTo(p + side * AroundAt + back * 1.6f, 0.5f, false, false, "contourne un mouton");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (Open) return null;
            return Hidden > 0 && Done >= 2 ? "Caléane : des moutons dorment encore !" : "Marchez derrière eux, vers l'arche.";
        }
    }
}
