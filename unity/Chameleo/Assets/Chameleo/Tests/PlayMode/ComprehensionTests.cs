using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Compréhension (tests joueurs de décembre 2026) : l'information utile apparaît près du caméléon concerné (jauges au-dessus de lui),
    /// et une consigne montre à qui elle s'adresse (prénom coloré, pastille « pour », signal au-dessus du caméléon).
    /// </summary>
    public class ComprehensionTests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [TearDown] public void TearDown() => TestKit.Teardown();

        /// <summary>Après une map chargée : scène vide, pour que le test suivant ne voie ni sa caméra ni son HUD.</summary>
        [UnityTearDown]
        public IEnumerator UnloadLevel()
        {
            Time.timeScale = 1f;
            if (!LevelDirector.Current) yield break;
            if (GameSession.Instance) Object.Destroy(GameSession.Instance.gameObject);
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var sc = SceneManager.GetSceneAt(i);
                if (sc != empty && sc.isLoaded) yield return SceneManager.UnloadSceneAsync(sc);
            }
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
        }

        static void Camera()
        {
            var cam = TestKit.Empty("Camera_Test", new Vector3(0f, 6f, -9f));
            cam.tag = "MainCamera";
            cam.AddComponent<Camera>();
            cam.transform.LookAt(Vector3.up);
        }

        [Test]
        public void Les_prenoms_sont_colores_un_par_un_sans_confondre_Caleo_et_Caleon()
        {
            string s = GameText.TintNames("Caléon protège Caléo et Caléane aide Caléa.", true);
            foreach (var name in GameText.Names) StringAssert.Contains(">" + name + "</color></b>", s, name);
            Assert.AreEqual(CharacterId.Caleo, GameText.Addressee("Caléo, pousse le rondin !"));
            Assert.AreEqual(CharacterId.Caleon, GameText.Addressee("Caléon : ton bouclier !"));
            Assert.IsNull(GameText.Addressee("Le pont de Caléo s'ouvre."), "phrase pour tout le monde");
        }

        [UnityTest]
        public IEnumerator Le_camouflage_et_la_recharge_du_pouvoir_s_affichent_au_dessus_du_cameleon()
        {
            TestKit.FlatGround();
            Camera();
            var gauges = CharacterGauges.Ensure();
            var c = TestKit.Spawn(CharacterId.Caleon, Vector3.zero, out var input);
            yield return TestKit.Wait(0.5f);
            Assert.IsFalse(gauges.Showing(c, out _, out _), "rien au-dessus d'un caméléon au repos");

            input.Camouflage = true;
            yield return TestKit.Wait(1.2f);
            Assert.IsTrue(c.IsCamouflaged);
            Assert.IsTrue(gauges.Showing(c, out bool camo, out _) && camo, "jauge du camouflage visible pendant qu'il se vide");
            input.Camouflage = false;

            yield return TestKit.Press(b => input.Power = b);
            yield return TestKit.Wait(0.5f);
            Assert.IsTrue(gauges.Showing(c, out _, out bool power) && power, "anneau du pouvoir visible pendant l'effet et la recharge");
            Object.Destroy(gauges.gameObject);
        }

        [UnityTest]
        public IEnumerator Une_accroche_se_signale_de_loin_puis_s_allume_a_portee_de_langue()
        {
            TestKit.FlatGround();
            Camera();
            var markers = AnchorMarkers.Ensure();
            var anchor = TestKit.Empty("Accroche_Test", new Vector3(0f, 3f, 2f)).AddComponent<TongueAnchor>();
            var c = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0f, -12f), out _);
            yield return TestKit.Wait(0.6f);
            Assert.IsTrue(markers.Shown(anchor, out bool reach), "repère visible de loin");
            Assert.IsFalse(reach, "petit anneau hors de portée");
            c.Teleport(new Vector3(0f, 0f, 0f), Quaternion.identity);
            yield return TestKit.Wait(0.8f);
            Assert.IsTrue(markers.Shown(anchor, out reach) && reach, "grand anneau à portée de langue");
            Object.Destroy(markers.gameObject);
        }

        static Color LeafColor(Renderer r)
        {
            foreach (var m in r.materials)
                if (m && m.name.StartsWith("M_Feuille_") && !m.name.Contains("Dessous")) return m.GetColor("_BaseColor");
            return Color.clear;
        }

        [UnityTest]
        public IEnumerator Map4_les_feuilles_qui_tiennent_sont_vertes_et_les_fanees_cedent()
        {
            SceneManager.LoadScene("Niveau04_Canopee");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            yield return TestKit.Wait(0.3f);
            var zone = Object.FindAnyObjectByType<Level04.Palier1Feuilles>();
            Assert.AreEqual(GameText.Map4LeavesTitle, zone.title);
            foreach (var leaf in zone.solidLeaves)
                Assert.Less(Vector4.Distance(LeafColor(leaf.GetComponent<Renderer>()), Level04.FragileLeaf.Healthy), 0.05f, $"{leaf.name} : vert franc");
            var fragiles = Object.FindObjectsByType<Level04.FragileLeaf>(FindObjectsSortMode.None);
            Assert.Greater(fragiles.Length, 3);
            foreach (var f in fragiles)
                Assert.Less(Vector4.Distance(LeafColor(f.visual.GetComponent<Renderer>()), Level04.FragileLeaf.Withered), 0.05f, $"{f.visual.name} : fanée");
            foreach (var d in zone.GetComponentsInChildren<DangerMarker>(true)) Assert.AreNotEqual("Feuille fragile", d.label);
        }

        [UnityTest]
        public IEnumerator Bots_laissent_le_joueur_decouvrir_puis_aident()
        {
            SceneManager.LoadScene("Niveau02_ChutesEmeraude");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            int index = System.Array.FindIndex(dir.zones, z => z is Level02.Palier2Rondins);
            Assert.GreaterOrEqual(index, 0, "palier des rondins");
            dir.JumpToZone(index, true);                                     // rondins que seul Caléo pousse (Force)
            var human = ChameleonCharacter.Find(CharacterId.Calea);
            var pad = new ProgrammableInputSource(ControllerKind.Scripted);
            human.SetHumanInput(pad);                                        // un joueur humain (Caléa) qui observe
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            Assert.IsFalse(caleo.IsHuman);
            Time.timeScale = 3f;
            float start = Time.time, used = -1f;
            int uses = caleo.Power.UseCount;
            float nextLog = 0f;
            while (Time.time - start < 45f && used < 0f)
            {
                if (caleo.Power.UseCount > uses) used = Time.time - start;
                // le joueur reste là où il arrive et regarde (il ne résout rien lui-même)
                if (Time.time - start > nextLog)
                {
                    nextLog += 3f;
                    Debug.Log($"RYTHME t={Time.time - start:0} Caléo « {caleo.Bot.Status} » {caleo.Bot.CurrentOrder.action} — retenu {BotPacing.HeldBack}, à {Vector3.Distance(caleo.Feet, human.Feet):0.0} m du joueur");
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"RYTHME BOTS : Caléo (bot) pousse le premier rondin à {used:0.0} s, retenu {BotPacing.HeldBack} images");
            Assert.Greater(BotPacing.HeldBack, 0, "le bot a d'abord laissé chercher le joueur");
            Assert.GreaterOrEqual(used, BotPacing.OwnPowerDelay - 1f, "le temps de regarder avant que la Force résolve l'épreuve");
            Assert.Less(used, BotPacing.OwnPowerDelay + 6f, "puis Caléo agit sans lenteur artificielle (la Force n'appartient qu'à lui)");
        }

        [UnityTest]
        public IEnumerator Une_consigne_montre_a_qui_elle_s_adresse()
        {
            TestKit.FlatGround();
            Camera();
            var gauges = CharacterGauges.Ensure();
            var canvas = UIFactory.ScreenCanvas("HUD_Test", 10);
            TestKit.Created.Add(canvas.gameObject);
            var panel = CaleaGuidePanel.Create((RectTransform)canvas.transform);
            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(1f, 0f, 0f), out _);
            TestKit.Spawn(CharacterId.Caleane, new Vector3(-1f, 0f, 0f), out _);
            yield return TestKit.Wait(0.3f);
            CaleaGuide.ResetAll();
            CaleaGuide.Enabled = true;
            Assert.IsTrue(CaleaGuide.Say("test_pour", "Caléo : pousse le rondin avec ta Force.", GuideKind.Tip));
            yield return TestKit.Wait(0.4f);
            Assert.AreEqual(CharacterId.Caleo, panel.Target, "pastille « pour » au nom de Caléo");
            Assert.IsTrue(gauges.Calling(caleo), "signal qui rebondit au-dessus de Caléo");
            Assert.IsTrue(gauges.Showing(caleo, out _, out _));
            Object.Destroy(gauges.gameObject);
        }
    }
}
