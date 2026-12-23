using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Chameleo.Canopee;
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

        static bool InImage(ChameleonCharacter c)
        {
            var v = Camera.main.WorldToViewportPoint(c.Center);
            return v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;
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
            float hidden = 0f;
            var who = new Dictionary<string, float>();
            var falls = new List<string>();
            void Fell(ChameleonCharacter c) => falls.Add($"{c.DisplayName} depuis {c.FallSpot} « {c.Bot.Status} » {c.LastFallReason} à {Time.time - start:0} s");
            GameEvents.CharacterFell += Fell;
            while (!zone.IsComplete && Time.time - start < timeout)
            {
                var lost = Time.time - start > 3f ? ChameleonCharacter.All.Where(c => !c.IsRespawning && !InImage(c)).ToList() : new List<ChameleonCharacter>();
                if (lost.Count > 0) hidden += Time.deltaTime;
                foreach (var c in lost)
                {
                    string key = $"{c.DisplayName} « {c.Bot.Status} »";
                    who[key] = who.TryGetValue(key, out float t) ? t + Time.deltaTime : Time.deltaTime;
                }
                yield return null;
            }
            Time.timeScale = 1f;
            GameEvents.CharacterFell -= Fell;
            string status = string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.State} {c.Feet} « {c.Bot.Status} »"));
            Debug.Log($"MAP4 PALIER {zone.index} ({zone.title}) : {(zone.IsComplete ? "réussi" : "ÉCHEC")} en {Time.time - start:0} s de jeu — chutes {dir.Falls} [{string.Join(" ; ", falls)}] — quelqu'un hors image {hidden:0.0} s [{string.Join(", ", who.Select(w => $"{w.Key} {w.Value:0.0} s"))}] — {status}");
            Assert.Less(hidden, 2.5f, "les quatre restent à l'image");
            Assert.IsTrue(zone.IsComplete, $"map 4, palier {zone.index} « {zone.title} » non terminé par les bots. État : {status}");
        }

        [UnityTest] public IEnumerator M4_Palier1_le_ruisseau_tari() { yield return PlayZone(0, 150f); }
        [UnityTest] public IEnumerator M4_Palier2_le_jardin_de_lune() { yield return PlayZone(1, 200f); }
        [UnityTest] public IEnumerator M4_Palier3_le_defile_des_epines() { yield return PlayZone(2, 220f); }
        [UnityTest] public IEnumerator M4_Palier4_l_ascension() { yield return PlayZone(3, 220f); }

        /// <summary>Ordre imposé : les quatre se réunissent, la fusion, puis seulement le combat, en trois actes et un dernier geste, puis la fin.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator M4_Finale_fusion_puis_combat_de_Venon_puis_fin()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(4, true);
            var finale = (FinaleCouronne)dir.zones[4];
            Time.timeScale = 2f;
            yield return TestKit.WaitUntil(() => FusionCinematic.Current == FusionCinematic.Step.Birth, 90f);
            Assert.IsNull(CombatVenon.Current, "pas de combat avant la fusion");
            Assert.IsFalse(finale.venon.Shown, "Venon dort encore");
            yield return TestKit.WaitUntil(() => CombatVenon.Current && CombatVenon.Current.Act == CombatVenon.Acte.Morsure, 60f);
            var fight = CombatVenon.Current;
            Assert.IsNotNull(fight, "le combat suit la fusion");
            Assert.AreEqual(FusionCinematic.Step.Done, FusionCinematic.Current, "la fusion est terminée avant le combat");
            Assert.IsTrue(finale.venon.Shown && finale.fusion.creature.Visible, "les deux adversaires sont là");
            var acts = new List<CombatVenon.Acte>();
            float start = Time.time;
            while (!dir.LevelFinished && Time.time - start < 420f)
            {
                if (fight && (acts.Count == 0 || acts[acts.Count - 1] != fight.Act)) acts.Add(fight.Act);
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"MAP4 COMBAT {(dir.LevelFinished ? "gagné" : "NON TERMINÉ")} en {Time.time - start:0} s — actes {string.Join(">", acts)} — coups {fight.Hits}, blessures {fight.Wounds}, reprises {fight.Restarts}");
            CollectionAssert.AreEqual(new[] { CombatVenon.Acte.Morsure, CombatVenon.Acte.Venin, CombatVenon.Acte.Brume, CombatVenon.Acte.Coeur, CombatVenon.Acte.Paix }, acts);
            Assert.AreEqual(6, fight.Hits, "six coups réussis, six fleurs");
            Assert.IsTrue(finale.blooms.All(b => b.gameObject.activeSelf), "la Couronne a refleuri");
            Assert.IsTrue(dir.LevelFinished, "la map 4 se termine");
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
