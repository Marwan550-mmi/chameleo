using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Chameleo.Level01;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Écran dégagé (22/12/2026) : ordre des pouvoirs au sol seulement, un indice par palier et seulement si l'équipe bloque.</summary>
    public class IndicesTests
    {
        const string Map1 = "Niveau01_GrandeForet", Map3 = "Niveau03_GrottesLumiere";
        const int Leviers = 5;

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
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
        }

        static IEnumerator Load(string scene, bool idlePlayers)
        {
            yield return TestKit.TvScreen();
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && HUD.Current, 20f);
            LevelDirector.Current.autoTransition = false;
            if (idlePlayers) foreach (var c in ChameleonCharacter.All) c.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));
        }

        static CaleaTutor Tutor => Object.FindFirstObjectByType<CaleaTutor>();

        [UnityTest, Timeout(300000)]
        public IEnumerator Chaque_epreuve_a_pouvoirs_a_son_repere_au_sol_et_aucun_panneau(
            [Values("Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere", "Niveau04_Canopee")] string scene)
        {
            yield return Load(scene, true);
            var dir = LevelDirector.Current;
            var signs = Object.FindObjectsByType<PowerFloorSign>(FindObjectsSortMode.None);
            var problems = new List<string>();
            for (int i = 0; i < dir.zones.Length; i++)
            {
                var steps = PowerSigns.StepsOf(dir.zones[i]);
                if (steps == null) continue;
                var mine = signs.Where(s => s.zone == dir.zones[i]).ToArray();
                string where = $"{scene} palier {i + 1}";
                if (mine.Length != 1) { problems.Add($"{where} : {mine.Length} repère(s)"); continue; }
                dir.JumpToZone(i, true);
                yield return TestKit.Wait(2.5f);
                var view = Camera.main.WorldToViewportPoint(mine[0].transform.position);
                if (view.y > 0.97f)                                            // posé plus loin sur le chemin (grotte, palier 1) : vu en marchant vers lui
                {
                    Vector3 before = mine[0].transform.position - dir.zones[i].exitLine.forward * 5f;
                    for (int k = 0; k < 4; k++) ChameleonCharacter.All[k].Teleport(before + Vector3.right * (k - 1.5f) + Vector3.up * 0.1f, Quaternion.identity);
                    yield return TestKit.Wait(2f);
                }
                Assert.IsNull(PowerRelay.Instance, "aucun panneau de pouvoirs");
                var v = Camera.main.WorldToViewportPoint(mine[0].transform.position);
                Debug.Log($"INDICES_REPERE {where} : {string.Join(" → ", mine[0].Steps)} en {mine[0].transform.position}, à l'écran {v}, allumé {mine[0].Shown:0.0}");
                CollectionAssert.AreEqual(steps, mine[0].Steps, where);
                if (mine[0].Shown < 0.9f) problems.Add($"{where} : éteint");
                if (v.z <= 0f || v.x < 0.03f || v.x > 0.97f || v.y < 0.03f || v.y > 0.97f) problems.Add($"{where} : hors de l'écran {v}");
                foreach (Transform pip in mine[0].transform)
                    if (pip.name.StartsWith("Pastille_") && !Physics.SphereCast(pip.position + Vector3.up, 0.15f, Vector3.down, out _, 1.4f, Layers.SolidMask, QueryTriggerInteraction.Ignore))
                        problems.Add($"{where} : {pip.name} dans le vide en {pip.position} (sol dessous : {(Physics.Raycast(pip.position + Vector3.up * 3f, Vector3.down, out var h, 20f, ~0, QueryTriggerInteraction.Ignore) ? h.collider.name + " " + h.point + " calque " + h.collider.gameObject.layer : "rien")}, caméra {PowerFloorSign.ViewAway()})");
            }
            Assert.IsEmpty(problems, string.Join(" ; ", problems));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Equipe_bloquee_un_seul_indice_sur_le_cote_puis_remise_a_zero()
        {
            yield return Load(Map1, true);
            var dir = LevelDirector.Current;
            dir.JumpToZone(Leviers, true);
            yield return TestKit.Wait(1f);
            Time.timeScale = 3f;
            yield return TestKit.WaitUntil(() => Tutor.StuckFor > CaleaTutor.StuckDelay - 4f, 60f);
            Assert.AreEqual(0, Tutor.Given, "pas d'indice avant 45 s");
            Assert.AreEqual(0f, HUD.ToastArea.width, "aucune bulle à l'écran");
            yield return TestKit.WaitUntil(() => HUD.Current.HintShown, 12f);
            Time.timeScale = 1f;
            Assert.IsTrue(HUD.Current.HintShown, "bloqués : l'indice apparaît");
            yield return TestKit.Wait(0.6f);
            var area = HUD.ToastArea;
            Debug.Log($"INDICES_PLACE x {area.xMin:0.00}→{area.xMax:0.00}, y {area.yMin:0.00}→{area.yMax:0.00}");
            Assert.Greater(area.xMin, 0.7f, "sur le côté droit");
            Assert.LessOrEqual(area.xMax, 1f);
            Assert.Greater(area.yMin, 0.6f, "au-dessus de l'action");
            var corners = new Vector3[4];
            HUD.Current.AffectionBox.GetWorldCorners(corners);
            Assert.Less(area.yMax * Screen.height, corners[0].y + 1f, "sous la jauge d'attachement");
            foreach (var c in ChameleonCharacter.All)
            {
                var p = Camera.main.WorldToViewportPoint(c.Center);
                Assert.IsFalse(area.Contains(new Vector2(p.x, p.y)), $"{c.Id} reste visible");
            }
            yield return TestKit.WaitUntil(() => !HUD.Current.HintShown, 10f);
            Assert.IsFalse(HUD.Current.HintShown, "il s'en va seul");
            Time.timeScale = 4f;
            yield return TestKit.Wait(130f);
            Assert.AreEqual(1, Tutor.Given, "jamais répété ni remplacé dans le même palier");
            // palier suivant : le compte repart, l'indice revient seulement après un nouveau blocage, et part dès que l'équipe avance
            dir.JumpToZone(Leviers + 1, true);
            yield return TestKit.Wait(2f);
            Assert.IsFalse(Tutor.GivenHere, "palier suivant : remis à zéro");
            foreach (var c in ChameleonCharacter.All) c.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));
            // le gardien a sa consigne d'arrivée (35 s) ; l'indice d'équipe bloquée vient après, une fois
            yield return TestKit.WaitUntil(() => Tutor.Given == 2, 150f);
            Time.timeScale = 1f;
            Assert.AreEqual(2, Tutor.Given, "un indice pour ce palier aussi");
            ObjectiveTracker.Refine(Map1, dir.CurrentZone.index, "Étape franchie (test)");
            yield return TestKit.Wait(0.3f);
            Assert.IsFalse(HUD.Current.HintShown, "l'équipe avance : il disparaît aussitôt");
            // nouvelle partie
            yield return Load(Map1, true);
            Assert.AreEqual(0, Tutor.Given, "nouvelle partie : plus rien du compte précédent");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Aucun_indice_tant_que_l_equipe_progresse()
        {
            yield return Load(Map1, true);
            var dir = LevelDirector.Current;
            dir.JumpToZone(Leviers, true);
            Time.timeScale = 4f;
            for (int i = 0; i < 5; i++)
            {
                yield return TestKit.Wait(30f);
                ObjectiveTracker.Refine(Map1, dir.CurrentZone.index, $"Étape {i} (test)");
            }
            Assert.AreEqual(0, Tutor.Given, "150 s de jeu avec une étape toutes les 30 s : aucun indice");
            Assert.AreEqual(0f, HUD.ToastArea.width);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Langue_mention_discrete_seulement_au_bord_du_gouffre()
        {
            yield return Load(Map3, true);
            var dir = LevelDirector.Current;
            dir.JumpToZone(2, true);
            yield return TestKit.Wait(1.5f);
            var course = (Chameleo.Level03.CrossingCourse)dir.zones[2];
            var first = course.crossings[0];
            var anchor = first.anchors[0];
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            Assert.IsNull(AnchorMarkers.Instance.Chip(anchor), "loin du gouffre : aucune mention");
            caleo.Teleport(first.takeoff.position + Vector3.up * 0.05f, Quaternion.identity);
            yield return TestKit.WaitUntil(() => AnchorMarkers.Instance.Chip(anchor) != null, 3f);
            var cam = Camera.main.WorldToViewportPoint(anchor.AttachPoint);
            float gap = anchor.Nearest(out var nearest, out bool reach);
            Debug.Log($"INDICES_LANGUE accroche {anchor.name} active {anchor.active}, écran {cam}, plus proche {nearest?.Id} à {gap:0.0} m, à portée {reach}, Caléo {caleo.Feet} {caleo.State} sol {caleo.Motor.IsGrounded}, " +
                      $"nécessaire {TonguePrompt.NeededToPass(caleo, anchor.AttachPoint)}, repère visible {AnchorMarkers.Instance.Shown(anchor, out _)}, film {TrailerCamera.Active}");
            Assert.AreEqual("Utiliser la langue", AnchorMarkers.Instance.Chip(anchor), "au bord, à portée : la langue est indispensable");
            Assert.IsTrue(AnchorMarkers.Instance.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i => i.name == "Logo_Langue" && i.sprite), "avec le logo du téléphone");
            caleo.Teleport(first.landing.position + Vector3.up * 0.05f, Quaternion.identity);
            yield return TestKit.WaitUntil(() => AnchorMarkers.Instance.Chip(anchor) == null, 3f);
            Assert.IsNull(AnchorMarkers.Instance.Chip(anchor), "passé de l'autre côté : elle disparaît");
        }
    }
}
