using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Livre de conte d'introduction : il ne s'ouvre qu'avant la première map de la campagne et une seule fois, il présente les
    /// quatre caméléons, on le passe en deux appuis. Les pages sont filmées dans Logs/Livre (contrôle du rendu à l'œil).
    /// </summary>
    public class StoryBookTests
    {
        Camera cam;
        RenderTexture target;

        [SetUp]
        public void SetUp()
        {
            TestKit.Setup();
            PlayerPrefs.DeleteKey(StoryBook.SeenKey);
        }

        [TearDown]
        public void TearDown()
        {
            StoryBook.PlayInBatchMode = false;
            PlayerPrefs.DeleteKey(StoryBook.SeenKey);
            if (StoryBook.Current) Object.Destroy(StoryBook.Current.gameObject);
            if (cam) { cam.targetTexture = null; Object.Destroy(cam.gameObject); }
            if (target) target.Release();
            TestKit.Teardown();
        }

        /// <summary>Le livre, rendu dans une texture (le mode batch n'a pas d'écran).</summary>
        StoryBook OpenFilmed()
        {
            var book = StoryBook.Open();
            cam = new GameObject("Camera_Livre").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            target = new RenderTexture(1600, 900, 24);
            cam.targetTexture = target;
            var canvas = book.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            return book;
        }

        void Shot(string name)
        {
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var tex = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            tex.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            Directory.CreateDirectory("Logs/Livre");
            File.WriteAllBytes("Logs/Livre/" + name + ".png", tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        /// <summary>
        /// Focus d'un bouton sans ombre (« Passer l'histoire », « Paramètres », « Quitter », « Retour ») : le contour reste derrière le
        /// fond. Vu dans Chrome le 17/12 : au survol, il passait devant et cachait texte et icône sous une pastille jaune.
        /// </summary>
        [Test]
        public void Le_contour_de_focus_reste_derriere_le_fond_des_boutons()
        {
            var canvas = UIFactory.ScreenCanvas("Test_Boutons", 1);
            try
            {
                foreach (var kind in new[] { UIButton.Kind.Primary, UIButton.Kind.Secondary, UIButton.Kind.Ghost })
                {
                    var b = UIButton.Create(canvas.transform, "Bouton_" + kind, "Passer", UIIcon.X, kind, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 72f));
                    b.SetFocused(true);
                    var box = b.transform;
                    int ring = box.Find("Contour").GetSiblingIndex(), body = box.Find("Fond").GetSiblingIndex();
                    Assert.Less(ring, body, $"{kind} : le contour est dessiné avant le fond (le texte et l'icône restent visibles)");
                }
            }
            finally { Object.DestroyImmediate(canvas.gameObject); }
        }

        [Test]
        public void Le_livre_ne_s_ouvre_qu_avant_la_premiere_map_et_une_seule_fois()
        {
            string first = MapCatalog.Maps[0].scene, second = MapCatalog.Maps[1].scene;
            StoryBook.PlayInBatchMode = true;
            Assert.IsTrue(StoryBook.ShouldPlay(first), "première partie de la campagne");
            Assert.IsFalse(StoryBook.ShouldPlay(second), "jamais avant une autre map");
            PlayerPrefs.SetInt(StoryBook.SeenKey, 1);
            Assert.IsFalse(StoryBook.ShouldPlay(first), "déjà vu : il ne se rejoue pas");
            PlayerPrefs.DeleteKey(StoryBook.SeenKey);
            StoryBook.PlayInBatchMode = false;
            Assert.IsFalse(StoryBook.ShouldPlay(first), "pas d'ouverture surprise pendant les autres tests");
        }

        [UnityTest]
        public IEnumerator Le_livre_s_ouvre_presente_les_quatre_cameleons_puis_se_referme()
        {
            var book = OpenFilmed();
            yield return TestKit.Wait(1.8f);
            Shot("00_couverture");
            Assert.IsFalse(book.Opened, "la couverture reste fermée le temps d'être vue");
            book.RequestNext();
            yield return TestKit.WaitUntil(() => book.Opened, 5f);
            Assert.IsTrue(book.Opened, "la couverture s'ouvre");

            var heroes = new HashSet<CharacterId>();
            for (int guard = 0; guard < 30 && !book.Finished; guard++)
            {
                int page = book.PageIndex;
                yield return TestKit.Wait(page == 2 ? 4f : 1.6f);           // la Source s'éteint, les éclats s'envolent
                if (book.Hero.HasValue) heroes.Add(book.Hero.Value);
                Shot($"{page:00}_{StoryText.Pages[page].id}");
                book.RequestNext();                                          // tout le texte
                yield return null;
                yield return null;
                book.RequestNext();                                          // page suivante
                yield return TestKit.WaitUntil(() => book.PageIndex != page || book.Finished, 4f);
            }
            Assert.IsTrue(book.Finished, "le livre se termine");
            Assert.IsFalse(book.Skipped);
            Assert.AreEqual(4, heroes.Count, "une page pour chacun des quatre caméléons");
            Assert.IsTrue(StoryBook.Seen, "vu : il ne se rejouera pas");
            Assert.IsNotNull(StoryMusic.Clip, "la berceuse est prête");
        }

        [UnityTest]
        public IEnumerator Passer_l_histoire_demande_deux_appuis()
        {
            var book = StoryBook.Open();
            yield return TestKit.Wait(0.8f);
            book.RequestSkip();
            yield return TestKit.Wait(0.5f);
            Assert.IsTrue(book.SkipArmed, "premier appui : on demande de confirmer");
            Assert.IsFalse(book.Finished, "un seul appui ne passe pas l'histoire");
            book.RequestSkip();
            yield return TestKit.WaitUntil(() => book.Finished, 3f);
            Assert.IsTrue(book.Finished && book.Skipped, "second appui : l'histoire est passée");
            Assert.IsTrue(StoryBook.Seen, "passée : elle ne se rejoue pas");
        }
    }
}
