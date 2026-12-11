using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chameleo.Level02;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Cinématique de la fin du niveau 4 : jauge à 100 %, fusion des quatre caméléons et naissance du caméléon arc-en-ciel, annonce de Venon.
    /// Les tests jouent la vraie finale avec les bots (dernier palier), au format de la télévision.
    /// </summary>
    public class FusionTests
    {
        const string Scene = "Niveau04_Canopee";
        static int FinaleIndex => LevelDirector.Current.zones.Length - 1;

        [UnityTearDown]
        public IEnumerator Restore()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            TestKit.RestoreScreen();
            if (GameSession.Instance) Object.Destroy(GameSession.Instance.gameObject);
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);      // pas de caméléons restants pour les tests suivants
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var left = SceneManager.GetSceneAt(i);
                if (left != empty && left.isLoaded) yield return SceneManager.UnloadSceneAsync(left);
            }
        }

        /// <summary>Niveau 4 à la finale, la jauge aussi haute que l'entraide le permet (jamais 100 %).</summary>
        static IEnumerator StartFinale(int width, int height, float gauge = 1000f)
        {
            TestKit.Setup();
            yield return TestKit.TvScreen(width, height);
            SceneManager.LoadScene(Scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && GroupCamera.Main, 30f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(FinaleIndex, true);
            AffectionGauge.Add(gauge, null);
        }

        // ------------------------------------------------------------------ jauge : 100 % seulement à la toute fin du niveau 4

        /// <summary>La jauge continue d'une map à l'autre, plafonnée par map ; recommencer une map rend sa valeur d'arrivée.</summary>
        [Test]
        public void Jauge_de_campagne_plafonnee_et_jamais_pleine_avant_la_reunion()
        {
            AffectionGauge.Reset();
            float last = 0f;
            for (int map = 0; map < 4; map++)
            {
                Assert.AreEqual(map == 0, AffectionGauge.BeginLevel(map, 4), "nouvelle partie seulement à la première map");
                Assert.AreEqual(last, AffectionGauge.Value, 0.001f, "la jauge continue");
                AffectionGauge.Add(5000f, null);
                Assert.AreEqual(24f * (map + 1), AffectionGauge.Value, 0.001f, $"plafond de la map {map + 1}");
                Assert.IsFalse(AffectionGauge.IsFull, "jamais pleine par l'entraide seule");
                Assert.IsFalse(AffectionGauge.BeginLevel(map, 4), "map recommencée : pas une nouvelle partie");
                Assert.AreEqual(last, AffectionGauge.Value, 0.001f, "valeur d'arrivée rendue");
                AffectionGauge.Add(5000f, null);
                last = AffectionGauge.Value;
            }
            AffectionGauge.CompleteByReunion();
            Assert.AreEqual(100f, AffectionGauge.Value, "les quatre réunis : 100 %");
            Assert.IsTrue(AffectionGauge.BeginLevel(0, 4), "retour à la map 1 : nouvelle partie");
            Assert.AreEqual(0f, AffectionGauge.Value);
            AffectionGauge.Reset();
        }

        /// <summary>Maps 1 à 3 : aucune cinématique de fusion dans la scène ; la map 1 finit par sa fin classique.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Aucune_fusion_avant_le_niveau_4()
        {
            TestKit.Setup();
            for (int i = 2; i >= 0; i--)
            {
                SceneManager.LoadScene(MapCatalog.Maps[i].scene);
                yield return null;
                yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 30f);
                Assert.IsEmpty(Object.FindObjectsByType<FusionCinematic>(FindObjectsInactive.Include, FindObjectsSortMode.None), MapCatalog.Maps[i].scene);
            }
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(FinaleIndex, true);
            AffectionGauge.Add(5000f, null);
            bool fusion = false;
            for (float t = 0f; t < 60f && !dir.LevelFinished; t += Time.deltaTime) { fusion |= FusionCinematic.Current != FusionCinematic.Step.None; yield return null; }
            Assert.IsTrue(dir.LevelFinished, "la map 1 se termine");
            Assert.IsFalse(fusion, "sans fusion");
            Assert.LessOrEqual(AffectionGauge.Value, 24f, "jauge au plafond de la map 1");
        }

        /// <summary>Niveau 4, jauge proche de 100 % : rien tant que les quatre ne sont pas réunis à la fin.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Jauge_proche_de_100_ne_declenche_rien_avant_la_reunion()
        {
            yield return StartFinale(1280, 720);
            var finale = (RainbowFinale)LevelDirector.Current.zones[FinaleIndex];
            finale.gatherRadius = 0.01f;
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                Assert.AreEqual(AffectionGauge.BeforeReunion, AffectionGauge.Value, 0.001f, "96 % au plus");
                Assert.AreEqual(FusionCinematic.Step.None, FusionCinematic.Current, "pas de fusion anticipée");
                yield return null;
            }
        }

        // ------------------------------------------------------------------ tests réels (suite complète)

        /// <summary>
        /// Partie réelle avec les bots : la cinématique enchaîne ses six phases dans l'ordre, la jauge ATTACHEMENT atteint 100 % une
        /// seule fois, pendant la réussite, reste affichée du début à la fin et finit pleine à l'écran, les quatre disparaissent ensemble (fusion simultanée), le caméléon arc-en-ciel apparaît
        /// entièrement, la map se termine, et la carte suivante démarre sans état résiduel (guide, cinématique, temps).
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Fusion_complete_a_100_puis_venon_et_fin_propre()
        {
            yield return StartFinale(1280, 720);
            var dir = LevelDirector.Current;
            var finale = (RainbowFinale)dir.zones[FinaleIndex];
            Assert.IsNotNull(finale.fusion, "la finale du niveau 4 a sa cinématique");
            bool guideBefore = CaleaGuide.Enabled;
            yield return GatherLikeInGame(finale, 4f);
            yield return TestKit.WaitUntil(() => finale.FinaleStarted, 60f);
            Assert.IsTrue(finale.FinaleStarted, "les bots rejoignent la source");
            yield return TestKit.WaitUntil(() => FusionCinematic.Current != FusionCinematic.Step.None, 5f);
            Assert.IsFalse(AffectionGauge.IsFull, "pas encore 100 % au premier instant");
            int fills = 0;
            GameEvents.AffectionChanged += v => { if (v >= AffectionGauge.Max) fills++; };
            var ambient = RenderSettings.ambientLight;
            var cine = FusionCinematic.Playing;
            Assert.IsNotNull(cine, "la cinématique joue");
            var seen = new List<FusionCinematic.Step>();
            float worstSpread = 0f, hiddenBox = 0f;
            int offscreen = 0;
            var view = Camera.main;
            float start = Time.time;
            while (!(dir.LevelFinished && FusionCinematic.Current == FusionCinematic.Step.Done) && Time.time - start < 60f)
            {
                var step = FusionCinematic.Current;
                if (seen.Count == 0 || seen[seen.Count - 1] != step) seen.Add(step);
                if (step > FusionCinematic.Step.Success) Assert.IsTrue(AffectionGauge.IsFull, $"100 % dès la fin de la réussite ({step})");
                var box = HUD.Current ? HUD.Current.AffectionBox : null;
                var group = box ? box.GetComponent<CanvasGroup>() : null;
                if (!box || !box.gameObject.activeInHierarchy || (group && group.alpha < 0.5f)) hiddenBox += Time.deltaTime;
                if ((step == FusionCinematic.Step.Success || step == FusionCinematic.Step.Call) && view)
                    foreach (var c in ChameleonCharacter.All)
                    {
                        if (!c || c.IsRespawning) continue;
                        var v = view.WorldToViewportPoint(c.Center);
                        if (v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) offscreen++;
                    }
                if (step == FusionCinematic.Step.Fusion)
                {
                    var scales = ChameleonCharacter.All.Select(c => c.Visual.CinematicScale).ToList();
                    worstSpread = Mathf.Max(worstSpread, scales.Max() - scales.Min());
                }
                yield return null;
            }
            if (seen.Count == 0 || seen[seen.Count - 1] != FusionCinematic.Current) seen.Add(FusionCinematic.Current);
            Debug.Log($"FUSION_TEST phases={string.Join(">", seen)} duree={Time.time - start:0.0}s ecart_echelles={worstSpread:0.000} jauge_cachee={hiddenBox:0.00}s hors_ecran={offscreen}");
            CollectionAssert.AreEqual(new[] { FusionCinematic.Step.Success, FusionCinematic.Step.Call, FusionCinematic.Step.Fusion,
                                              FusionCinematic.Step.Birth, FusionCinematic.Step.Reward, FusionCinematic.Step.Boss, FusionCinematic.Step.Done }, seen, "les six phases, dans l'ordre");
            Assert.Less(worstSpread, 0.02f, "les quatre fusionnent en même temps (aucun ne disparaît avant les autres)");
            Assert.AreEqual(0f, hiddenBox, 0.001f, "la jauge ATTACHEMENT reste affichée pendant toute la séquence");
            Assert.AreEqual(0, offscreen, "les quatre restent à l'écran pendant la réussite et le rassemblement");
            Assert.IsTrue(dir.LevelFinished, "la map se termine");
            Assert.AreEqual(1, fills, "100 % atteint une seule fois");
            Assert.AreEqual(ambient, RenderSettings.ambientLight, "la lumière revient après l'ombre de Venon");
            var creature = cine.creature;
            Assert.IsTrue(creature && creature.Visible, "le caméléon arc-en-ciel est visible à la fin");
            Assert.AreEqual(1f, creature.Skin.GetFloat("_Reveal"), 0.001f, "sa peau est entièrement révélée");
            Assert.Less(creature.Skin.GetFloat("_Glow"), 0.01f, "il n'est plus de la lumière pure");
            Assert.AreEqual(1f, Time.timeScale, "le temps n'est pas figé");
            Assert.IsTrue(cine.Gauge.Full, "la jauge affichée se remplit en entier à la fin");
            Assert.AreEqual(1f, cine.Gauge.Shown, 0.001f, "jauge pleine à l'écran");

            string next = dir.NextScene;
            Assert.IsFalse(string.IsNullOrEmpty(next), "une suite existe après la dernière map");
            SceneManager.LoadScene(next);
            yield return TestKit.WaitUntil(() => SceneManager.GetActiveScene().name == next, 30f);
            yield return null;
            Assert.IsNull(FusionCinematic.Playing, "aucune cinématique ne reste active");
            Assert.AreEqual(FusionCinematic.Step.None, FusionCinematic.Current, "phase remise à zéro");
            Assert.AreEqual(guideBefore, CaleaGuide.Enabled, "le guide retrouve son état");
        }

        /// <summary>
        /// Équipe dispersée tout autour de la source (devant, derrière le cristal, sur les côtés, loin et près) : chacun rejoint sa
        /// place au pied du cristal par son propre côté, sans traverser le socle, et la naissance a bien lieu.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Fusion_equipe_dispersee_chacun_rejoint_sa_place()
        {
            yield return StartFinale(1280, 720);
            var dir = LevelDirector.Current;
            var finale = (RainbowFinale)dir.zones[FinaleIndex];
            Vector3 heart = finale.source.position;
            float radius = finale.gatherRadius;
            finale.gatherRadius = 0.01f;
            yield return TestKit.Wait(3f);
            var spots = new[] { new Vector3(-6.5f, 0f, -3f), new Vector3(5.5f, 0f, 4f), new Vector3(0.5f, 0f, 6.5f), new Vector3(-2.5f, 0f, -2.6f) };
            int k = 0;
            foreach (var c in ChameleonCharacter.All)
            {
                Vector3 p = heart + spots[k++ % spots.Length];
                if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out var hit, 12f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) p = hit.point;
                c.Teleport(p, Quaternion.LookRotation(heart - p));
            }
            yield return null;
            finale.gatherRadius = radius;
            yield return TestKit.WaitUntil(() => finale.FinaleStarted, 20f);
            Assert.IsTrue(finale.FinaleStarted, "la finale démarre avec l'équipe dispersée");
            var cine = FusionCinematic.Playing;
            Assert.IsNotNull(cine, "la cinématique joue");
            float closest = float.MaxValue;
            yield return TestKit.WaitUntil(() => FusionCinematic.Current == FusionCinematic.Step.Call, 10f);
            while (FusionCinematic.Current == FusionCinematic.Step.Call)
            {
                foreach (var c in ChameleonCharacter.All)
                {
                    Vector3 d = c.Feet - heart;
                    d.y = 0f;
                    closest = Mathf.Min(closest, d.magnitude);
                }
                yield return null;
            }
            var places = ChameleonCharacter.All.Select(c => { Vector3 d = c.Feet - heart; d.y = 0f; return d; }).ToList();
            float minGap = float.MaxValue;
            for (int i = 0; i < places.Count; i++)
                for (int j = i + 1; j < places.Count; j++) minGap = Mathf.Min(minGap, Vector3.Distance(places[i], places[j]));
            Debug.Log($"FUSION_TEST dispersion plus_proche_du_coeur={closest:0.00} ecart_min={minGap:0.00} rayons={string.Join(",", places.Select(p => p.magnitude.ToString("0.00")))}");
            Assert.GreaterOrEqual(closest, 1.6f, "personne ne traverse le socle du cristal");
            foreach (var p in places) Assert.AreEqual(cine.meetRadius, p.magnitude, 0.35f, "chacun est au pied du cristal, sur le cercle de rencontre");
            Assert.Greater(minGap, 1.5f, "chacun a sa place (pas deux au même endroit)");
            yield return TestKit.WaitUntil(() => dir.LevelFinished, 40f);
            Assert.IsTrue(dir.LevelFinished, "la map se termine");
            Assert.IsTrue(cine.creature && cine.creature.Visible, "le caméléon arc-en-ciel est né");
        }

        // ------------------------------------------------------------------ captures (diagnostic, hors suite complète)

        static string CaptureDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/Fusion"));

        static IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            Directory.CreateDirectory(CaptureDir);
            File.WriteAllBytes(Path.Combine(CaptureDir, name + ".png"), tex.EncodeToPNG());
            Debug.Log($"FUSION_CAPTURE {name} {tex.width}x{tex.height}");
            Object.Destroy(tex);
        }

        /// <summary>
        /// Comme en partie : l'équipe arrive dans la clairière et la caméra de jeu la cadre déjà quand tout le monde est réuni (le point
        /// de reprise du palier 8 est dans le cercle de la source : sans cette attente, la finale démarrerait avant que la caméra arrive).
        /// </summary>
        static IEnumerator GatherLikeInGame(RainbowFinale finale, float settle)
        {
            float radius = finale.gatherRadius;
            finale.gatherRadius = 0.01f;
            yield return TestKit.Wait(settle);
            finale.gatherRadius = radius;
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator Diag_Fusion_captures([Values("16x9", "4x3", "21x9")] string format)
        {
            int w = format == "16x9" ? 1280 : format == "4x3" ? 1024 : 1680;
            int h = format == "4x3" ? 768 : 720;
            yield return StartFinale(w, h);
            var dir = LevelDirector.Current;
            var finale = (RainbowFinale)dir.zones[FinaleIndex];
            yield return GatherLikeInGame(finale, 6f);
            if (format == "16x9") yield return Layout(finale);
            Time.captureFramerate = 30;                       // temps de jeu fixe par image : les captures tombent au bon moment
            yield return TestKit.WaitUntil(() => finale.FinaleStarted, 60f);
            Assert.IsTrue(finale.FinaleStarted, "les bots rejoignent la source");
            var shots = new (FusionCinematic.Step step, float at)[]
            {
                (FusionCinematic.Step.Success, 0.1f), (FusionCinematic.Step.Success, 1.6f),
                (FusionCinematic.Step.Call, 1.0f), (FusionCinematic.Step.Call, 2.4f), (FusionCinematic.Step.Call, 3.3f),
                (FusionCinematic.Step.Fusion, 0.8f), (FusionCinematic.Step.Fusion, 1.8f), (FusionCinematic.Step.Fusion, 2.6f), (FusionCinematic.Step.Fusion, 3.5f), (FusionCinematic.Step.Fusion, 3.95f),
                (FusionCinematic.Step.Birth, 0.1f), (FusionCinematic.Step.Birth, 0.4f), (FusionCinematic.Step.Birth, 0.7f), (FusionCinematic.Step.Birth, 1.4f), (FusionCinematic.Step.Birth, 2.2f), (FusionCinematic.Step.Birth, 3.2f),
                (FusionCinematic.Step.Reward, 0.6f), (FusionCinematic.Step.Reward, 1.4f), (FusionCinematic.Step.Reward, 2.4f), (FusionCinematic.Step.Reward, 4.0f),
                (FusionCinematic.Step.Boss, 1.2f), (FusionCinematic.Step.Boss, 2.4f), (FusionCinematic.Step.Boss, 3.8f), (FusionCinematic.Step.Boss, 5.0f), (FusionCinematic.Step.Boss, 6.3f),
            };
            int index = 0;
            foreach (var shot in shots)
            {
                yield return TestKit.WaitUntil(() => (int)FusionCinematic.Current > (int)shot.step
                                                     || (FusionCinematic.Current == shot.step && Time.time - FusionCinematic.StepStart >= shot.at), 40f);
                yield return Capture($"{format}_{index++:00}_{shot.step}_{shot.at:0.0}");
            }
            yield return TestKit.WaitUntil(() => dir.LevelFinished, 20f);
            float done = Time.time;
            yield return TestKit.WaitUntil(() => Time.time - done > 2.5f, 10f);
            yield return Capture($"{format}_{index++:00}_Victoire");
            yield return TestKit.WaitUntil(() => Time.time - done > 6f, 10f);
            yield return Capture($"{format}_{index++:00}_Victoire_6s");
            Assert.IsTrue(dir.LevelFinished, "la map se termine après la cinématique");
        }

        /// <summary>Géométrie de la clairière (journal) et vue de dessus, pour placer le point de rencontre.</summary>
        static IEnumerator Layout(RainbowFinale finale)
        {
            Vector3 c = finale.source.position;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                var b = r.bounds;
                Vector3 d = b.center - c;
                d.y = 0f;
                if (d.magnitude > 12f || b.size.magnitude > 40f || b.size.y < 0.15f) continue;
                Debug.Log($"FUSION_DECOR {r.name} centre={b.center - c} taille={b.size}");
            }
            foreach (var ch in ChameleonCharacter.All) Debug.Log($"FUSION_EQUIPE {ch.DisplayName} {ch.Feet - c}");
            var go = new GameObject("Vue_Dessus");
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 11f;
            cam.transform.SetPositionAndRotation(c + Vector3.up * 40f, Quaternion.Euler(90f, 0f, 0f));
            cam.farClipPlane = 80f;
            var rt = new RenderTexture(900, 900, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(900, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 900, 900), 0, 0);
            RenderTexture.active = null;
            Directory.CreateDirectory(CaptureDir);
            File.WriteAllBytes(Path.Combine(CaptureDir, "vue_dessus.png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.Destroy(go);
            rt.Release();
            Object.Destroy(tex);
            yield return null;
        }
    }
}
