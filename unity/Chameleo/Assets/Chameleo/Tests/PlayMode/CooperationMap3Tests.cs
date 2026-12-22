using System.Collections;
using System.Linq;
using Chameleo.Level01;
using Chameleo.Level03;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Map 3 (grottes de lumière) : repères des pouvoirs, commandes jamais retenues, levier révélé puis tiré.</summary>
    public class CooperationMap3Tests
    {
        const string Scene = "Niveau03_GrottesLumiere";

        [SetUp] public void SetUp() => TestKit.Setup();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            TestKit.RestoreScreen();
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

        static IEnumerator Load()
        {
            yield return TestKit.TvScreen();
            SceneManager.LoadScene(Scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            LevelDirector.Current.autoTransition = false;
        }

        static ProgrammableInputSource Human(CharacterId id)
        {
            var input = new ProgrammableInputSource(ControllerKind.Gamepad);
            ChameleonCharacter.Find(id).SetHumanInput(input);
            return input;
        }

        [UnityTest]
        public IEnumerator Reperes_au_sol_des_pouvoirs_et_aucune_presentation_bloquante()
        {
            yield return Load();
            Assert.AreEqual(0, TrialTeaserCatalog.CountFor(Scene), "aucune présentation qui retient les commandes");
            var signs = Object.FindObjectsByType<PowerFloorSign>(FindObjectsSortMode.None).OrderBy(s => s.zone.index).ToArray();
            Assert.AreEqual(new[] { 1, 2, 4, 6 }, signs.Select(s => s.zone.index).ToArray(), "un repère par épreuve à pouvoir");
            Assert.AreEqual(new[] { CharacterId.Caleane, CharacterId.Caleo }, signs[3].Steps, "pont vivant : Caléane puis Caléo");
            foreach (var s in signs)
                Assert.IsTrue(Physics.Raycast(s.transform.position + Vector3.up, Vector3.down, 1.3f, Layers.SolidMask, QueryTriggerInteraction.Ignore),
                              $"repère du palier {s.zone.index} posé sur le sol ({s.transform.position})");
        }

        [UnityTest]
        public IEnumerator Pont_vivant_Caleo_ne_tire_le_levier_qu_apres_le_prisme_de_Caleane()
        {
            yield return Load();
            for (int i = 0; i < 4; i++) Human((CharacterId)i);
            var dir = LevelDirector.Current;
            dir.JumpToZone(5, true);
            var zone = (Palier6PontPierre)dir.zones[5];
            yield return TestKit.Wait(1f);
            Assert.IsFalse(zone.LeverFound, "levier caché au départ");
            Assert.IsTrue(zone.leverHint.glowRenderers.All(r => !r.enabled), "rien ne se voit dans le noir");
            Assert.IsFalse(zone.bridge.ApplyForce(ChameleonCharacter.Find(CharacterId.Caleo), Vector3.forward), "Caléo ne peut pas tirer ce qu'il ne voit pas");
            zone.leverHint.Reveal(5f, ChameleonCharacter.Find(CharacterId.Caleane));
            yield return TestKit.Wait(0.2f);
            Assert.IsTrue(zone.LeverFound && zone.leverHint.glowRenderers.All(r => r.enabled), "révélé pour de bon");
            Assert.AreEqual(1, zone.RelayDone);
            Assert.IsTrue(zone.bridge.ApplyForce(ChameleonCharacter.Find(CharacterId.Caleo), Vector3.forward), "Caléo le tire");
            yield return TestKit.WaitUntil(() => zone.bridge.IsTight, 5f);
            Assert.AreEqual(2, zone.RelayDone);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Pont_vivant_une_Caleane_inactive_ne_bloque_pas_l_equipe()
        {
            yield return Load();
            Human(CharacterId.Caleane);                                    // une joueuse qui ne fait rien
            var dir = LevelDirector.Current;
            dir.JumpToZone(5, true);
            var zone = (Palier6PontPierre)dir.zones[5];
            Time.timeScale = 3f;
            float start = Time.time;
            yield return TestKit.WaitUntil(() => zone.bridge.IsTight, 80f);
            Time.timeScale = 1f;
            Debug.Log($"M3L_PONT Caléane inactive : pont levé {zone.bridge.IsTight} en {Time.time - start:0} s");
            Assert.IsTrue(zone.bridge.IsTight, "le levier finit par apparaître, Caléo le tire");
        }

        /// <summary>La créature plonge à heure fixe : ni la traversée ni l'attente au pont vivant ne doivent être frappées (Chrome, 22/12 : 4 chutes au palier 6).</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Chose_du_noir_aucune_chute_quel_que_soit_le_moment_d_arrivee([Values(0f, 1.25f, 2.5f, 3.75f, 5f, 6.25f)] float arrival)
        {
            yield return Load();
            var dir = LevelDirector.Current;
            dir.JumpToZone(4, true);
            var zone = (ShelterCrossing)dir.zones[4];
            var predator = zone.predator;
            predator.phase = Mathf.Repeat(arrival - Time.time, predator.period);
            var falls = new System.Collections.Generic.List<string>();
            void OnFell(ChameleonCharacter c) =>
                falls.Add($"{c.Id} {c.Feet} t={zone.Elapsed:0.0} cible {predator.Target} camouflé {c.IsCamouflaged} « {(c.Bot ? c.Bot.Status : "")} »");
            GameEvents.CharacterFell += OnFell;
            float start = Time.time;
            yield return TestKit.WaitUntil(() => dir.zones[5].IsComplete, 120f);
            GameEvents.CharacterFell -= OnFell;
            Debug.Log($"M3L_CHOSE arrivée {arrival} : terminé {dir.zones[5].IsComplete} en {Time.time - start:0} s, plongeons {predator.Dives}, chutes {falls.Count} {string.Join(" / ", falls)}");
            Assert.IsTrue(zone.IsComplete && dir.zones[5].IsComplete);
            Assert.AreEqual(0, falls.Count, string.Join(" / ", falls));
        }

        /// <summary>Du pont vivant à la victoire : personne ne tombe, scène finale comprise (Chrome, 22/12 : 4 chutes comptées à la fin).</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator Finale_personne_ne_tombe()
        {
            yield return Load();
            var dir = LevelDirector.Current;
            var falls = new System.Collections.Generic.List<string>();
            bool done = false;
            void OnFell(ChameleonCharacter c) => falls.Add($"{c.Id} « {c.LastFallReason} » en {c.Feet}, palier {dir.CurrentIndex + 1}, état {c.State}");
            void OnDone() => done = true;
            GameEvents.CharacterFell += OnFell;
            GameEvents.LevelCompleted += OnDone;
            dir.JumpToZone(5, true);
            yield return TestKit.WaitUntil(() => done, 120f);
            GameEvents.CharacterFell -= OnFell;
            GameEvents.LevelCompleted -= OnDone;
            Debug.Log($"M3L_FIN victoire {done}, chutes {falls.Count} {string.Join(" / ", falls)}");
            Assert.IsTrue(done, "victoire");
            Assert.AreEqual(0, falls.Count, string.Join(" / ", falls));
        }

        /// <summary>
        /// Un joueur pose sa manette pendant qu'un autre joue : un bot le relaie et l'épreuve (paliers 1 et 2, où chacun est attendu) se
        /// termine. Un joueur seul qui s'arrête, lui, est attendu : c'est voulu, les bots ne jouent pas à sa place.
        /// </summary>
        [UnityTest, Timeout(200000)]
        public IEnumerator Joueur_absent_relaye_l_epreuve_se_termine([Values(0, 1)] int stage, [Values] CharacterId idle)
        {
            yield return Load();
            Human(idle);
            var activeId = idle == CharacterId.Calea ? CharacterId.Caleon : CharacterId.Calea;
            var active = Human(activeId);
            var absent = ChameleonCharacter.Find(idle);
            var dir = LevelDirector.Current;
            dir.JumpToZone(stage, true);
            var zone = dir.zones[stage];
            Time.timeScale = 4f;
            float start = Time.time;
            for (float t = 0f; t < GameplayTuning.AutoPilotAbsentDelay + 8f && !absent.IsAutoPiloted; t += Time.deltaTime)
            {
                active.Move = Mathf.Repeat(t, 6f) < 0.3f ? Vector2.right * 0.4f : Mathf.Repeat(t, 6f) < 0.6f ? Vector2.left * 0.4f : Vector2.zero;
                yield return null;
            }
            bool relayed = absent.IsAutoPiloted;
            float relayedAt = Time.time - start;
            ChameleonCharacter.Find(activeId).SetHumanInput(null);          // le joueur actif joue l'épreuve (confié à son bot)
            yield return TestKit.WaitUntil(() => zone.IsComplete, 90f);
            Time.timeScale = 1f;
            string where = string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.Id} {c.Feet} « {(c.Bot ? c.Bot.Status : "")} »"));
            Debug.Log($"M3L_ABSENT palier {stage + 1}, {idle} : relayé {relayed} à {relayedAt:0} s, terminé {zone.IsComplete} à {Time.time - start:0} s, encore relayé {absent.IsAutoPiloted} — {where}");
            Assert.IsTrue(relayed, "un bot relaie le joueur absent");
            Assert.IsTrue(zone.IsComplete, where);
        }
    }
}
