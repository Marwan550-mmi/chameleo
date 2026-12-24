using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Chameleo.Tests
{
    /// <summary>
    /// Prénom de chaque joueur sous le nom de son caméléon, en jeu (24/12/2026) : sur les quatre maps, il suit le joueur (arrivée,
    /// changement de prénom ou de caméléon, coupure, retour, télé rechargée) et tient à toutes les tailles d'écran.
    /// </summary>
    public class PrenomsTests
    {
        GameSession session;
        string places;

        [SetUp]
        public void SetUp()
        {
            TestKit.Setup();
            places = PlayerPrefs.GetString("chameleo.places", "");
            GameSession.NetworkEnabled = true;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            LogAssert.ignoreFailingMessages = false;
            GameSession.NetworkEnabled = false;
            PlayerPrefs.SetString("chameleo.places", places);
            TestKit.RestoreScreen();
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

        ManettesTelephoneTests.FakeRelay Television()
        {
            if (GameSession.Instance) Object.DestroyImmediate(GameSession.Instance.gameObject);
            session = GameSession.Ensure();
            var relay = new ManettesTelephoneTests.FakeRelay { room = "ABCD" };
            var field = typeof(PhoneLobby).GetField("server", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            (field.GetValue(session.Phones) as IDisposable)?.Dispose();
            field.SetValue(session.Phones, relay);
            return relay;
        }

        static IEnumerator Load(string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && HUD.Current && HUD.Current.Root && Tag("Caléo"), 20f);
            LevelDirector.Current.autoTransition = false;
        }

        static RectTransform Chip(string chameleon) =>
            HUD.Current.Root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == "Joueur_" + chameleon);

        static TMP_Text Tag(string chameleon)
        {
            var chip = Chip(chameleon);
            return chip ? chip.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "Prenom") : null;
        }

        static readonly string[] Names = { "Caléo", "Caléa", "Caléon", "Caléane" };

        static Rect Area(RectTransform r)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);                       // pixels
        }

        static IEnumerator Frames(int n = 4) { for (int i = 0; i < n; i++) yield return null; }

        [UnityTest, Timeout(120000)]
        public IEnumerator Le_prenom_suit_le_joueur()
        {
            var relay = Television();
            yield return Load(MapCatalog.Maps[0].scene);
            yield return Frames();
            foreach (var n in Names) Assert.AreEqual("Bot", Tag(n).text, n + " : personne, comme au salon");

            relay.Say(1, "{\"t\":\"hello\",\"token\":\"\",\"name\":\"Lina\"}");               // arrivée en cours de partie
            relay.Say(1, "{\"t\":\"pick\",\"c\":\"calea\"}");
            yield return Frames();
            Assert.AreEqual("Lina", Tag("Caléa").text);
            Assert.AreEqual("Bot", Tag("Caléo").text, "les autres ne changent pas");
            string token = relay.Lobby(1).token;

            relay.Say(1, $"{{\"t\":\"hello\",\"token\":\"{token}\",\"name\":\"Maxime\"}}");   // il change de prénom
            yield return Frames();
            Assert.AreEqual("Maxime", Tag("Caléa").text);

            relay.Say(1, "{\"t\":\"pick\",\"c\":\"caleon\"}");                              // il change de caméléon
            yield return Frames();
            Assert.AreEqual("Maxime", Tag("Caléon").text, "le prénom suit le joueur");
            Assert.AreEqual("Bot", Tag("Caléa").text, "sa place d'avant est au bot");

            Color playing = Tag("Caléon").color;
            relay.inbox.Enqueue(new NetEvent { kind = NetEvent.Kind.Close, connection = 1 });  // coupure
            yield return Frames();
            Assert.AreEqual("Maxime", Tag("Caléon").text, "sa place lui est gardée");
            Assert.AreNotEqual(playing, Tag("Caléon").color, "coupé : la couleur le dit");
            relay.Say(2, $"{{\"t\":\"hello\",\"token\":\"{token}\",\"name\":\"Maxime\"}}");   // retour
            yield return Frames();
            Assert.AreEqual("Maxime", Tag("Caléon").text);
            Assert.AreEqual(playing, Tag("Caléon").color, "revenu");

            var again = Television();                                                       // la télé a rechargé sa page
            yield return Load(MapCatalog.Maps[0].scene);
            again.Say(5, $"{{\"t\":\"hello\",\"token\":\"{token}\",\"name\":\"Maxime\"}}");
            yield return Frames();
            Assert.AreEqual("Maxime", Tag("Caléon").text, "télé rechargée : il retrouve sa place et son prénom");

            again.Say(5, "{\"t\":\"leave\"}");
            yield return Frames();
            Assert.AreEqual("Bot", Tag("Caléon").text, "parti exprès");

            // des balises tapées par un joueur restent du texte
            again.Say(6, "{\"t\":\"hello\",\"token\":\"\",\"name\":\"<size=90><b>Zoé\"}");
            again.Say(6, "{\"t\":\"pick\",\"c\":\"caleo\"}");
            yield return Frames();
            var tag = Tag("Caléo");
            tag.ForceMeshUpdate();
            Assert.IsFalse(session.Slot(CharacterId.Caleo).owner.Contains("<"), "le prénom retenu ne contient plus de balise active");
            Assert.AreEqual(tag.text.Length, tag.textInfo.characterCount, "chaque caractère tapé est affiché tel quel, rien n'est interprété");
            Assert.LessOrEqual(tag.fontSize, 22f, "aucune balise ne grossit le texte");
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator Prenoms_courts_et_longs_tiennent_sur_les_quatre_maps_et_les_trois_formats([Values(0, 1, 2, 3)] int map, [Values("1280x720", "1720x720", "960x720")] string format)
        {
            string[] players = { "Zoé", "Marie-Alexandrin", "WWWWWWWWWWWWWWWW", "Jean-Christopher" };
            string[] keys = { "caleo", "calea", "caleon", "caleane" };
            var formats = new[] { new Vector2Int(int.Parse(format.Split('x')[0]), int.Parse(format.Split('x')[1])) };
            bool blind = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;   // lancé sans affichage : mesures seules, pas de photo
            LogAssert.ignoreFailingMessages = blind;
            Directory.CreateDirectory("Logs/Prenoms");
            {
                var relay = Television();
                yield return Load(MapCatalog.Maps[map].scene);
                for (int i = 0; i < 4; i++)
                {
                    relay.Say(i + 1, $"{{\"t\":\"hello\",\"token\":\"\",\"name\":\"{players[i]}\"}}");
                    relay.Say(i + 1, $"{{\"t\":\"pick\",\"c\":\"{keys[i]}\"}}");
                }
                yield return TestKit.Wait(1f);
                foreach (var f in formats)
                {
                    yield return TestKit.TvScreen(f.x, f.y);
                    yield return TestKit.Wait(0.4f);
                    string where = $"map {map + 1}, {f.x}x{f.y}";
                    var screen = new Rect(0f, 0f, Screen.width, Screen.height);
                    var team = new Rect(HUD.TeamArea.x * Screen.width, HUD.TeamArea.y * Screen.height, HUD.TeamArea.width * Screen.width, HUD.TeamArea.height * Screen.height);
                    float px = Screen.height / 1080f;
                    Rect previous = default;
                    for (int i = 0; i < 4; i++)
                    {
                        var tag = Tag(Names[i]);
                        tag.ForceMeshUpdate();
                        Assert.AreEqual(players[i], tag.text, where);
                        Assert.IsFalse(tag.isTextOverflowing || tag.isTextTruncated, $"{where} : « {players[i]} » coupé");
                        var pill = Area((RectTransform)tag.transform.parent);
                        float textWidth = tag.textBounds.size.x * tag.transform.lossyScale.x;
                        Assert.LessOrEqual(textWidth, pill.width, $"{where} : « {players[i]} » dépasse de son cadre");
                        var plate = Area((RectTransform)Chip(Names[i]).Find("Nom_Fond"));
                        Assert.LessOrEqual(pill.yMax, plate.yMin + 1f * px, $"{where} : le prénom est sous le nom du caméléon");
                        Assert.IsTrue(pill.xMin >= team.xMin - 1f && pill.xMax <= team.xMax + 1f && pill.yMin >= team.yMin - 1f && pill.yMax <= team.yMax + 1f,
                                      $"{where} : dans la zone que la caméra évite ({pill} dans {team})");
                        Assert.IsTrue(screen.Contains(pill.min) && screen.Contains(pill.max), $"{where} : dans l'écran");
                        if (i > 0) Assert.Greater(pill.xMin, previous.xMax, $"{where} : « {players[i]} » touche son voisin");
                        previous = pill;
                        Debug.Log($"PRENOM {where} {players[i]} : police {tag.fontSize:0.0}, cadre {pill.width:0}x{pill.height:0} px");
                        if (i != 2) Assert.GreaterOrEqual(tag.fontSize, 16f, $"{where} : « {players[i]} » trop petit pour la télé");
                    }
                    if (!blind) Photo($"map{map + 1}_{f.x}x{f.y}", f.x, f.y);
                    yield return null;
                }
            }
        }

        /// <summary>Sans fenêtre, l'interface ne se photographie pas : elle passe par la caméra du jeu le temps d'une image (Logs/Prenoms).</summary>
        static void Photo(string name, int w, int h)
        {
            var cam = Camera.main;
            var canvas = HUD.Current.Root.GetComponentInParent<Canvas>().rootCanvas;
            var target = new RenderTexture(w, h, 24);
            cam.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            cam.targetTexture = null;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            File.WriteAllBytes($"Logs/Prenoms/{name}.jpg", tex.EncodeToJPG(90));
            Object.Destroy(tex);
            target.Release();
            Object.Destroy(target);
        }
    }
}
