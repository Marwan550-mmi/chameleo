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
    /// <summary>
    /// HUD des quatre maps : bon habillage, mêmes places partout, progression, annonce et jauge sur une même ligne, aucun texte sous la
    /// progression, rien qui se chevauche ni ne sorte de l'écran, et jauge d'attachement par segments sur les maps 3 et 4.
    /// </summary>
    public class HudMapsTests
    {
        const float Tolerance = 1.5f;                                      // unités du canevas 1920 × 1080
        static readonly string[] Scenes = { "Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere", "Niveau04_Canopee" };
        static readonly string[] Skins = { "Foret", "Foret", "Cristal", "Canopee" };

        [SetUp] public void SetUp() => TestKit.Setup();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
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
        }

        static IEnumerator Load(string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && HUD.Current && HUD.Current.Root, 20f);
            LevelDirector.Current.autoTransition = false;
        }

        static RectTransform Part(string name) =>
            HUD.Current.Root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == name);

        /// <summary>Emprise d'un élément dans le canevas (origine en bas à gauche, unités 1920 × 1080).</summary>
        static Rect Area(RectTransform r)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            float k = 1f / HUD.Current.Root.lossyScale.x;
            return Rect.MinMaxRect(c[0].x * k, c[0].y * k, c[2].x * k, c[2].y * k);
        }

        static Rect Screen01()
        {
            var size = HUD.Current.Root.rect.size;
            return new Rect(0f, 0f, size.x, size.y);
        }

        /// <summary>Textes réellement visibles juste sous la progression (bande de 60 unités).</summary>
        static List<string> TextsUnder(Rect pill)
        {
            var band = new Rect(pill.x, pill.yMin - 60f, 800f, 58f);
            return HUD.Current.Root.GetComponentsInChildren<TMP_Text>(false)
                      .Where(t => !string.IsNullOrEmpty(t.text) && t.canvasRenderer.GetInheritedAlpha() > 0.05f && band.Overlaps(Area(t.rectTransform)))
                      .Select(t => t.name + " : " + t.text).ToList();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Quatre_maps_bon_habillage_memes_places_et_rien_ne_se_chevauche()
        {
            Rect? firstPill = null, firstBanner = null, firstTeam = null;
            for (int m = 0; m < Scenes.Length; m++)
            {
                string map = Scenes[m];
                yield return Load(map);
                Assert.AreEqual(Skins[m], HudKit.SkinName, map);
                foreach (var piece in new[] { "bandeau", "bandeau_etiquette", "pilule", "point_fait", "point_courant", "point_avenir", "drapeau", "losange", "embleme",
                                              "noeud", "gorge", "remplissage", "etoile", "etoile_pleine", "etiquette_jauge", "alerte", "alerte_pastille", "alerte_anneau", "encart", "plaque" })
                    Assert.IsNotNull(HudKit.Sprite(piece), $"{map} : pièce « {piece} »");
                var banner = Part("Annonce");
                yield return TestKit.WaitUntil(() => banner.gameObject.activeInHierarchy, 15f);
                yield return TestKit.Wait(0.7f);
                Assert.IsTrue(banner.gameObject.activeInHierarchy, $"{map} : annonce du palier");
                Rect pill = Area((RectTransform)Part("Progression").Find("Fond")), title = Area(banner), gauge = Area(HUD.Current.AffectionBox), team = Area(Part("Equipe"));
                var screen = Screen01();
                float axis = gauge.yMax - HudForet.GaugeAxis;
                Debug.Log($"HUD_PLACES {map} progression {pill}, annonce {title}, jauge {gauge}, équipe {team}, écran {screen.size}");
                Assert.AreEqual(axis, pill.center.y, Tolerance, $"{map} : progression sur la ligne de la jauge");
                Assert.AreEqual(axis, title.center.y, Tolerance, $"{map} : annonce sur la ligne de la jauge");
                Assert.AreEqual(UITheme.SafeMargin, pill.xMin, Tolerance, $"{map} : marge gauche");
                Assert.AreEqual(UITheme.SafeMargin, screen.xMax - gauge.xMax, Tolerance, $"{map} : même marge à droite");
                Assert.AreEqual(screen.center.x, title.center.x, Tolerance, $"{map} : annonce centrée");
                Assert.AreEqual(screen.center.x, team.center.x, Tolerance, $"{map} : badges centrés");
                Assert.IsFalse(pill.Overlaps(title) || title.Overlaps(gauge) || pill.Overlaps(gauge), $"{map} : rien ne se chevauche en haut");
                foreach (var area in new[] { pill, title, gauge, team })
                    Assert.IsTrue(area.xMin >= 0f && area.yMin >= 0f && area.xMax <= screen.xMax && area.yMax <= screen.yMax, $"{map} : dans l'écran {area}");
                if (firstPill.HasValue)
                {
                    Assert.AreEqual(firstPill.Value.position.x, pill.position.x, Tolerance, $"{map} : même place que la map 1");
                    Assert.AreEqual(firstPill.Value.position.y, pill.position.y, Tolerance, map);
                    Assert.AreEqual(firstBanner.Value.position.y, title.position.y, Tolerance, map);
                    Assert.AreEqual(firstTeam.Value.position.y, team.position.y, Tolerance, map);
                }
                firstPill = firstPill ?? pill;
                firstBanner = firstBanner ?? title;
                firstTeam = firstTeam ?? team;

                // l'annonce partie, le message le plus long à droite : ni sur la jauge, ni sur l'annonce, ni sur les badges
                yield return TestKit.WaitUntil(() => !banner.gameObject.activeInHierarchy, 10f);
                NotificationCenter.Post(NoticeKind.Alert, "Test : une alerte assez longue pour tenir sur deux ou trois lignes, avec Caléo et Caléane dedans");
                yield return TestKit.Wait(0.8f);
                var toast = HUD.Current.Root.GetComponentsInChildren<RectTransform>(false).LastOrDefault(r => r.name == "Notification");
                Assert.IsNotNull(toast, $"{map} : alerte affichée");
                var alert = Area(toast);
                Assert.IsFalse(alert.Overlaps(gauge) || alert.Overlaps(title) || alert.Overlaps(team) || alert.Overlaps(pill), $"{map} : alerte dégagée {alert}");
                Assert.IsTrue(alert.xMax <= screen.xMax && alert.yMin >= 0f, $"{map} : alerte dans l'écran");
                CollectionAssert.IsEmpty(TextsUnder(pill), $"{map} : aucun texte sous la progression");
                // à la finale non plus
                LevelDirector.Current.JumpToZone(LevelDirector.Current.zones.Length - 1, true);
                yield return TestKit.Wait(3.5f);
                CollectionAssert.IsEmpty(TextsUnder(pill), $"{map} : aucun texte sous la progression à la finale");
            }
        }

        /// <summary>Vu le 25/12 sur les photos d'une partie entière : la jauge de la map 3 restait vide alors que l'attachement montait.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Map3_l_attachement_gagne_se_voit_dans_la_jauge()
        {
            yield return Load(Scenes[2]);
            yield return TestKit.Wait(1f);
            float before = AffectionGauge.Value;
            AffectionGauge.Add(30f, null);
            yield return TestKit.Wait(2f);
            var segments = HUD.Current.AffectionBox.GetComponentInChildren<SegmentFill>(true);
            Assert.IsTrue(segments.TryGetComponent<CanvasRenderer>(out var cr), "les segments peuvent se dessiner");
            Debug.Log($"JAUGE_MAP3 valeur {before:0.0} -> {AffectionGauge.Value:0.0}, plafond {AffectionGauge.Cap:0.0}, part {HUD.Current.AffectionFill.rectTransform.anchorMax.x:0.00}, allumés {segments.Lit}, " +
                      $"image {(segments.sprite ? segments.sprite.name : "aucune")}, taille {segments.rectTransform.rect.size}, actif {segments.isActiveAndEnabled}, caché {cr.cull}, sommets {cr.absoluteDepth} / {cr.materialCount}, alpha {cr.GetInheritedAlpha()}, couleur {segments.color}, texture {segments.mainTexture.name}");
            TestKit.Photo("Niveau03_jauge_a_30");
            Assert.Greater(AffectionGauge.Value, before + 10f, "l'attachement monte sur la map 3");
            Assert.Greater(segments.Lit, 0, "des segments sont allumés");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Jauge_par_segments_sur_les_maps_3_et_4()
        {
            for (int m = 2; m < Scenes.Length; m++)
            {
                yield return Load(Scenes[m]);
                yield return TestKit.Wait(1f);
                var segments = HUD.Current.AffectionBox.GetComponentInChildren<SegmentFill>(true);
                Assert.IsNotNull(segments, Scenes[m]);
                var source = HUD.Current.AffectionFill.rectTransform;
                foreach (float part in new[] { 0f, 0.35f, 0.7f, 1f })
                {
                    source.anchorMax = new Vector2(part, 1f);
                    yield return null;
                    yield return null;
                    Assert.AreEqual(SegmentFill.LitFor(part, segments.segments), segments.Lit, $"{Scenes[m]} à {part:P0}");
                }
            }
            Assert.AreEqual(0, SegmentFill.LitFor(0f, 12));
            Assert.AreEqual(1, SegmentFill.LitFor(0.02f, 12), "un premier pas se voit");
            Assert.AreEqual(4, SegmentFill.LitFor(0.35f, 12));
            Assert.AreEqual(8, SegmentFill.LitFor(0.7f, 12));
            Assert.AreEqual(11, SegmentFill.LitFor(0.99f, 12), "la jauge pleine est réservée à 100 %");
            Assert.AreEqual(12, SegmentFill.LitFor(1f, 12));
        }
    }
}
