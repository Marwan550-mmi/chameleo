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
            Assert.AreEqual(new[] { 1, 2, 3, 4, 5, 6 }, signs.Select(s => s.zone.index).ToArray(), "un repère par épreuve à pouvoir");
            Assert.AreEqual(new[] { CharacterId.Caleane, CharacterId.Caleo }, signs[0].Steps, "pont des deux rives");
            Assert.AreEqual(new[] { CharacterId.Calea, CharacterId.Caleon }, signs[3].Steps, "sentier : Caléa puis Caléon");
            Assert.AreEqual(new[] { CharacterId.Caleane, CharacterId.Caleo, CharacterId.Calea, CharacterId.Caleon }, signs[5].Steps, "pont vivant : les quatre");
            Assert.AreEqual(new[] { CharacterId.Calea, CharacterId.Caleane }, signs[2].Steps, "piliers : Caléa puis Caléane");
            Assert.AreEqual(new[] { CharacterId.Caleane, CharacterId.Calea, CharacterId.Caleon, CharacterId.Caleo }, signs[4].Steps, "nid : les quatre");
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

        /// <summary>Palier 3 : le dernier anneau n'existe pour personne avant le prisme ; une Caléane inactive ne bloque pas l'équipe.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Stalactites_le_dernier_anneau_attend_Caleane([Values(false, true)] bool idle)
        {
            yield return Load();
            for (int i = 0; i < 4; i++) Human((CharacterId)i);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(2, true);
            var zone = (Palier3Stalactites)dir.zones[2];
            yield return TestKit.Wait(1f);
            var caleon = ChameleonCharacter.Find(CharacterId.Caleon);
            Assert.IsFalse(zone.RingFound || zone.ring.CanBeTargetedBy(caleon), "anneau caché au départ");
            Assert.IsTrue(zone.ringRenderers.Length == 2 && zone.ringRenderers.All(r => !r.enabled), "rien ne se voit");
            if (idle)
            {
                Human(CharacterId.Caleane).Move = Vector2.right * 0.4f;        // elle a joué, puis pose sa manette
                yield return TestKit.Wait(0.3f);
                Human(CharacterId.Caleane);
                Time.timeScale = 4f;
                yield return TestKit.WaitUntil(() => zone.RingFound, 60f);
                Time.timeScale = 1f;
                Debug.Log($"M3L_ANNEAU Caléane inactive : trouvé {zone.RingFound} à {zone.Elapsed:0} s");
                Assert.IsTrue(zone.RingFound && zone.Elapsed > 40f, "il finit par apparaître, pas avant 45 s");
            }
            else
            {
                var caleane = ChameleonCharacter.Find(CharacterId.Caleane);
                caleane.Teleport(zone.waitPoint.position + Vector3.up * 0.05f, Quaternion.identity);
                yield return TestKit.Wait(0.3f);
                var input = Human(CharacterId.Caleane);
                input.Power = true;
                yield return TestKit.WaitUntil(() => zone.RingFound, 3f);
                Assert.IsTrue(zone.RingFound, "son prisme, depuis la corniche basse, montre l'anneau");
            }
            yield return TestKit.Wait(0.2f);
            Assert.IsTrue(zone.ring.CanBeTargetedBy(caleon) && zone.ringRenderers.All(r => r.enabled), "visible et utilisable par tous");
            Assert.AreEqual(2, zone.RelayDone);
        }

        /// <summary>Palier 1 : trois gangues identiques, le prisme désigne la bonne, une mauvaise se reforme, seul Caléo les brise.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Gangues_le_prisme_designe_la_bonne()
        {
            yield return Load();
            for (int i = 0; i < 4; i++) Human((CharacterId)i);
            var dir = LevelDirector.Current;
            dir.JumpToZone(0, true);
            var zone = (Palier1PontCristal)dir.zones[0];
            yield return TestKit.Wait(0.5f);
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            var wrong = zone.gangues.First(g => g != zone.Truth);
            Assert.IsTrue(zone.gangues.All(g => !g.plate.gameObject.activeSelf), "aucune dalle visible au départ");
            Assert.IsFalse(zone.Truth.ApplyForce(ChameleonCharacter.Find(CharacterId.Calea), Vector3.forward), "trop lourd pour Caléa");
            wrong.ApplyForce(caleo, Vector3.forward);
            yield return TestKit.Wait(0.5f);
            Assert.IsFalse(zone.Freed || wrong.plate.gameObject.activeSelf, "une mauvaise roche ne cache rien");
            yield return TestKit.WaitUntil(() => !wrong.IsOpen, 12f);
            Assert.IsFalse(wrong.IsOpen, "elle se reforme");
            zone.hint.Reveal(5f, ChameleonCharacter.Find(CharacterId.Caleane));
            yield return TestKit.Wait(0.1f);
            Assert.AreEqual(1, zone.RelayDone, "Caléane a trouvé");
            zone.Truth.ApplyForce(caleo, Vector3.forward);
            yield return TestKit.Wait(0.4f);
            Assert.IsTrue(zone.Freed && zone.nearPlate.gameObject.activeSelf, "la dalle est dégagée");
        }

        /// <summary>Palier 3 : un seul pilier creux ; la Vigilance le désigne ; il s'enfonce sous le poids.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Piliers_jumeaux_un_seul_est_creux()
        {
            yield return Load();
            for (int i = 0; i < 4; i++) Human((CharacterId)i);
            var dir = LevelDirector.Current;
            dir.JumpToZone(2, true);
            var zone = (Palier3Stalactites)dir.zones[2];
            yield return TestKit.Wait(0.5f);
            Assert.AreEqual(1, zone.pillars.Count(p => p.fragile));
            Assert.IsFalse(zone.PillarKnown);
            var solid = zone.pillars.First(p => p != zone.Hollow);
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            caleo.Teleport(solid.transform.position + Vector3.up * 0.1f, Quaternion.identity);
            yield return TestKit.Wait(2.5f);
            Assert.IsTrue(caleo.Motor.IsGrounded && solid.IsSolid, "le bon pilier tient");
            var calea = ChameleonCharacter.Find(CharacterId.Calea);
            calea.Teleport(zone.edge.position + Vector3.up * 0.1f, Quaternion.identity);
            yield return TestKit.Wait(0.3f);
            Human(CharacterId.Calea).Power = true;
            yield return TestKit.WaitUntil(() => zone.PillarKnown, 3f);
            Assert.IsTrue(zone.PillarKnown, "Caléa le sent depuis le bord");
            caleo.Teleport(zone.Hollow.transform.position + Vector3.up * 0.1f, Quaternion.identity);
            yield return TestKit.WaitUntil(() => !zone.Hollow.IsSolid, 4f);
            Assert.IsFalse(zone.Hollow.IsSolid, "le pilier creux cède");
        }

        /// <summary>Palier 5 : sous le dôme, la Lucioche est sonnée longtemps ; sans dôme, elle mord et repousse, sans renvoyer au départ.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator Lucioche_le_dome_de_Caleon_la_sonne([Values(false, true)] bool dome)
        {
            yield return Load();
            var inputs = Enumerable.Range(0, 4).ToDictionary(i => (CharacterId)i, i => Human((CharacterId)i));
            var dir = LevelDirector.Current;
            dir.JumpToZone(4, true);
            var zone = (NidLucioche)dir.zones[4];
            var l = zone.lucioche;
            Assert.IsNotNull(l.rig.Model, "modèle chargé");
            Assert.IsNotNull(l.rig.Skin.GetTexture("_BaseMap"), "sa vraie texture");
            Assert.AreEqual(1f, l.rig.Skin.GetColor("_BaseColor").a, "opaque");
            for (int i = 0; i < 4; i++) ChameleonCharacter.Find((CharacterId)i).Teleport(l.Nest + PuzzleZone.Formation(ChameleonCharacter.Find((CharacterId)i)) * 0.7f + Vector3.up * 0.1f, Quaternion.identity);
            yield return TestKit.WaitUntil(() => l.Now == LuciocheDuNid.Mood.Aiming, 15f);
            Assert.IsFalse(l.MarkVisible, "l'ombre ne se voit pas encore");
            yield return TestKit.Wait(1.4f);
            inputs[CharacterId.Caleon].Power = dome;
            yield return TestKit.WaitUntil(() => l.Now == LuciocheDuNid.Mood.Stunned || l.Now == LuciocheDuNid.Mood.Rising, 5f);
            Debug.Log($"M3L_LUCIOCHE dôme {dome} : {l.Now}, touchés {l.Hits}, arrêtée {l.Blocks}, animation {l.rig.Playing}, chutes {dir.Falls}");
            Assert.AreEqual(dome, l.Stunned, "sonnée seulement sous le dôme");
            Assert.AreEqual(dome ? 0 : 1, Mathf.Min(1, l.Hits));
            Assert.AreEqual(0, dir.Falls, "personne n'est renvoyé au départ");
            if (!dome) yield break;
            yield return TestKit.Wait(0.1f);
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            var empty = zone.cocoons.Take(2).First(c => c != zone.Truth);
            Assert.IsTrue(empty.ApplyForce(caleo, Vector3.right), "les cocons cèdent");
            Assert.IsFalse(l.Stunned, "un cocon vide la réveille");
            Assert.AreEqual(0, zone.Round);
            Assert.IsFalse(zone.Truth.ApplyForce(caleo, Vector3.right), "et l'autre se referme à clé");
        }

        /// <summary>Paliers 4 et 6 : aiguilles et braise frappent sans dôme, le dôme les arrête, un caméléon à côté ne risque rien.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Dangers_reguliers_arretes_par_le_dome([Values(3, 5)] int stage, [Values(false, true)] bool dome)
        {
            yield return Load();
            var inputs = Enumerable.Range(0, 4).ToDictionary(i => (CharacterId)i, i => Human((CharacterId)i));
            var dir = LevelDirector.Current;
            dir.JumpToZone(stage, true);
            var zone = dir.zones[stage];
            if (zone is Palier6PontPierre p6) p6.bridge.ForceTight();
            yield return TestKit.Wait(0.3f);
            var h = zone is SentierObscur s ? s.needles[0] : ((Palier6PontPierre)zone).vents[0];
            var caleon = ChameleonCharacter.Find(CharacterId.Caleon);
            yield return TestKit.WaitUntil(() => h.IsStriking, 8f);
            yield return TestKit.WaitUntil(() => !h.IsStriking, 3f);
            caleon.Teleport(h.transform.position + Vector3.up * 0.1f, Quaternion.identity);
            yield return TestKit.WaitUntil(() => h.IsWarning && h.TimeToStrike < 1f, 8f);
            inputs[CharacterId.Caleon].Power = dome;
            yield return TestKit.WaitUntil(() => h.Hits + h.Blocked > 0, 4f);
            Debug.Log($"M3L_DANGER palier {stage + 1} dôme {dome} : touchés {h.Hits}, arrêtés {h.Blocked}");
            if (dome) Assert.IsTrue(h.Hits == 0 && h.Blocked > 0); else Assert.Greater(h.Hits, 0);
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
