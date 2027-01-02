using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>L'archipel est la map 5, après la Canopée : choix des mondes à tous les formats, enchaînement jusqu'à la fin, maps 1 à 4 inchangées.</summary>
    public class Map5Tests
    {
        const string Map3 = "Niveau03_GrottesLumiere", Map4 = "Niveau04_Canopee", Map5 = "Niveau04_Archipel";

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            MapCatalog.Select(0);
            AffectionGauge.Reset();
            TestKit.Teardown();
            TestKit.RestoreScreen();
            if (GameSession.Instance) Object.Destroy(GameSession.Instance.gameObject);
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        /// <summary>L'écran comme le joueur le voit : le décor avec ses effets, puis l'interface par-dessus, sans effets. L'interface est rendue sur noir puis sur blanc pour retrouver sa transparence.</summary>
        static void ScreenPhoto(string name)
        {
            var cam = Camera.main;
            int w = Screen.width, h = Screen.height;
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).OrderBy(c => c.sortingOrder).ToArray();
            Color[] Take(Camera by, bool ui, Color back)
            {
                var target = new RenderTexture(w, h, 24);
                by.targetTexture = target;
                by.backgroundColor = back;
                foreach (var c in canvases)
                {
                    if (!ui) { c.enabled = false; continue; }
                    c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = by; c.planeDistance = 1f;
                }
                Canvas.ForceUpdateCanvases();
                by.Render();
                RenderTexture.active = target;
                var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = null;
                by.targetTexture = null;
                foreach (var c in canvases) { c.enabled = true; c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; }
                var px = shot.GetPixels();
                Object.Destroy(shot); Object.Destroy(target);
                return px;
            }
            var world = Take(cam, false, cam.backgroundColor);
            var go = new GameObject("Photo_Interface");
            go.transform.position = Vector3.down * 5000f;
            var flat = go.AddComponent<Camera>();
            flat.enabled = false; flat.clearFlags = CameraClearFlags.SolidColor; flat.farClipPlane = 5f; flat.nearClipPlane = 0.1f; flat.allowHDR = false;
            var dark = Take(flat, true, Color.black);
            var light = Take(flat, true, Color.white);
            Object.Destroy(go);
            for (int i = 0; i < world.Length; i++)
            {
                Color s = world[i].linear, b = dark[i].linear, l = light[i].linear;
                world[i] = new Color(s.r * Mathf.Clamp01(l.r - b.r) + b.r, s.g * Mathf.Clamp01(l.g - b.g) + b.g, s.b * Mathf.Clamp01(l.b - b.b) + b.b).gamma;
            }
            var all = new Texture2D(w, h, TextureFormat.RGB24, false);
            all.SetPixels(world);
            System.IO.Directory.CreateDirectory("Logs/Critique");
            System.IO.File.WriteAllBytes($"Logs/Critique/{name}.jpg", all.EncodeToJPG(90));
            Object.Destroy(all);
        }

        static Rect On(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        /// <summary>Cinq cartes entières, sans se recouvrir, textes complets dans leur carte ; ordinateur, télévision, tablette et téléphone couché.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Cinq_mondes_tiennent_a_l_ecran([Values("1920x1080", "1280x720", "1024x768", "2340x1080")] string format)
        {
            int w = int.Parse(format.Split('x')[0]), h = int.Parse(format.Split('x')[1]);
            yield return TestKit.TvScreen(w, h);
            SceneManager.LoadScene(MapCatalog.Home);
            yield return null;
            yield return TestKit.Wait(0.6f);
            var menu = Object.FindFirstObjectByType<TitleScreen>();
            menu.Go(TitleScreen.Page.Worlds);
            var bad = new SortedSet<string>();
            for (int on = 0; on < 5; on++)
            {
                MapCatalog.Select(on);
                yield return TestKit.Wait(0.9f);
                var cards = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Where(r => r.name.StartsWith("Monde_") && r.gameObject.activeInHierarchy).OrderBy(r => r.name).ToArray();
                Assert.AreEqual(5, cards.Length, "cinq mondes présentés");
                for (int i = 0; i < 5; i++)
                {
                    var a = On(cards[i]);
                    if (a.xMin < 0f || a.yMin < 0f || a.xMax > Screen.width || a.yMax > Screen.height) bad.Add($"carte {i + 1} coupée {a}");
                    if (i > 0 && On(cards[i - 1]).xMax > a.xMin) bad.Add($"cartes {i} et {i + 1} l'une sur l'autre");
                    TMP_Text above = null;
                    foreach (var t in cards[i].GetComponentsInChildren<TMP_Text>().Where(t => t.name == "Nom" || t.name == "Description" || t.name == "Paliers"))
                    {
                        t.ForceMeshUpdate();
                        var b = t.textBounds;
                        Vector3 lo = t.transform.TransformPoint(b.min), hi = t.transform.TransformPoint(b.max);
                        if (t.isTextTruncated || lo.x < a.xMin || hi.x > a.xMax || lo.y < a.yMin) bad.Add($"carte {i + 1}, {t.name} dépasse");
                        if (above && above.transform.TransformPoint(above.textBounds.min).y < hi.y - 1f) bad.Add($"carte {i + 1}, {above.name} touche {t.name}");
                        above = t;
                    }
                }
                if (on == 0 || on == 4)
                {
                    yield return TestKit.Wait(0.5f);
                    ScreenPhoto($"mondes_{format}_{on + 1}");
                }
            }
            Debug.Log($"MAP5 mondes {format} ({Screen.width}x{Screen.height}) : {(bad.Count == 0 ? "tout tient" : string.Join(" ; ", bad))}");
            Assert.IsEmpty(bad, string.Join("\n", bad));
            foreach (var m in MapCatalog.Maps)
            {
                var card = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).First(r => r.name.StartsWith("Monde_") && r.GetComponentsInChildren<TMP_Text>().Any(t => t.text == GameText.MapName(m.scene)));
                Assert.AreEqual($"{GameText.StepCount(m.scene) - 1} paliers", card.GetComponentsInChildren<TMP_Text>().First(t => t.name == "Paliers").text, $"{m.scene} : même compte qu'en jeu, sans la finale");
            }
        }

        /// <summary>Map 3 finie, la Canopée s'ouvre ; finie, l'archipel s'ouvre ; fini, retour à l'accueil. La jauge suit et atteint son maximum permis.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator De_la_map_3_a_la_fin_du_jeu()
        {
            yield return TestKit.TvScreen(1920, 1080);
            SceneManager.LoadScene(Map3);
            yield return null;
            foreach (var (here, after) in new[] { (Map3, Map4), (Map4, Map5), (Map5, MapCatalog.Home) })
            {
                yield return TestKit.WaitUntil(() => SceneManager.GetActiveScene().name == here && LevelDirector.Current && ChameleonCharacter.All.Count == 4, 60f);
                Assert.AreEqual(here, SceneManager.GetActiveScene().name);
                var dir = LevelDirector.Current;
                Assert.AreEqual(after, dir.NextScene);
                float came = AffectionGauge.Value;
                AffectionGauge.Add(5000f, null);
                Debug.Log($"MAP5 {here} : jauge {came:0} à l'arrivée, {AffectionGauge.Value:0} au plus haut");
                yield return TestKit.Wait(1f);
                dir.FinishLevel();
                yield return new WaitForSecondsRealtime(3.5f);
                TestKit.Photo($"map5_suite_{here}");
                string said = after == MapCatalog.Home ? "Retour à l'accueil" : GameText.MapName(after);
                Assert.IsTrue(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(t => t.text.Contains(said)), $"{here} annonce « {said} »");
                yield return TestKit.WaitUntil(() => SceneManager.GetActiveScene().name != here, 60f);
            }
            Assert.AreEqual(MapCatalog.Home, SceneManager.GetActiveScene().name, "la fin du jeu vient après la map 5");
        }

        /// <summary>Retour à l'accueil pendant que l'équipe rejoint les socles de la finale : aucune erreur (le moindre message d'erreur fait échouer l'essai).</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Quitter_pendant_la_finale_sans_erreur([Values("Niveau01_GrandeForet", "Niveau02_ChutesEmeraude")] string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var dir = LevelDirector.Current;
            dir.JumpToZone(dir.zones.Length - 1, true);
            yield return TestKit.WaitUntil(() => ChameleonCharacter.All.All(c => c.State == CharacterState.Scripted), 60f);
            Assert.IsTrue(ChameleonCharacter.All.All(c => c.State == CharacterState.Scripted), "la finale guide les quatre");
            yield return TestKit.Wait(0.4f);
            SceneManager.LoadScene(MapCatalog.Home);
            yield return null;
            yield return TestKit.Wait(1f);
            Assert.AreEqual(MapCatalog.Home, SceneManager.GetActiveScene().name);
        }

        /// <summary>Rien ne verrouille un monde : qui avait fini ou commencé la map 4 ouvre la map 5. Les adresses directes marchent toujours, les maps 1 à 4 gardent leur jauge.</summary>
        [Test]
        public void Anciennes_parties_et_reglages_des_maps_1_a_4()
        {
            MapCatalog.Select(4);
            Assert.AreEqual(Map5, MapCatalog.Current.scene, "map 5 choisissable d'emblée");
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(Map4) && Application.CanStreamedLevelBeLoaded(Map5));
            Assert.IsTrue(MapCatalog.SelectExtra("archipel"), "adresse directe de l'archipel");
            Assert.AreEqual(Map5, MapCatalog.Current.scene);
            MapCatalog.Select(0);
            Assert.IsNotNull(UIFactory.WorldSprite(Map5), "image du monde");
            var caps = new float[5];
            for (int i = 0; i < 5; i++)
            {
                AffectionGauge.BeginLevel(i, MapCatalog.Maps.Length);
                AffectionGauge.Add(5000f, null);
                caps[i] = AffectionGauge.Value;
            }
            var before = new float[4];
            AffectionGauge.Reset();
            for (int i = 0; i < 4; i++)
            {
                AffectionGauge.BeginLevel(i, 4);
                AffectionGauge.Add(5000f, null);
                before[i] = AffectionGauge.Value;
            }
            Assert.AreEqual(before, caps.Take(4).ToArray(), "plafonds des maps 1 à 4 inchangés");
            Assert.AreEqual(before[3], caps[4], "map 5 : comme la map 4, la réunion remplit le reste");
        }
    }
}
