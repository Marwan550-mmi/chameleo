using System;
using System.Collections;
using System.Collections.Generic;
using Chameleo.Level02;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Palier 5, « La Couronne ». Les quatre se réunissent autour de la graine de lumière et fusionnent ; leur lumière fait refleurir la
    /// Couronne, les couleurs redescendent dans les ruisseaux et l'arc-en-ciel se lève ; les quatre se retrouvent côte à côte.
    /// </summary>
    public class FinaleCouronne : RainbowFinale
    {
        public Transform arena, seed;
        public Transform[] buds = Array.Empty<Transform>(), blooms = Array.Empty<Transform>();
        public Renderer[] waters = Array.Empty<Renderer>();
        [Tooltip("Arc-en-ciel de la toute fin (pas celui de la fusion)")] public Transform lastRainbow;

        static readonly int RainbowId = Shader.PropertyToID("_Rainbow");
        static readonly Color Gold = new Color(1f, 0.85f, 0.45f);
        const float SeedOpens = 1.4f, Bloomed = 5f;

        Vector3[] bloomSize;

        void Awake()
        {
            bloomSize = Array.ConvertAll(blooms, b => b.localScale);
            foreach (var b in blooms) b.gameObject.SetActive(false);
            if (lastRainbow) lastRainbow.gameObject.SetActive(false);
        }

        protected override void Update()
        {
            base.Update();
            if (!seed || !seed.gameObject.activeSelf) return;
            seed.Rotate(0f, 12f * Time.deltaTime, 0f, Space.World);
            if (FusionCinematic.Playing != fusion || FusionCinematic.Current < FusionCinematic.Step.Birth) return;
            float k = (Time.time - FusionCinematic.StepStart) / SeedOpens;              // la graine s'ouvre : le caméléon arc-en-ciel en naît
            seed.localScale = Vector3.one * Mathf.Max(0.001f, 1f - Cue.Smooth(k));
            if (k >= 1f || FusionCinematic.Current > FusionCinematic.Step.Birth) seed.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ après la fusion

        protected override IEnumerator AfterFusion(List<ChameleonCharacter> party)
        {
            Debug.Log($"COURONNE elle refleurit t={Time.time:0.0}");
            Vector3 c = arena.position;
            AmbianceCanopee.Main.Dawn = 1f;
            float side = Camera.main && Camera.main.transform.position.x < c.x ? -1f : 1f;       // on reste du côté de son visage
            fusion.Film((1.8f, c + new Vector3(9f * side, 6f, -12f), c + new Vector3(0f, 2.5f, 3f), 44f),
                        (Bloomed + 1f, c + new Vector3(7.5f * side, 6f, -13.5f), c + new Vector3(0f, 2.8f, 3f), 46f));
            yield return Reflower(c);
            yield return Part(party);
            // de loin et de face : toute la Couronne en fleurs, l'arc-en-ciel au-dessus d'eux
            if (lastRainbow) StartCoroutine(RaiseRainbow());
            fusion.Film((3f, c + new Vector3(0f, 6.5f, -21f), c + new Vector3(0f, 6f, 6f), 50f));
            yield return new WaitForSeconds(3.4f);
            foreach (var p in party) FxFactory.Burst(FxKind.Confetti, p.Center, p.Definition.color, 1f);
            yield return new WaitForSeconds(1.2f);
            fusion.Overlay.ShowBars(false);
            // dernière image du jeu : le bilan couvre le bas, le titre le haut ; la famille tient entre les deux
            fusion.Film((2.6f, c + new Vector3(0f, 2.2f, -15f), c + new Vector3(0f, -0.3f, 5f), 50f));
        }

        /// <summary>Les six boutons s'ouvrent l'un après l'autre, les couleurs redescendent dans les ruisseaux, des pétales tombent.</summary>
        IEnumerator Reflower(Vector3 c)
        {
            float nextPetal = 0f;
            int open = 0;
            yield return Cue.Over(Bloomed, k =>
            {
                while (open < blooms.Length && k >= (open + 0.5f) / (blooms.Length + 1f)) Bloom(open++);
                Cue.Value(waters, RainbowId, Cue.Smooth(k));
                if (Time.time < nextPetal) return;
                nextPetal = Time.time + 0.22f;
                Vector3 p = c + Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * UnityEngine.Random.Range(3f, 14f);
                FxFactory.Burst(FxKind.Leaves, p + Vector3.up * UnityEngine.Random.Range(2f, 7f), Color.HSVToRGB(UnityEngine.Random.value, 0.45f, 1f), 1.6f);
            });
        }

        void Bloom(int i)
        {
            buds[i].gameObject.SetActive(false);
            blooms[i].gameObject.SetActive(true);
            FxFactory.Burst(FxKind.Sparkle, blooms[i].position + Vector3.up, Gold, 2.4f);
            AudioManager.Play(Sfx.Success, blooms[i].position, 0.6f);
            StartCoroutine(Cue.Over(0.9f, k => blooms[i].localScale = bloomSize[i] * Mathf.Max(0.02f, Cue.Pop(k))));
        }

        /// <summary>La fusion se défait en douceur : les quatre retrouvent leur corps, côte à côte.</summary>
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
                Vector3 place = arena.position + new Vector3(-3.3f + 2.2f * (int)c.Id, 0.05f, -3.5f);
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

        public override string HintFor(ChameleonCharacter c) => FinaleStarted ? null : "Réunissez-vous autour de la graine de lumière.";
    }
}
