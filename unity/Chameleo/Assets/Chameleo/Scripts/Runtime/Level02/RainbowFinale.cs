using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level02
{
    /// <summary>
    /// Palier final — le groupe réuni, victoire, arc-en-ciel, puis transition vers la map suivante. Refonte de décembre 2026 : une
    /// mise en scène propre à chaque map (feuilles dorées de la forêt, embruns et bulles des chutes, ondes de lumière de la grotte,
    /// feuilles d'automne et étincelles d'or de la canopée), et les éclats de couleur trouvés rejoignent la source en tournoyant.
    /// </summary>
    public class RainbowFinale : PuzzleZone
    {
        public enum Staging { Forest, Falls, Cave, Canopy }
        [Tooltip("Mise en scène propre à la map")] public Staging staging = Staging.Falls;

        public Transform source;
        public Transform[] socles = new Transform[4];
        public float gatherRadius = 8f;
        public Renderer[] sourceRenderers = new Renderer[0];
        public Material coloredMaterial;
        public Transform rainbow;
        public Light[] finaleLights = new Light[0];
        public Volume colorVolume;
        public float rainbowRise = 9f, duration = 8f;
        [Tooltip("Cinématique de fusion des quatre caméléons (dernière map seulement) ; vide : finale classique")] public FusionCinematic fusion;

        /// <summary>L'arc-en-ciel se dresse derrière la source : à l'écran de victoire, la caméra se couche pour le faire entrer dans l'image.</summary>
        public bool ShowsRainbow => staging == Staging.Falls && rainbow && rainbow.gameObject.activeInHierarchy;

        public bool FinaleStarted { get; private set; }
        public float RainbowProgress { get; private set; }

        protected virtual void Start()
        {
            if (rainbow) rainbow.gameObject.SetActive(false);
            if (colorVolume) colorVolume.weight = 0f;
            StartCoroutine(ProceduralAudio.PrepareVictoryMusic());   // calculée pendant le jeu, prête pour la victoire (pas d'image figée)
        }

        protected override void Update()
        {
            if (!IsStarted || FinaleStarted) return;
            int n = 0, active = 0;
            foreach (var c in ChameleonCharacter.All)
            {
                active++;                                                 // celui qui réapparaît compte : on l'attend, la famille est au complet
                if (c.IsRespawning) continue;
                Vector3 d = c.Feet - source.position;
                d.y = 0f;
                if (d.magnitude <= gatherRadius && c.State == CharacterState.Normal) n++;
            }
            // la fusion attend ses sons (calculés par tranches) : jamais de calcul pendant la cinématique, même si l'équipe arrive très vite
            if (active > 0 && n == active && (!fusion || fusion.Ready) && MayStart) StartCoroutine(Finale());
        }

        /// <summary>Condition propre à une map, une fois la famille réunie (map 3 : chacun sur son socle).</summary>
        protected virtual bool MayStart => true;

        /// <summary>Suite propre à une map, entre la fusion et l'écran de victoire (map 4 : la Couronne refleurit). Elle retire les bandes de cinéma.</summary>
        protected virtual IEnumerator AfterFusion(List<ChameleonCharacter> party)
        {
            fusion.Overlay.ShowBars(false);
            yield break;
        }

        IEnumerator Finale()
        {
            FinaleStarted = true;
            var party = new List<ChameleonCharacter>(ChameleonCharacter.All);
            foreach (var c in party) { c.InputLocked = true; c.ForceState(CharacterState.Scripted, this); }
            // fin du niveau 4 : les quatre réunis complètent la jauge (100 %), qui déclenche la fusion ; ailleurs, finale classique
            if (fusion)
            {
                yield return fusion.Play(this, party);
                yield return AfterFusion(party);
            }
            else
            {
                NotificationCenter.Post(NoticeKind.Success, "Toute la famille est réunie !", UITheme.Gold);
                yield return GatherOnSocles(party);
                foreach (var c in party) { c.Visual.PlayVictory(duration + 6f); FxFactory.Burst(FxKind.Confetti, c.Center, c.Definition.color, 1f); }
                yield return Celebrate(duration, true);
            }
            RainbowProgress = 1f;
            Complete();
            if (LevelDirector.Current) LevelDirector.Current.FinishLevel();
        }

        const float GatherSpeed = 4f, GatherMin = 1.6f, GatherMax = 4f;

        /// <summary>Chacun rejoint son socle en contournant le décor (autres socles, cœur de la Source, rochers), jamais au travers.</summary>
        IEnumerator GatherOnSocles(List<ChameleonCharacter> party)
        {
            var routes = new List<List<Vector3>>();
            var lengths = new List<float>();
            float longest = 0f;
            foreach (var c in party)
            {
                int s = (int)c.Id;
                Vector3 goal = s < socles.Length && socles[s] ? socles[s].position : c.Feet;
                var route = BodyPath.Route(c.Motor.Controller, c.Feet, goal);
                routes.Add(route);
                lengths.Add(BodyPath.Length(route));
                longest = Mathf.Max(longest, lengths[lengths.Count - 1]);
            }
            float duration = Mathf.Clamp(longest / GatherSpeed, GatherMin, GatherMax);
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                if (party.Exists(c => !c)) yield break;                       // on vient de quitter la map : plus personne à guider
                for (int i = 0; i < party.Count; i++)
                {
                    party[i].MoveExternal(BodyPath.Along(routes[i], k * lengths[i]), false);
                    party[i].FaceTowards(source.position);
                }
                yield return null;
            }
            for (int i = 0; i < party.Count; i++) party[i].MoveExternal(routes[i][routes[i].Count - 1], false);
        }

        /// <summary>
        /// La source se colore, l'arc-en-ciel se lève, les éclats trouvés tournoient (finale classique ; fin de la cinématique de fusion,
        /// qui a sa propre musique d'ouverture).
        /// </summary>
        public IEnumerator Celebrate(float length, bool music)
        {
            ColourSource();
            if (staging == Staging.Falls) SourceDesCouleurs.Pour(this);
            if (music) AudioManager.PlayMusic(ProceduralAudio.VictoryMusic(), false);
            FxFactory.Burst(FxKind.Confetti, source.position + Vector3.up, Color.white, 2f);
            GroupCamera.Shake(0.12f, 0.35f);
            var gems = ShardGems();
            if (rainbow) rainbow.gameObject.SetActive(true);
            Vector3 rainbowEnd = rainbow ? rainbow.position : Vector3.zero;
            float rainbowSize = 1f;
            if (ShowsRainbow) { rainbowEnd = source.position + new Vector3(0f, -0.6f, 10f); rainbowSize = 0.68f; }   // il entoure la Source au lieu de la dépasser hors de l'image
            Vector3 rainbowStart = rainbowEnd - Vector3.up * rainbowRise;
            var lightStart = new float[finaleLights.Length];
            for (int i = 0; i < finaleLights.Length; i++) lightStart[i] = finaleLights[i] ? finaleLights[i].intensity : 0f;
            for (float t = 0f; t < length; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / length);
                RainbowProgress = k;
                if (rainbow)
                {
                    rainbow.position = Vector3.Lerp(rainbowStart, rainbowEnd, k);
                    rainbow.localScale = Vector3.one * (rainbowSize * Mathf.Lerp(0.15f, 1f, Mathf.Sqrt(k)));
                }
                for (int i = 0; i < finaleLights.Length; i++) if (finaleLights[i]) finaleLights[i].intensity = Mathf.Lerp(lightStart[i], lightStart[i] * 1.25f + 0.4f, k);   // éclat sans surexposition
                if (colorVolume) colorVolume.weight = k;
                if (Random.value < Time.deltaTime * 3f)
                    FxFactory.Burst(FxKind.Sparkle, source.position + Random.insideUnitSphere * 5f + Vector3.up * 3f, Color.HSVToRGB(Random.value, 0.6f, 1f), 1.5f);
                Stage(t);
                OrbitGems(gems, t, k);
                yield return null;
            }
            foreach (var g in gems)
                if (g) { FxFactory.Burst(FxKind.Sparkle, g.position, Color.white, 1.4f); Destroy(g.gameObject); }
            RainbowProgress = 1f;
        }

        /// <summary>Le cristal prend sa couleur, son socle de pierre reste de pierre. Quand l'objet a deux matières, la première est le
        /// socle : on ne changeait qu'elle, et le cœur de la forêt restait gris au milieu de la fête.</summary>
        void ColourSource()
        {
            if (!coloredMaterial) return;
            foreach (var r in sourceRenderers)
            {
                if (!r) continue;
                var mats = r.sharedMaterials;
                for (int i = mats.Length > 1 ? 1 : 0; i < mats.Length; i++) mats[i] = coloredMaterial;
                r.sharedMaterials = mats;
            }
        }

        float nextStage;
        static readonly Color[] Family = { new Color(1f, 0.55f, 0.15f), new Color(0.25f, 0.55f, 1f), new Color(0.3f, 0.85f, 0.35f), new Color(0.7f, 0.42f, 1f) };

        /// <summary>Effets propres à la map pendant la montée de l'arc-en-ciel (environ trois par seconde).</summary>
        void Stage(float t)
        {
            if (t < nextStage) return;
            nextStage = t + 0.32f;
            Vector3 around = source.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(1.5f, gatherRadius);
            switch (staging)
            {
                case Staging.Forest:
                    FxFactory.Burst(FxKind.Leaves, around + Vector3.up * Random.Range(1f, 4f), Color.Lerp(new Color(0.55f, 0.85f, 0.3f), new Color(1f, 0.8f, 0.3f), Random.value), 1.3f);
                    break;
                case Staging.Falls:
                    FxFactory.Burst(FxKind.Bubbles, around + Vector3.up * 0.5f, new Color(0.75f, 0.95f, 1f), 1.4f);   // pas de brume : elle cachait l'équipe
                    break;
                case Staging.Cave:
                    if (Random.value < 0.4f) FxFactory.Pulse(source.position + Vector3.up * 0.05f, gatherRadius * Random.Range(0.6f, 1.1f), Family[Random.Range(0, 4)]);
                    else FxFactory.Burst(FxKind.Sparkle, around + Vector3.up * Random.Range(0.5f, 3f), Family[Random.Range(0, 4)], 1.2f);
                    break;
                default:
                    FxFactory.Burst(Random.value < 0.6f ? FxKind.Leaves : FxKind.Sparkle, around + Vector3.up * Random.Range(1.5f, 5f),
                                    Color.Lerp(new Color(1f, 0.55f, 0.2f), new Color(1f, 0.85f, 0.35f), Random.value), 1.3f);
                    break;
            }
        }

        /// <summary>Les éclats de couleur trouvés dans cette map, petites gemmes qui viennent tournoyer autour de la source.</summary>
        List<Transform> ShardGems()
        {
            var gems = new List<Transform>();
            int found = ColorShard.FoundHere;
            for (int i = 0; i < found; i++)
            {
                var go = new GameObject("Eclat_Finale_" + (i + 1), typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.transform.position = source.position + Vector3.up * 1.2f;
                go.transform.localScale = Vector3.one * 0.38f;
                go.GetComponent<MeshFilter>().sharedMesh = ColorShard.GemMesh;
                var m = new Material(MaterialLibrary.Lit(Color.white, 0.85f)) { name = "M_Eclat_Finale" };
                m.EnableKeyword("_EMISSION");
                go.GetComponent<MeshRenderer>().sharedMaterial = m;
                gems.Add(go.transform);
            }
            return gems;
        }

        void OrbitGems(List<Transform> gems, float t, float k)
        {
            for (int i = 0; i < gems.Count; i++)
            {
                var g = gems[i];
                if (!g) continue;
                float a = t * 1.6f + i * Mathf.PI * 2f / Mathf.Max(1, gems.Count);
                float r = Mathf.Lerp(0.5f, 3.2f, Mathf.Sqrt(k));
                g.position = source.position + new Vector3(Mathf.Cos(a) * r, 1.2f + k * 4.5f + Mathf.Sin(t * 3f + i) * 0.25f, Mathf.Sin(a) * r);
                g.rotation = Quaternion.Euler(0f, t * 140f, 0f);
                Color c = Color.HSVToRGB(Mathf.Repeat(t * 0.2f + i * 0.33f, 1f), 0.75f, 1f);
                var m = g.GetComponent<MeshRenderer>().sharedMaterial;
                m.SetColor("_BaseColor", c);
                m.SetColor("_EmissionColor", c * 1.6f);
            }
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
