using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Chameleo.Tests
{
    /// <summary>
    /// L'histoire d'introduction (24/12/2026) : au premier départ après chaque ouverture du jeu, quelle que soit la map ; jamais une
    /// deuxième fois avant un rechargement ; un choix si elle a déjà été vue ; page par page ; ou passée d'un coup, aussi au téléphone.
    /// </summary>
    public class HistoireTests
    {
        const string Photos = "Logs/Histoire";
        bool seenBefore;

        [SetUp]
        public void SetUp()
        {
            TestKit.Setup();
            seenBefore = PlayerPrefs.HasKey(IntroVideo.SeenKey);
            PlayerPrefs.DeleteKey(IntroVideo.SeenKey);
            IntroVideo.PlayInBatchMode = true;
            IntroVideo.ForgetOpening();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            IntroVideo.PlayInBatchMode = false;
            IntroVideo.ForgetOpening();
            if (IntroVideo.Current) Object.Destroy(IntroVideo.Current.gameObject);
            if (seenBefore) PlayerPrefs.SetInt(IntroVideo.SeenKey, 1); else PlayerPrefs.DeleteKey(IntroVideo.SeenKey);
            MapCatalog.Select(0);
            Time.timeScale = 1f;
            if (GameSession.Instance) Object.Destroy(GameSession.Instance.gameObject);
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
            TestKit.Teardown();
        }

        static IEnumerator Home()
        {
            SceneManager.LoadScene(MapCatalog.Home);
            yield return null;
            yield return TestKit.WaitUntil(() => Object.FindFirstObjectByType<TitleScreen>() && ScreenFader.Instance, 20f);
            yield return TestKit.Wait(0.3f);
        }

        static TitleScreen Title => Object.FindFirstObjectByType<TitleScreen>();

        /// <summary>Laisse passer le court délai où un appui répété est ignoré.</summary>
        static IEnumerator Ready(IntroVideo intro) => TestKit.WaitUntil(() => !intro || intro.Finished || intro.AcceptsNext, 15f);

        // ------------------------------------------------------------------ quand elle se lance

        [UnityTest, Timeout(400000)]
        public IEnumerator Premier_depart_sur_chacune_des_quatre_maps_puis_plus_jusqu_au_rechargement()
        {
            for (int map = 0; map < MapCatalog.Maps.Length; map++)
            {
                IntroVideo.ForgetOpening();                                             // page (re)chargée
                PlayerPrefs.DeleteKey(IntroVideo.SeenKey);
                yield return Home();
                MapCatalog.Select(map);
                Title.Launch();
                yield return TestKit.WaitUntil(() => IntroVideo.IsPlaying, 10f);
                Assert.IsTrue(IntroVideo.IsPlaying, $"map {map + 1} : l'histoire s'ouvre au premier départ");
                Assert.AreEqual(MapCatalog.Home, SceneManager.GetActiveScene().name, "la map attend la fin de l'histoire");
                IntroVideo.Current.RequestSkip();
                string scene = MapCatalog.Maps[map].scene;
                yield return TestKit.WaitUntil(() => SceneManager.GetActiveScene().name == scene, 40f);
                Assert.AreEqual(scene, SceneManager.GetActiveScene().name, "la map choisie se lance ensuite");
                foreach (var m in MapCatalog.Maps) Assert.IsFalse(IntroVideo.ShouldPlay(m.scene), "plus d'histoire avant un rechargement");
            }
            // retour à l'accueil puis nouveau départ, sans recharger la page
            yield return Home();
            MapCatalog.Select(0);
            Title.Launch();
            bool again = false;
            yield return TestKit.WaitUntil(() => { again |= IntroVideo.IsPlaying; return SceneManager.GetActiveScene().name == MapCatalog.Maps[0].scene; }, 40f);
            Assert.IsFalse(again, "nouveau départ dans la même ouverture : pas d'histoire");
            Assert.AreEqual(MapCatalog.Maps[0].scene, SceneManager.GetActiveScene().name);
        }

        [Test]
        public void Rien_hors_campagne_et_une_seule_fois_par_ouverture_meme_deja_vue()
        {
            Assert.IsFalse(IntroVideo.ShouldPlay(MapCatalog.Home), "pas à l'accueil");
            Assert.IsFalse(IntroVideo.ShouldPlay(MapCatalog.Salle.scene), "pas dans la salle témoin");
            foreach (var m in MapCatalog.Maps) Assert.IsTrue(IntroVideo.ShouldPlay(m.scene), m.title);
            PlayerPrefs.SetInt(IntroVideo.SeenKey, 1);
            foreach (var m in MapCatalog.Maps) Assert.IsTrue(IntroVideo.ShouldPlay(m.scene), "déjà vue : elle est quand même proposée, " + m.title);
        }

        /// <summary>« Lancer la map N » depuis le tableau de bord passe par l'écran-titre : l'histoire d'abord, une seule map ensuite.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Lancement_a_distance_l_histoire_aussi_puis_la_map_demandee()
        {
            yield return Home();
            MapCatalog.Select(0);
            Title.Launch(MapCatalog.Maps[1].scene);
            yield return TestKit.WaitUntil(() => IntroVideo.IsPlaying, 10f);
            Assert.IsTrue(IntroVideo.IsPlaying);
            var intro = IntroVideo.Current;
            Title.Launch(MapCatalog.Maps[2].scene);                                     // nouvel ordre pendant l'histoire : elle continue
            yield return TestKit.Wait(0.5f);
            Assert.AreSame(intro, IntroVideo.Current);
            Assert.IsFalse(intro.Finished);
            intro.RequestSkip();
            yield return TestKit.WaitUntil(() => SceneManager.GetActiveScene().name != MapCatalog.Home, 40f);
            Assert.AreEqual(MapCatalog.Maps[2].scene, SceneManager.GetActiveScene().name, "la dernière map demandée");
        }

        // ------------------------------------------------------------------ choix avant le livre

        [UnityTest]
        public IEnumerator Premiere_fois_aucun_choix_et_le_bouton_passer_reste_visible()
        {
            var intro = IntroVideo.Open();
            yield return null;
            Assert.IsFalse(intro.Choosing, "jamais vue : pas de question");
            yield return TestKit.WaitUntil(() => intro.VideoTime > 0.2 || intro.Finished, 25f);
            Assert.IsFalse(intro.Failed, "la vidéo se lit");
            foreach (string name in new[] { "Passer", "Suivant" })
            {
                var button = intro.GetComponentsInChildren<UIButton>().FirstOrDefault(b => b.name == name);
                Assert.IsNotNull(button, "bouton " + name);
                Assert.IsTrue(button.Interactable && button.isActiveAndEnabled, name + " utilisable pendant la lecture");
            }
            Assert.AreEqual("Passer l'histoire", intro.SkipLabel);
            Assert.AreEqual("Page suivante", intro.NextLabel);
        }

        [UnityTest]
        public IEnumerator Deja_vue_le_choix_vient_avant_le_livre_et_l_histoire_part_seule()
        {
            PlayerPrefs.SetInt(IntroVideo.SeenKey, 1);
            var intro = IntroVideo.Open();
            yield return TestKit.Wait(1f);
            Assert.IsTrue(intro.Choosing, "le choix est affiché");
            Assert.LessOrEqual(intro.VideoTime, 0.05, "le livre n'est pas encore ouvert");
            Assert.AreEqual("Passer l'histoire", intro.SkipLabel);
            Assert.AreEqual("Voir l'histoire", intro.NextLabel);
            float start = Time.realtimeSinceStartup;
            yield return TestKit.WaitUntil(() => !intro.Choosing, 15f);
            float waited = Time.realtimeSinceStartup - start + 1f;
            Assert.That(waited, Is.InRange(8.5f, 12f), "sans réponse, une dizaine de secondes");
            yield return TestKit.WaitUntil(() => intro.VideoTime > 0.2 || intro.Finished, 25f);
            Assert.IsFalse(intro.Finished, "l'histoire commence");
        }

        [UnityTest]
        public IEnumerator Deja_vue_passer_ou_voir_repondent_tout_de_suite()
        {
            PlayerPrefs.SetInt(IntroVideo.SeenKey, 1);
            var intro = IntroVideo.Open();
            yield return TestKit.Wait(0.8f);
            intro.RequestSkip();
            yield return TestKit.WaitUntil(() => intro.Finished, 1f);
            Assert.IsTrue(intro.Finished && intro.Skipped, "« Passer l'histoire » : pas de livre");
            yield return TestKit.WaitUntil(() => !IntroVideo.Current, 3f);
            intro = IntroVideo.Open();
            yield return TestKit.Wait(0.8f);
            intro.RequestNext();
            yield return TestKit.WaitUntil(() => !intro.Choosing, 1f);
            Assert.IsFalse(intro.Choosing || intro.Finished, "« Voir l'histoire » : le livre s'ouvre");
            Assert.AreEqual(0, intro.Page, "à la couverture, sans sauter de page");
        }

        // ------------------------------------------------------------------ pages

        [UnityTest, Timeout(180000)]
        public IEnumerator Page_suivante_va_au_vrai_debut_de_chaque_page_puis_lance_la_map()
        {
            Directory.CreateDirectory(Photos);
            var intro = IntroVideo.Open();
            yield return TestKit.WaitUntil(() => intro.VideoTime > 0.3 || intro.Finished, 25f);
            Assert.IsFalse(intro.Finished, "la vidéo se lit");
            var starts = IntroVideo.PageStarts;
            Assert.AreEqual(9, starts.Count, "la couverture et huit chapitres");
            for (int page = 1; page < starts.Count; page++)
            {
                yield return Ready(intro);
                Assert.AreEqual(page - 1, intro.Page);
                intro.RequestNext();
                yield return TestKit.WaitUntil(() => intro.Page == page && intro.AcceptsNext, 15f);
                Assert.AreEqual(page, intro.Page, "exactement une page plus loin");
                Assert.That(intro.VideoTime, Is.InRange(starts[page] - 0.1, starts[page] + 2.5), $"début de la page {page}");
                Photo(intro, "page_" + page);
                Debug.Log($"HISTOIRE page {page} : {intro.VideoTime:0.00} s (début {starts[page]:0.0})");
            }
            Assert.IsTrue(intro.OnLastPage);
            Assert.AreEqual("Jouer", intro.NextLabel, "dernière page : le bouton lance la partie");
            yield return Ready(intro);
            intro.RequestNext();
            yield return TestKit.WaitUntil(() => intro.Finished, 3f);
            Assert.IsTrue(intro.Finished && !intro.Failed, "après la dernière page, la partie");
            Assert.IsTrue(IntroVideo.Seen, "retenue comme vue");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Appuis_rapides_une_seule_page_et_rien_ne_se_bloque()
        {
            var intro = IntroVideo.Open();
            yield return TestKit.WaitUntil(() => intro.VideoTime > 0.3 || intro.Finished, 25f);
            yield return Ready(intro);
            for (int i = 0; i < 6; i++) { intro.RequestNext(); yield return null; }     // six appuis coup sur coup
            yield return TestKit.WaitUntil(() => intro.Page > 0 && intro.AcceptsNext, 15f);
            Assert.AreEqual(1, intro.Page, "une seule page");
            double before = intro.VideoTime;
            yield return TestKit.Wait(1.5f);
            Assert.Greater(intro.VideoTime, before + 0.5, "la lecture continue");
            // deux joueurs appuient ensemble : le deuxième message porte l'ancienne page, il ne compte pas
            intro.RequestNext(1);
            intro.RequestNext(1);
            yield return TestKit.WaitUntil(() => intro.Page > 1 && intro.AcceptsNext, 15f);
            intro.RequestNext(1);
            yield return TestKit.Wait(0.5f);
            Assert.AreEqual(2, intro.Page);
        }

        static void Photo(IntroVideo intro, string name)
        {
            var rt = intro.Picture;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes($"{Photos}/{name}.jpg", tex.EncodeToJPG(85));
            Object.Destroy(tex);
        }

        // ------------------------------------------------------------------ téléphone et panne

        [UnityTest, Timeout(120000)]
        public IEnumerator Telephone_deux_boutons_distincts_et_le_pouvoir_ne_passe_rien()
        {
            GameSession.NetworkEnabled = true;
            string places = PlayerPrefs.GetString("chameleo.places", "");
            try
            {
                if (GameSession.Instance) Object.DestroyImmediate(GameSession.Instance.gameObject);
                var session = GameSession.Ensure();
                var relay = new ManettesTelephoneTests.FakeRelay { room = "ABCD" };
                var field = typeof(PhoneLobby).GetField("server", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                (field.GetValue(session.Phones) as IDisposable)?.Dispose();
                field.SetValue(session.Phones, relay);
                relay.Say(1, "{\"t\":\"hello\",\"token\":\"\",\"name\":\"Lina\"}");
                relay.Say(1, "{\"t\":\"pick\",\"c\":\"calea\"}");
                yield return TestKit.Wait(0.2f);
                Assert.IsFalse(relay.Lobby(1).story, "pas d'histoire : pas de boutons");

                PlayerPrefs.SetInt(IntroVideo.SeenKey, 1);
                var intro = IntroVideo.Open();
                yield return TestKit.Wait(0.8f);
                Assert.IsTrue(relay.Lobby(1).story);
                Assert.AreEqual(-1, relay.Lobby(1).page, "le téléphone propose le choix");
                relay.Say(1, "{\"t\":\"next\",\"b\":-1}");
                yield return TestKit.WaitUntil(() => intro.VideoTime > 0.3 || intro.Finished, 25f);
                Assert.IsFalse(intro.Finished);
                yield return Ready(intro);
                Assert.AreEqual(0, relay.Lobby(1).page);

                relay.Say(1, "{\"t\":\"in\",\"x\":0,\"y\":0,\"b\":15}");                 // tous les boutons de la manette à la fois
                yield return TestKit.Wait(1f);
                Assert.IsFalse(intro.Finished, "le pouvoir ne passe plus tout le livre");
                Assert.AreEqual(0, intro.Page, "ni le saut une page");

                relay.Say(1, "{\"t\":\"next\",\"b\":0}");
                relay.Say(1, "{\"t\":\"next\",\"b\":0}");
                yield return TestKit.WaitUntil(() => intro.Page > 0 && intro.AcceptsNext, 15f);
                yield return TestKit.Wait(0.2f);
                Assert.AreEqual(1, intro.Page, "« Page suivante » au téléphone : une page");
                Assert.AreEqual(1, relay.Lobby(1).page, "le téléphone suit la page");
                Assert.IsFalse(relay.Lobby(1).lastPage);

                relay.Say(1, "{\"t\":\"skip\"}");
                yield return TestKit.WaitUntil(() => intro.Finished, 3f);
                Assert.IsTrue(intro.Finished && intro.Skipped, "« Passer l'histoire » : tout le livre");
                yield return TestKit.Wait(0.3f);
                Assert.IsFalse(relay.Lobby(1).story, "les boutons s'en vont");
            }
            finally
            {
                GameSession.NetworkEnabled = false;
                PlayerPrefs.SetString("chameleo.places", places);
            }
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Video_absente_le_jeu_continue()
        {
            IntroVideo.FileOverride = "absente.mp4";
            LogAssert.ignoreFailingMessages = true;
            try
            {
                var intro = IntroVideo.Open();
                yield return TestKit.WaitUntil(() => intro.Finished, 30f);
                Assert.IsTrue(intro.Finished && intro.Failed, "pas de vidéo : le jeu continue");
                Assert.IsFalse(IntroVideo.Seen, "pas retenue comme vue");
            }
            finally { IntroVideo.FileOverride = null; LogAssert.ignoreFailingMessages = false; }
        }
    }
}
