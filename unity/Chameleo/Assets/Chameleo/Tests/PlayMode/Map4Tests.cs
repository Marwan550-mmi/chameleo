using System.Collections;
using System.Linq;
using Chameleo.Level02;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Map 4 « La canopée » jouée par quatre bots dans la vraie scène, et menu de choix des maps.</summary>
    public class Map4BotsTests
    {
        const string Scene = "Niveau04_Canopee";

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
                if (s != empty && s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
            }
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
        }

        static IEnumerator LoadLevel()
        {
            SceneManager.LoadScene(Scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            Assert.IsNotNull(LevelDirector.Current, "scène de la map 4 chargée");
        }

        [UnityTest]
        public IEnumerator Scene_map4_charge_ses_paliers_et_pose_les_cameleons()
        {
            yield return LoadLevel();
            yield return TestKit.Wait(0.5f);
            Assert.AreEqual(5, LevelDirector.Current.zones.Length, "quatre paliers et la finale");
            foreach (var c in ChameleonCharacter.All) Assert.IsTrue(c.Motor.IsGrounded, $"{c.DisplayName} posé au sol ({c.Feet})");
        }

        static IEnumerator PlayZone(int index, float timeout)
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(index, true);
            Time.timeScale = 3f;
            var zone = dir.zones[index];
            float start = Time.time;
            yield return TestKit.WaitUntil(() => zone.IsComplete, timeout);
            Time.timeScale = 1f;
            string status = string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.State} {c.Feet} « {c.Bot.Status} »"));
            Debug.Log($"MAP4 PALIER {zone.index} ({zone.title}) : {(zone.IsComplete ? "réussi" : "ÉCHEC")} en {Time.time - start:0} s de jeu — chutes {dir.Falls} — {status}");
            Assert.IsTrue(zone.IsComplete, $"map 4, palier {zone.index} « {zone.title} » non terminé par les bots. État : {status}");
        }

        [UnityTest] public IEnumerator M4_Palier1_feuilles_et_branche_de_Caleo() { yield return PlayZone(0, 200f); }
        [UnityTest] public IEnumerator M4_Palier2_catapulte_et_traversee_de_Caleo() { yield return PlayZone(1, 200f); }
        [UnityTest] public IEnumerator M4_Palier3_rodeur_et_abris() { yield return PlayZone(2, 220f); }
        [UnityTest] public IEnumerator M4_Palier4_pont_de_corde_dans_le_vent() { yield return PlayZone(3, 200f); }

        [UnityTest]
        public IEnumerator M4_Finale_sur_la_souche()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(4, true);
            Time.timeScale = 3f;
            yield return TestKit.WaitUntil(() => dir.LevelFinished, 150f);
            Time.timeScale = 1f;
            Assert.IsTrue(dir.LevelFinished, "les quatre bots se réunissent sur la souche et la map 4 se termine");
        }

        [Test]
        public void Menu_propose_les_quatre_maps_dans_l_ordre()
        {
            Assert.AreEqual(new[] { "Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere", "Niveau04_Canopee" },
                            MapCatalog.Maps.Select(m => m.scene).ToArray());
            MapCatalog.Select(0);
            MapCatalog.Step(-1);
            Assert.AreEqual("Niveau04_Canopee", MapCatalog.Current.scene, "◀ depuis la map 1 revient à la map 4");
            MapCatalog.Step(1);
            Assert.AreEqual("Niveau01_GrandeForet", MapCatalog.Current.scene);
            Assert.AreEqual("Niveau02_ChutesEmeraude", MapCatalog.NextOf("Niveau01_GrandeForet"), "la map 1 enchaîne sur la map 2");
            Assert.AreEqual("Niveau03_GrottesLumiere", MapCatalog.NextOf("Niveau02_ChutesEmeraude"), "la map 2 enchaîne sur la nouvelle map 3");
            Assert.AreEqual("Niveau04_Canopee", MapCatalog.NextOf("Niveau03_GrottesLumiere"));
            Assert.AreEqual("Accueil", MapCatalog.NextOf("Niveau04_Canopee"), "fin de campagne : retour à l'accueil");
            Assert.IsFalse(Application.CanStreamedLevelBeLoaded("Niveau03_GrottesCristal"), "l'ancienne map 3 est introuvable");
            Assert.IsNull(Resources.Load<Sprite>("Chameleo/Mondes/Niveau03_GrottesCristal"), "ni son image de monde");
        }
    }
}
