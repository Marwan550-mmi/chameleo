using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level02
{
    /// <summary>Palier final — La Source des couleurs : le groupe réuni, victoire, arc-en-ciel, puis transition vers la map 3.</summary>
    public class RainbowFinale : PuzzleZone
    {
        public Transform source;
        public Transform[] socles = new Transform[4];
        public float gatherRadius = 8f;
        public Renderer[] sourceRenderers = new Renderer[0];
        public Material coloredMaterial;
        public Transform rainbow;
        public Light[] finaleLights = new Light[0];
        public Volume colorVolume;
        public float rainbowRise = 9f, duration = 8f;

        public bool FinaleStarted { get; private set; }
        public float RainbowProgress { get; private set; }

        void Start()
        {
            if (rainbow) rainbow.gameObject.SetActive(false);
            if (colorVolume) colorVolume.weight = 0f;
        }

        protected override void Update()
        {
            if (!IsStarted || FinaleStarted) return;
            int n = 0, active = 0;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsRespawning) continue;
                active++;
                Vector3 d = c.Feet - source.position;
                d.y = 0f;
                if (d.magnitude <= gatherRadius && c.State == CharacterState.Normal) n++;
            }
            if (active > 0 && n == active) StartCoroutine(Finale());
        }

        IEnumerator Finale()
        {
            FinaleStarted = true;
            NotificationCenter.Post(NoticeKind.Success, "Toute la famille est réunie !", UITheme.Gold);
            var party = new List<ChameleonCharacter>(ChameleonCharacter.All);
            var starts = new List<Vector3>();
            foreach (var c in party) { c.InputLocked = true; c.ForceState(CharacterState.Scripted, this); starts.Add(c.Feet); }
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 1.6f);
                for (int i = 0; i < party.Count; i++)
                {
                    var c = party[i];
                    int s = (int)c.Id;
                    Vector3 goal = s < socles.Length && socles[s] ? socles[s].position : starts[i];
                    c.MoveExternal(Vector3.Lerp(starts[i], goal, k), false);
                    c.FaceTowards(source.position);
                }
                yield return null;
            }
            foreach (var c in party) { c.Visual.PlayVictory(duration + 6f); FxFactory.Burst(FxKind.Confetti, c.Center, c.Definition.color, 1f); }
            if (coloredMaterial) foreach (var r in sourceRenderers) if (r) r.sharedMaterial = coloredMaterial;
            AudioManager.PlayMusic(ProceduralAudio.VictoryMusic(), false);
            FxFactory.Burst(FxKind.Confetti, source.position + Vector3.up, Color.white, 2f);
            if (rainbow) rainbow.gameObject.SetActive(true);
            Vector3 rainbowEnd = rainbow ? rainbow.position : Vector3.zero;
            Vector3 rainbowStart = rainbowEnd - Vector3.up * rainbowRise;
            var lightStart = new float[finaleLights.Length];
            for (int i = 0; i < finaleLights.Length; i++) lightStart[i] = finaleLights[i] ? finaleLights[i].intensity : 0f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                RainbowProgress = k;
                if (rainbow)
                {
                    rainbow.position = Vector3.Lerp(rainbowStart, rainbowEnd, k);
                    rainbow.localScale = Vector3.one * Mathf.Lerp(0.15f, 1f, Mathf.Sqrt(k));
                }
                for (int i = 0; i < finaleLights.Length; i++) if (finaleLights[i]) finaleLights[i].intensity = Mathf.Lerp(lightStart[i], lightStart[i] * 1.25f + 0.4f, k);   // éclat sans surexposition
                if (colorVolume) colorVolume.weight = k;
                if (Random.value < Time.deltaTime * 3f)
                    FxFactory.Burst(FxKind.Sparkle, source.position + Random.insideUnitSphere * 5f + Vector3.up * 3f, Color.HSVToRGB(Random.value, 0.6f, 1f), 1.5f);
                yield return null;
            }
            RainbowProgress = 1f;
            Complete();
            if (LevelDirector.Current) LevelDirector.Current.FinishLevel();
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            int s = (int)bot.Id;
            var p = s < socles.Length && socles[s] ? socles[s].position : source.position + Formation(bot) * 2f;
            return BotOrder.MoveTo(p, 0.8f, note: "rejoint la Source");
        }

        public override string HintFor(ChameleonCharacter c) => FinaleStarted ? null : "Retrouvez-vous tous autour de la Source des couleurs.";
    }
}
