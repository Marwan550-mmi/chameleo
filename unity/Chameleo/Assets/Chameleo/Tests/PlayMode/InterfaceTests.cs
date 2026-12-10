using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Interface : un seul objectif à la fois, jamais deux fois le même, une seule fête par palier réussi, une seule victoire,
    /// messages et bulles sans doublon, sélection des personnages synchronisée.</summary>
    public class InterfaceTests
    {
        [SetUp] public void SetUp() => TestKit.Setup();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            TestKit.Teardown();
            if (GameSession.Instance) Object.Destroy(GameSession.Instance.gameObject);
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                // la scène initiale du lanceur de tests contient son contrôleur : la décharger le figerait
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
        }

        static IEnumerator PlayWholeMap(string scene, float gameSeconds)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            var hud = Object.FindFirstObjectByType<HUD>();
            Assert.IsNotNull(hud, "HUD présent");
            Time.timeScale = 3f;
            float t0 = Time.time;
            int maxPanels = 0, lastZone = -1, stale = 0;
            while (Time.time - t0 < gameSeconds && !dir.LevelFinished)
            {
                yield return null;
                int panels = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Count(r => r.name == "Objectif" && r.gameObject.activeInHierarchy);
                maxPanels = Mathf.Max(maxPanels, panels);
                if (dir.CurrentIndex != lastZone) { lastZone = dir.CurrentIndex; continue; }        // une image pour basculer
                string expected = scene + "/" + dir.CurrentZone.index;
                if (ObjectiveTracker.Current == ObjectiveTracker.State.Active && ObjectiveTracker.ActiveId != expected) stale++;
            }
            yield return TestKit.Wait(1f);
            Time.timeScale = 1f;
            string shown = string.Join(", ", ObjectiveTracker.ShowCount.Select(kv => $"{kv.Key}×{kv.Value}"));
            string cheers = string.Join(", ", ObjectiveTracker.CelebrationCount.Select(kv => $"{kv.Key}×{kv.Value}"));
            Debug.Log($"INTERFACE {scene} : objectifs [{shown}] — fêtes [{cheers}] — bannières {hud.BannerCount} — panneaux max {maxPanels} — décalages {stale} — victoire {hud.VictoryShown}");
            string bots = string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.State} {c.Feet} « {c.Bot?.Status} »"));
            Assert.IsTrue(dir.LevelFinished, $"la map est terminée par les bots (palier {dir.CurrentZone?.index} « {dir.CurrentZone?.title} » : {bots})");
            Assert.AreEqual(1, maxPanels, "un seul panneau d'objectif à l'écran, à chaque image");
            Assert.AreEqual(dir.zones.Length, ObjectiveTracker.ShowCount.Count, "chaque palier affiche son objectif");
            Assert.IsTrue(ObjectiveTracker.ShowCount.Values.All(v => v == 1), $"aucun objectif affiché deux fois ({shown})");
            Assert.IsTrue(ObjectiveTracker.CelebrationCount.Values.All(v => v == 1), $"une seule fête par palier ({cheers})");
            Assert.AreEqual(dir.zones.Length - 1, hud.BannerCount, "une bannière de réussite par palier, pas pour la finale");
            Assert.AreEqual(0, stale, "jamais d'ancien objectif affiché après un changement de palier");
            Assert.IsTrue(hud.VictoryShown, "écran de victoire de la map");
        }

        [UnityTest, Timeout(1200000)] public IEnumerator Map2_objectifs_uniques_et_reussites() { yield return PlayWholeMap("Niveau02_ChutesEmeraude", 600f); }
        [UnityTest, Timeout(1200000)] public IEnumerator Map3_objectifs_uniques_et_reussites() { yield return PlayWholeMap("Niveau03_GrottesLumiere", 600f); }
        [UnityTest, Timeout(1200000)] public IEnumerator Map1_objectifs_uniques_et_reussites() { yield return PlayWholeMap("Niveau01_GrandeForet", 500f); }
        [UnityTest, Timeout(1200000)] public IEnumerator Ancienne_map3_objectifs_uniques_et_reussites() { yield return PlayWholeMap("Niveau03_GrottesCristal", 500f); }
        [UnityTest, Timeout(1200000)] public IEnumerator Map4_objectifs_uniques_et_reussites() { yield return PlayWholeMap("Niveau04_Canopee", 500f); }

        [UnityTest]
        public IEnumerator Reprise_a_un_palier_sans_objectif_eclair_ni_fete()
        {
            SceneManager.LoadScene("Niveau02_ChutesEmeraude");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            LevelDirector.Current.autoTransition = false;
            LevelDirector.Current.JumpToZone(4, true);
            yield return TestKit.Wait(0.5f);
            Assert.AreEqual(0, ObjectiveTracker.CelebrationCount.Count, "les paliers sautés ne sont pas fêtés");
            // au chargement, la map ouvre normalement sur le palier 1 ; les paliers sautés (2 à 4) ne doivent jamais apparaître
            foreach (int skipped in new[] { 2, 3, 4 })
                Assert.IsFalse(ObjectiveTracker.ShowCount.ContainsKey("Niveau02_ChutesEmeraude/" + skipped), $"palier {skipped} sauté : pas d'objectif éclair");
            Assert.AreEqual("Niveau02_ChutesEmeraude/5", ObjectiveTracker.ActiveId, "objectif actif : le palier repris");
            Assert.AreEqual(GameText.For("Niveau02_ChutesEmeraude", 5, "", "").title, Object.FindFirstObjectByType<HUD>().ObjectiveShown);
        }

        [UnityTest]
        public IEnumerator Map1_jauge_attachement_toujours_visible_avec_libelle()
        {
            SceneManager.LoadScene("Niveau01_GrandeForet");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            yield return TestKit.Wait(6f);                                              // bien après l'ancien délai de masquage (2,6 s)
            var hud = Object.FindFirstObjectByType<HUD>();
            var label = hud.GetComponentsInChildren<TMPro.TMP_Text>(true).FirstOrDefault(t => t.name == "Libelle" && t.text == "ATTACHEMENT");
            Assert.IsNotNull(label, "libellé « ATTACHEMENT » sous la jauge");
            Assert.IsTrue(label.gameObject.activeInHierarchy, "libellé affiché");
            var group = label.transform.parent.GetComponentInParent<CanvasGroup>();
            Assert.Greater(group.alpha, 0.99f, "la jauge reste affichée sans événement d'attachement");
            var heart = label.transform.parent as RectTransform;
            Assert.IsFalse(Overlaps(heart, label.rectTransform), "le libellé ne chevauche pas la jauge");
            NotificationCenter.Post(NoticeKind.Success, "Test : une notification sous la jauge");
            yield return TestKit.Wait(0.3f);
            NotificationCenter.Post(NoticeKind.Info, "Test : une deuxième notification, plus longue, qui tient sur deux lignes pour vérifier l'empilement");
            NotificationCenter.Post(NoticeKind.Success, "Test : une troisième notification");
            yield return TestKit.Wait(1.2f);
            var toasts = hud.GetComponentsInChildren<RectTransform>(true).Where(r => r.name == "Notification" && r.gameObject.activeInHierarchy).ToList();
            Assert.IsNotEmpty(toasts, "la notification est affichée");
            for (int i = 0; i < toasts.Count; i++)
                for (int j = i + 1; j < toasts.Count; j++)
                    Assert.IsFalse(Overlaps(toasts[i], toasts[j]), $"deux notifications ne se chevauchent pas ({Corners(toasts[i])} / {Corners(toasts[j])})");
            foreach (var box in toasts)                                      // « Notification » : la carte elle-même (fond et ombre en enfants)
            {
                Assert.IsFalse(Overlaps(heart, box), $"la notification ne recouvre pas la jauge ({Corners(box)} / {Corners(heart)})");
                Assert.IsFalse(Overlaps(label.rectTransform, box), $"la notification ne recouvre pas « ATTACHEMENT » ({Corners(box)} / {Corners(label.rectTransform)})");
            }
        }

        static string Corners(RectTransform r)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            return $"{r.name} x {c[0].x:0}→{c[2].x:0} y {c[0].y:0}→{c[2].y:0}";
        }

        static bool Overlaps(RectTransform a, RectTransform b)
        {
            var ca = new Vector3[4]; var cb = new Vector3[4];
            a.GetWorldCorners(ca); b.GetWorldCorners(cb);
            return ca[0].x < cb[2].x && cb[0].x < ca[2].x && ca[0].y < cb[2].y && cb[0].y < ca[2].y;
        }

        [Test]
        public void Objectif_se_precise_sans_doublon()
        {
            ObjectiveTracker.Reset();
            int refined = 0;
            System.Action onRefine = () => refined++;
            ObjectiveTracker.Refined += onRefine;
            try
            {
                var step = new GameText.Step("Le gardien du pont", "Sous le dôme de Caléon, trouvez la rune et brisez-la !", "Le gardien s'est endormi !");
                ObjectiveTracker.Begin("Test", 5, 6, false, step);
                ObjectiveTracker.Refine("Test", 5, GameText.StepRuneFound);
                ObjectiveTracker.Refine("Test", 5, GameText.StepRuneFound);             // même consigne : ignorée
                ObjectiveTracker.Refine("Test", 4, GameText.StepBridgeDown);            // palier non actif : ignoré
                Assert.AreEqual(1, refined, "une seule mise à jour");
                Assert.AreEqual(GameText.StepRuneFound, ObjectiveTracker.Text.instruction);
                Assert.AreEqual("Le gardien du pont", ObjectiveTracker.Text.title, "le titre du palier ne change pas");
                ObjectiveTracker.Complete("Test", 5);
                ObjectiveTracker.Refine("Test", 5, GameText.StepGuardianAsleep);        // palier terminé : plus de mise à jour
                Assert.AreEqual(1, refined);
            }
            finally { ObjectiveTracker.Refined -= onRefine; ObjectiveTracker.Reset(); }
        }

        [Test]
        public void Notifications_identiques_ne_se_repetent_pas()
        {
            NotificationCenter.Reset();
            Assert.IsTrue(NotificationCenter.Post(NoticeKind.Alert, "Caléa est emportée par le courant !"));
            Assert.IsFalse(NotificationCenter.Post(NoticeKind.Alert, "Caléa est emportée par le courant !"), "même message aussitôt : ignoré");
            Assert.IsTrue(NotificationCenter.Post(NoticeKind.Success, "Le chemin est ouvert !"), "autre message : affiché");
            Assert.AreEqual(2, NotificationCenter.PostedCount);
            Assert.AreEqual(1, NotificationCenter.SuppressedCount);
        }

        [UnityTest]
        public IEnumerator Une_seule_bulle_par_personnage_et_par_message()
        {
            TestKit.FlatGround();
            var c = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.05f, 0f), out _);
            yield return null;
            int before = WorldBubble.ShownCount;
            WorldBubble.Say(c, "Je passe devant !");
            WorldBubble.Say(c, "Je passe devant !");
            yield return null;
            Assert.AreEqual(before + 1, WorldBubble.ShownCount, "la même réplique prolonge la bulle au lieu d'en recréer une");
            Assert.AreEqual(1, Object.FindObjectsByType<WorldBubble>(FindObjectsSortMode.None).Length, "une seule bulle au-dessus du caméléon");
        }

        [UnityTest]
        public IEnumerator Selection_des_personnages_synchronisee_avec_les_cartes()
        {
            SceneManager.LoadScene("Accueil");
            yield return null;
            yield return TestKit.Wait(0.3f);
            var session = GameSession.Ensure();
            session.Assign(CharacterId.Calea, new ProgrammableInputSource(ControllerKind.Scripted), "Léa");
            yield return TestKit.Wait(0.3f);
            var podiums = Object.FindObjectsByType<MenuCharacter>(FindObjectsSortMode.None);
            Assert.AreEqual(4, podiums.Length, "quatre caméléons présentés en 3D");
            Assert.AreEqual(1, podiums.Count(p => p.Selected), "seul le caméléon choisi est mis en avant");
            var owner = GameObject.Find("Carte_Caléa").GetComponentsInChildren<TMPro.TMP_Text>().First(t => t.name == "Joueur");
            Assert.AreEqual("Léa", owner.text, "la carte indique le joueur");
            Assert.IsFalse(session.Assign(CharacterId.Calea, new ProgrammableInputSource(ControllerKind.Scripted), "Tom"), "Caléa ne peut pas être prise deux fois");
        }
        [UnityTest]
        public IEnumerator Menus_accueil_mondes_equipe_et_retour()
        {
            var session = GameSession.Ensure();
            for (int i = 0; i < 4; i++) session.Unassign((CharacterId)i);
            SceneManager.LoadScene("Accueil");
            yield return null;
            yield return TestKit.Wait(0.5f);
            var menu = Object.FindFirstObjectByType<TitleScreen>();
            Assert.AreEqual(TitleScreen.Page.Home, menu.Current, "on arrive sur l'accueil");
            Assert.IsNotNull(GameObject.Find("Page_Accueil"), "page d'accueil affichée");
            menu.Go(TitleScreen.Page.Worlds);
            yield return TestKit.Wait(0.6f);
            Assert.IsNotNull(GameObject.Find("Page_Mondes"), "choix du monde affiché");
            Assert.AreEqual(4, Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Count(r => r.name.StartsWith("Monde_") && r.gameObject.activeInHierarchy), "quatre mondes présentés");
            Assert.IsNull(GameObject.Find("Page_Accueil"), "l'accueil s'est effacé");
            MapCatalog.Select(2);
            menu.Go(TitleScreen.Page.Team);
            yield return TestKit.Wait(0.6f);
            Assert.IsNotNull(GameObject.Find("Page_Equipe"), "équipe affichée");
            Assert.AreEqual(4, Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Count(r => r.name.StartsWith("Carte_") && r.gameObject.activeInHierarchy), "une plaque par caméléon");
            menu.Back();
            yield return TestKit.Wait(0.6f);
            Assert.AreEqual(TitleScreen.Page.Worlds, menu.Current, "Échap ramène au choix du monde");
            MapCatalog.Select(0);
        }

        [UnityTest]
        public IEnumerator Pause_portraits_du_HUD_et_repliques_limitees()
        {
            SceneManager.LoadScene("Niveau02_ChutesEmeraude");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            yield return TestKit.Wait(1f);
            Assert.AreEqual(4, Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Count(r => r.name.StartsWith("Joueur_") && r.gameObject.activeInHierarchy), "un portrait par caméléon dans le HUD");

            var pause = Object.FindFirstObjectByType<PauseMenu>();
            pause.Open();
            yield return null;
            Assert.IsTrue(PauseMenu.Paused, "pause ouverte");
            Assert.AreEqual(0f, Time.timeScale, "le jeu est arrêté");
            pause.Resume();
            yield return null;
            Assert.IsFalse(PauseMenu.Paused);
            Assert.AreEqual(1f, Time.timeScale, "le jeu reprend");

            // les bots parlent aussi pendant ce temps : on attend qu'une réplique passe, puis on vérifie qu'une seconde est retenue
            var a = ChameleonCharacter.Find(CharacterId.Caleon);
            var b = ChameleonCharacter.Find(CharacterId.Caleane);
            bool first = false;
            float t0 = Time.time;
            // réplique d'encouragement : depuis décembre 2026, les frères ne donnent plus de consignes (« Par ici ! » n'est plus dans leur bouche)
            while (!first && Time.time - t0 < 30f)
            {
                first = DialogueDirector.Request(a, DialogueMoment.Encourage);
                if (!first) yield return null;
            }
            int spoken = DialogueDirector.SpokenCount;
            bool second = DialogueDirector.Request(b, DialogueMoment.Encourage);
            string recent = string.Join(" | ", WorldBubble.History.Where(r => r.kind == BubbleKind.Dialogue).Reverse().Take(8).Select(r => r.anchor + ":" + r.text));
            Assert.IsTrue(first, $"une réplique finit par passer (directeur {(DialogueDirector.Instance ? "présent" : "ABSENT")}, répliques {DialogueDirector.SpokenCount}, dernières : {recent})");
            Assert.IsFalse(second, "une seconde réplique aussitôt après est retenue (pas de bavardage)");
            Assert.AreEqual(spoken, DialogueDirector.SpokenCount);
        }
    }
}
