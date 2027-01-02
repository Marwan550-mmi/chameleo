using System;
using System.Collections;
using System.Collections.Generic;
using Chameleo.Canopee;
using Chameleo.Level02;
using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>
    /// Finale, « L'œil de l'orage ». Chacun tire la corde de sa couleur avec la langue : sa voile se déploie. Les quatre voiles ouvertes, le
    /// cœur du vent s'éveille, les caméléons fusionnent, et l'orage s'ouvre sur l'aurore.
    /// </summary>
    public class FinaleArchipel : RainbowFinale
    {
        public Transform arena, heart;
        public Transform[] sails = Array.Empty<Transform>();
        public Poignee[] handles = Array.Empty<Poignee>();
        [Tooltip("Mosaïque du sol : un quartier par couleur, qui s'allume à mesure que sa voile se tend")] public Transform[] mosaic = Array.Empty<Transform>();
        Renderer[][] tiles;
        public Transform lastRainbow;
        [Tooltip("Un grand ruban de vent par voile : ils s'enroulent autour de l'œil")] public RubanDeVent[] swirls = Array.Empty<RubanDeVent>();

        const float OpenTime = 2.6f, FurlTime = 7f, Furled = 0.08f, PullReach = 2.6f;

        readonly float[] open = new float[4];
        readonly bool[] set = new bool[4];
        Vector3[] sailSize;
        Renderer[] heartGlow;
        Vector3 heartRest;
        Light warm;

        public int SailsOpen { get { int n = 0; foreach (bool s in set) if (s) n++; return n; } }
        public override int StepsDone => SailsOpen;
        protected override bool MayStart => SailsOpen >= sails.Length;

        void Awake()
        {
            sailSize = Array.ConvertAll(sails, s => s.localScale);
            tiles = Array.ConvertAll(mosaic, m => m.GetComponentsInChildren<Renderer>(true));
            heartGlow = heart.GetComponentsInChildren<Renderer>(true);
            heartRest = heart.position;
            if (lastRainbow) lastRainbow.gameObject.SetActive(false);
            for (int i = 0; i < sails.Length; i++) Shape(i);
            warm = new GameObject("Lumiere_De_La_Fusion").AddComponent<Light>();          // à contre-jour, le héros réuni serait une ombre : on l'éclaire de face
            warm.transform.SetParent(transform, false);
            warm.transform.position = arena.position + new Vector3(-3f, 6.5f, -8.5f);
            warm.type = LightType.Spot;                          // un projecteur côté caméra, qui suit le héros
            warm.spotAngle = 58f;
            warm.innerSpotAngle = 30f;
            warm.range = 26f;
            warm.color = new Color(1f, 0.86f, 0.68f);
            warm.intensity = 0f;
            warm.enabled = false;
        }

        /// <summary>Le ruban part de sa voile, tourne autour de l'œil et monte vers le ciel.</summary>
        void Swirl(int i)
        {
            if (i >= swirls.Length || !swirls[i]) return;
            Vector3 c = arena.position, from = sails[i].position - c;
            float a0 = Mathf.Atan2(from.z, from.x), way = i < 2 ? 1f : -1f;
            var path = new Vector3[46];
            for (int k = 0; k < path.Length; k++)
            {
                float t = k / (path.Length - 1f), a = a0 + way * t * 5.4f, r = Mathf.Lerp(11.5f, 6.5f, t);
                path[k] = c + new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(5.5f, 15f, t) + 0.7f * Mathf.Sin(a * 2f + i), Mathf.Sin(a) * r);
            }
            swirls[i].width = 0.6f;
            swirls[i].unroll = 2.4f;
            swirls[i].color = Color.Lerp(Cue.Of((CharacterId)i), new Color(1f, 0.9f, 0.7f), 0.25f);
            swirls[i].Trace(path);
            swirls[i].Shown = true;
        }

        protected override void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < sails.Length; i++)
            {
                handles[i].available = IsStarted && !set[i] && !FinaleStarted;
                if (!set[i] && IsStarted)
                {
                    bool held = handles[i].IsHeld;
                    open[i] = Mathf.Clamp01(open[i] + (held ? dt / OpenTime : -dt / FurlTime));
                    if (open[i] >= 1f) Set(i);
                }
                Shape(i);
            }
            float k = SailsOpen / 4f;
            heart.Rotate(0f, (20f + 260f * k) * dt, 0f, Space.World);
            heart.position = heartRest + Vector3.up * (0.25f * k + 0.12f * Mathf.Sin(Time.time * 1.6f));
            Cue.Glow(heartGlow, new Color(1f, 0.85f, 0.5f) * (k * (1f + 0.5f * Cue.Breath(3f))));
            bool lit = fusion && FusionCinematic.Playing == fusion && FusionCinematic.Current >= FusionCinematic.Step.Birth;
            warm.intensity = Mathf.MoveTowards(warm.intensity, lit ? 130f : 0f, dt * 110f);
            warm.enabled = warm.intensity > 0.01f;
            if (warm.enabled && fusion && fusion.creature && Camera.main)
            {
                Vector3 hero = fusion.creature.transform.position + Vector3.up * 1.6f, toCam = Camera.main.transform.position - hero;
                toCam.y = 0f;
                warm.transform.position = hero + toCam.normalized * 7f + Vector3.up * 4.5f;
                warm.transform.rotation = Quaternion.LookRotation(hero - warm.transform.position);
            }
            base.Update();
            if (FusionCinematic.Playing == fusion && FusionCinematic.Current >= FusionCinematic.Step.Birth && heart.gameObject.activeSelf) heart.gameObject.SetActive(false);
        }

        void Shape(int i)
        {
            float s = Mathf.Lerp(Furled, 1f, Cue.Smooth(open[i]));
            float breeze = set[i] ? 1f + 0.03f * Mathf.Sin(Time.time * 2.2f + i) : 1f;
            if (i < tiles.Length) Cue.Glow(tiles[i], Cue.Of((CharacterId)i) * (open[i] * (set[i] ? 1.15f + 0.2f * Cue.Breath(2.4f) : 0.8f)));
            sails[i].localScale = Vector3.Scale(sailSize[i], new Vector3(Mathf.Lerp(0.5f, 1f, open[i]) * breeze, s, 1f));
        }

        void Set(int i)
        {
            set[i] = true;
            var who = handles[i].Holder;
            handles[i].available = false;
            if (who) { who.Tongue.Detach(); AffectionGauge.Add(3f, who); }
            Color own = Cue.Of((CharacterId)i);
            AudioManager.Play(Sfx.Success, sails[i].position);
            AudioManager.Play(Sfx.Zip, sails[i].position, 0.7f);
            FxFactory.Burst(FxKind.Confetti, sails[i].position + Vector3.down * 2f, own, 1.6f);
            FxFactory.Pulse(arena.position + Vector3.up * 0.05f, 12f, own);
            Swirl(i);
            GroupCamera.Shake(0.08f, 0.3f);
            if (AmbianceArchipel.Main) AmbianceArchipel.Main.Flash(1f);
        }

        // ------------------------------------------------------------------ après la fusion

        protected override IEnumerator AfterFusion(List<ChameleonCharacter> party)
        {
            Vector3 c = arena.position;
            if (AmbianceArchipel.Main) AmbianceArchipel.Main.Dawn = 1f;
            AudioManager.Play(Sfx.Launch, c);
            float side = Camera.main && Camera.main.transform.position.x < c.x ? -1f : 1f;
            fusion.Film((2f, c + new Vector3(8f * side, 3.5f, -15f), c + new Vector3(0f, 4.5f, 6f), 48f),
                        (4.6f, c + new Vector3(3f * side, 2.2f, -21f), c + new Vector3(0f, 7.5f, 12f), 54f));
            yield return Breeze(c);
            yield return Part(party);
            if (lastRainbow) StartCoroutine(RaiseRainbow());
            fusion.Film((2.8f, c + new Vector3(0f, 3.4f, -23f), c + new Vector3(0f, 7f, 8f), 54f),
                        (7.4f, c + new Vector3(0f, 19f, -40f), c + new Vector3(0f, 1.5f, 22f), 50f));              // la caméra s'envole : l'île, l'arc-en-ciel et la mer de nuages
            yield return new WaitForSeconds(3.2f);
            foreach (var p in party) FxFactory.Burst(FxKind.Confetti, p.Center, p.Definition.color, 1f);
            yield return new WaitForSeconds(4.6f);
            fusion.Overlay.ShowBars(false);
            fusion.Film((2.6f, c + new Vector3(0f, 2.2f, -15f), c + new Vector3(0f, 0.6f, 5f), 52f));
        }

        /// <summary>Un grand souffle balaie l'île, des pétales et des étincelles de couleur s'envolent pendant que l'orage s'ouvre.</summary>
        IEnumerator Breeze(Vector3 c)
        {
            float next = 0f;
            yield return Cue.Over(5f, k =>
            {
                if (Time.time < next) return;
                next = Time.time + 0.2f;
                Vector3 p = c + new Vector3(UnityEngine.Random.Range(-15f, 15f), UnityEngine.Random.Range(1f, 9f), UnityEngine.Random.Range(-4f, 13f));
                FxFactory.Burst(UnityEngine.Random.value < 0.6f ? FxKind.Leaves : FxKind.Sparkle, p, Color.HSVToRGB(UnityEngine.Random.value, 0.5f, 1f), 1.6f);
            });
        }

        /// <summary>La fusion se défait en douceur : les quatre se retrouvent côte à côte.</summary>
        IEnumerator Part(List<ChameleonCharacter> party)
        {
            var creature = fusion.creature;
            for (int i = 0; i < fusion.SpiritGlow.Length; i++) fusion.SpiritGlow[i] = 2f;
            creature.Play("magic_nova", 0.2f);
            yield return Cue.Over(1.1f, k => creature.SetReveal(1f - Cue.Smooth(k), k));
            for (int i = 0; i < fusion.SpiritGlow.Length; i++) fusion.SpiritGlow[i] = 0f;
            fusion.Overlay.Flash(0.35f, 0.6f);
            foreach (var c in party)
            {
                c.InputLocked = true;
                Vector3 place = arena.position + new Vector3(-3.3f + 2.2f * (int)c.Id, 0.05f, -4.5f);
                c.Teleport(place, Quaternion.LookRotation(Vector3.back));
                c.Visual.ClearCinematic();
                c.Visual.Appear();
                c.Visual.PlayVictory(20f);
                FxFactory.Burst(FxKind.Sparkle, place + Vector3.up, c.Definition.color, 1.8f);
            }
            AudioManager.Play(Sfx.PalierComplete, arena.position);
        }

        IEnumerator RaiseRainbow()
        {
            lastRainbow.gameObject.SetActive(true);
            Vector3 end = lastRainbow.position;
            yield return Cue.Over(3f, k =>
            {
                lastRainbow.position = end + Vector3.down * (rainbowRise * (1f - Cue.Smooth(k)));
                lastRainbow.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, Mathf.Sqrt(k));
            });
        }

        // ------------------------------------------------------------------ bots et indices

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            int i = (int)bot.Id;
            if (i >= handles.Length || set[i]) return BotOrder.MoveTo(socles[i].position, 0.8f, note: "rejoint le cœur du vent");
            Vector3 h = handles[i].transform.position, to = Vector3.ProjectOnPlane(arena.position - h, Vector3.up).normalized;
            return BotOrder.Hold(new Vector3(h.x, arena.position.y, h.z) + to * PullReach, handles[i], "tire sa corde");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (FinaleStarted || !c) return null;
            return set[(int)c.Id] ? "Ta voile est ouverte ! Attends les autres." : "Tire la corde de ta couleur avec la langue !";
        }
    }
}
