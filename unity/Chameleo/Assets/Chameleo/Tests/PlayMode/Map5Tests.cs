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
                    UIBlur.Set(0f);                                                  // la photo passe par la caméra : le flou du fond toucherait aussi les cartes
                    yield return TestKit.Wait(0.5f);
                    TestKit.Photo($"mondes_{format}_{on + 1}");
                }
            }
            Debug.Log($"MAP5 mondes {format} ({Screen.width}x{Screen.height}) : {(bad.Count == 0 ? "tout tient" : string.Join(" ; ", bad))}");
            Assert.IsEmpty(bad, string.Join("\n", bad));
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
