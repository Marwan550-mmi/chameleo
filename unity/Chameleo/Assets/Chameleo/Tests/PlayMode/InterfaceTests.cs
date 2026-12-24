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
            TestKit.RestoreScreen();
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
            var falls = new System.Collections.Generic.List<string>();
            System.Action<ChameleonCharacter> fell = c => falls.Add($"{Time.time - t0:0}s p{dir.CurrentIndex + 1} {c.DisplayName} {c.LastFallReason} {c.Feet:F0}");
            GameEvents.CharacterFell += fell;
            float nextNote = 0f;
            int maxPanels = 0, lastZone = -1, stale = 0;
            while (Time.time - t0 < gameSeconds && !dir.LevelFinished)
            {
                yield return null;
                if (Time.time - t0 > 150f && Time.time > nextNote)                              // trop long : où en est chacun ?
                {
                    nextNote = Time.time + 5f;
                    Debug.Log($"INTERFACE LENT {scene} {Time.time - t0:0}s p{dir.CurrentIndex + 1} : " + string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.State} {c.Feet:F1} v{c.Motor.HorizontalVelocity.magnitude:F1} « {c.Bot?.Status} » retenu {CameraFrameLimit.Held(c):F1} libre {GroupCamera.Main.IsReleased(c)}")));
                }
                int panels = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Count(r => r.name == "Objectif" && r.gameObject.activeInHierarchy);
                maxPanels = Mathf.Max(maxPanels, panels);
                if (dir.CurrentIndex != lastZone) { lastZone = dir.CurrentIndex; continue; }        // une image pour basculer
                string expected = scene + "/" + dir.CurrentZone.index;
                if (ObjectiveTracker.Current == ObjectiveTracker.State.Active && ObjectiveTracker.ActiveId != expected) stale++;
            }
            yield return TestKit.Wait(1f);
            Time.timeScale = 1f;
            GameEvents.CharacterFell -= fell;
            Debug.Log($"INTERFACE CHUTES {scene} {Time.time - t0:0}s : {falls.Count} — {string.Join(", ", falls)}");
            string shown = string.Join(", ", ObjectiveTracker.ShowCount.Select(kv => $"{kv.Key}×{kv.Value}"));
            string cheers = string.Join(", ", ObjectiveTracker.CelebrationCount.Select(kv => $"{kv.Key}×{kv.Value}"));
            Debug.Log($"INTERFACE {scene} : objectifs [{shown}] — fêtes [{cheers}] — bannières {hud.BannerCount} — panneaux max {maxPanels} — décalages {stale} — victoire {hud.VictoryShown}");
            string bots = string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.State} {c.Feet} « {c.Bot?.Status} »"));
            Assert.IsTrue(dir.LevelFinished, $"la map est terminée par les bots (palier {dir.CurrentZone?.index} « {dir.CurrentZone?.title} » : {bots})");
            Assert.AreEqual(0, maxPanels, "plus de panneau d'objectif permanent (consigne au milieu, une seule fois)");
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

        /// <summary>
        /// Une réplique dite pendant l'annonce du palier (« Attention ! 3 dangers » au début de la porte de ronces) ne s'écrit pas sur
        /// le titre : la bulle passe sous le titre le temps de l'annonce, puis revient au-dessus de son caméléon.
        /// </summary>
        [UnityTest]
        public IEnumerator Map1_bulle_ne_recouvre_pas_le_titre_du_palier()
        {
            yield return TestKit.TvScreen();
            SceneManager.LoadScene("Niveau01_GrandeForet");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            yield return TestKit.Wait(6f);
            LevelDirector.Current.autoTransition = false;
            foreach (var member in ChameleonCharacter.All) member.Bot.Enabled = false;            // l'équipe (donc la caméra) ne s'éloigne pas de l'ancre
            foreach (var intro in Object.FindObjectsByType<TrialTeaser>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.Destroy(intro);      // sans mini-trailer : seule la bulle est mesurée
            LevelDirector.Current.JumpToZone(1, true);                                  // annonce « Palier 2 sur 7 — La porte de ronces »
            yield return TestKit.WaitUntil(() => HUD.AnnounceArea.width > 0f, 5f);
            yield return TestKit.Wait(0.4f);                                            // titre entré
            var area = HUD.AnnounceArea;
            Assert.Greater(area.width, 0f, "le titre du palier est annoncé");
            // une réplique ancrée exactement sous le centre du titre : sans correction, elle s'écrirait dessus
            var cam = Camera.main;
            var anchor = new GameObject("Ancre_Test").transform;
            anchor.position = cam.ScreenPointToRay(new Vector2(area.center.x * Screen.width, area.center.y * Screen.height)).GetPoint(12f) - Vector3.up * 1.9f;
            var bubble = WorldBubble.Show(anchor, "Attention ! 3 dangers", BubbleKind.Hint, Color.white, 3f);
            yield return TestKit.Wait(0.5f);
            var box = (RectTransform)bubble.transform;
            var c = new Vector3[4];
            box.GetWorldCorners(c);
            var bubbleArea = Rect.MinMaxRect(c[0].x / Screen.width, c[0].y / Screen.height, c[2].x / Screen.width, c[2].y / Screen.height);
            Debug.Log($"HUD_BULLE titre x {area.xMin:0.00}→{area.xMax:0.00} y {area.yMin:0.00}→{area.yMax:0.00} ; bulle x {bubbleArea.xMin:0.00}→{bubbleArea.xMax:0.00} y {bubbleArea.yMin:0.00}→{bubbleArea.yMax:0.00}");
            Assert.IsFalse(bubbleArea.Overlaps(HUD.AnnounceArea), "la bulle ne recouvre pas le titre du palier");
            Assert.Greater(bubbleArea.yMin, 0.2f, "la bulle reste au-dessus des portraits");
            yield return TestKit.WaitUntil(() => HUD.AnnounceArea.width <= 0f, 5f);
            yield return TestKit.Wait(0.5f);
            box.GetWorldCorners(c);
            float natural = cam.WorldToScreenPoint(anchor.position + Vector3.up * 1.9f).y / Screen.height;   // la caméra a pu bouger
            Debug.Log($"HUD_BULLE après l'annonce : bulle y {c[0].y / Screen.height:0.00}→{c[2].y / Screen.height:0.00}, ancre {natural:0.00}");
            float safeTop = 1f - (UITheme.SafeMargin + 110f) / 1080f - (c[2].y - c[0].y) / Screen.height;         // elle ne dépasse jamais la marge haute
            Assert.AreEqual(Mathf.Min(natural, safeTop), c[0].y / Screen.height, 0.02f, "après l'annonce, la bulle revient au-dessus de son ancre");
            Object.Destroy(anchor.gameObject);
        }

        /// <summary>
        /// La carte d'épreuve (bas de l'écran, début de palier, salle témoin) ne cache pas l'équipe : avec un caméléon derrière elle, elle devient
        /// translucide ; sans personne derrière, elle reste pleinement lisible.
        /// </summary>
        [UnityTest]
        public IEnumerator Carte_d_epreuve_ne_cache_pas_l_equipe()
        {
            yield return TestKit.TvScreen();
            SceneManager.LoadScene("Salle_Temoin");                 // les quatre maps n'ont plus de présentation d'épreuve
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            yield return TestKit.Wait(4f);
            var card = Object.FindFirstObjectByType<HUD>().Teaser;
            var teaser = Object.FindObjectsByType<TrialTeaser>(FindObjectsSortMode.None).FirstOrDefault();
            Assert.IsNotNull(teaser, "une épreuve annoncée par une carte dans la salle témoin");
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;            // l'équipe ne bouge plus pendant la mesure
            teaser.Play();
            yield return TestKit.Wait(1f);
            var box = card.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Teaser_Epreuve");
            var corners = new Vector3[4];
            box.GetWorldCorners(corners);
            var cam = Camera.main;
            bool hidden = ChameleonCharacter.All.Any(c => Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y).Contains((Vector2)cam.WorldToScreenPoint(c.Center)));
            Debug.Log($"HUD_CARTE derrière la carte au départ : {hidden}, opacité {card.Opacity:0.00}");
            if (!hidden) Assert.Greater(card.Opacity, 0.95f, "personne derrière : la carte reste pleinement lisible");
            // un caméléon passe derrière le centre de la carte
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            Vector2 centre = (corners[0] + corners[2]) * 0.5f;
            var ray = cam.ScreenPointToRay(centre);
            Assert.IsTrue(Physics.Raycast(ray, out var ground, 200f, Layers.SolidMask, QueryTriggerInteraction.Ignore), "sol derrière la carte");
            caleo.Teleport(ground.point + Vector3.up * 0.05f, caleo.transform.rotation);
            yield return TestKit.WaitUntil(() => card.ClearsTeam, 1.5f);               // le temps que la caméra suive et que la carte glisse
            Debug.Log($"HUD_CARTE Caléo derrière la carte : opacité {card.Opacity:0.00}");
            Assert.IsTrue(card.ClearsTeam, "la carte ne cache plus le caméléon (descendue, sinon estompée)");
            if (card.Lowered && card.Opacity > 0.9f) Debug.Log("HUD_CARTE descendue et pleinement lisible");
        }

        /// <summary>
        /// Map 1 (kit Forêt) : l'encart de Caléa/Caléane ne passe jamais sur le portrait de celle qui parle (vu dans Chrome le 17/12 :
        /// le portrait, décalé d'un demi-diamètre, était à moitié caché).
        /// </summary>
        [UnityTest]
        public IEnumerator Map1_encart_du_guide_ne_cache_pas_le_portrait()
        {
            SceneManager.LoadScene("Niveau01_GrandeForet");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            // l'encart ne sert plus qu'aux avertissements (22/12/2026) : le guide ne parle plus d'office au début de la map
            yield return TestKit.Wait(3f);
            Assert.IsTrue(CaleaGuide.Say("essai-courant", "Le courant emporte un ami !", GuideKind.Warning), "un avertissement s'affiche toujours");
            yield return TestKit.WaitUntil(() => Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Any(r => r.name == "Guide_Calea" && r.gameObject.activeInHierarchy), 20f);
            var guide = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == "Guide_Calea" && r.gameObject.activeInHierarchy);
            Assert.IsNotNull(guide, "encart affiché");
            yield return TestKit.Wait(1f);
            var bubble = (RectTransform)guide.Find("Bulle");
            Assert.IsNotNull(guide.Find("Bulle/encart"), "encart du kit Forêt");
            foreach (var name in new[] { "Portrait_Calea", "Portrait_Caleane", "Avatar_Contour" })
            {
                var pic = (RectTransform)guide.Find(name);
                Assert.IsNotNull(pic, name);
                Assert.IsFalse(Overlaps(pic, bubble), $"l'encart ne passe pas sur {name} ({Corners(pic)} / {Corners(bubble)})");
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
                var step = new GameText.Step("Le réveil du gardien", "Trouvez le mécanisme, recopiez les symboles, puis protégez-vous !", "Le gardien s'est apaisé !");
                ObjectiveTracker.Begin("Test", 5, 6, false, step);
                ObjectiveTracker.Refine("Test", 5, GameText.StepMechanismFound);
                ObjectiveTracker.Refine("Test", 5, GameText.StepMechanismFound);             // même consigne : ignorée
                ObjectiveTracker.Refine("Test", 4, GameText.StepBridgeDown);            // palier non actif : ignoré
                Assert.AreEqual(1, refined, "une seule mise à jour");
                Assert.AreEqual(GameText.StepMechanismFound, ObjectiveTracker.Text.instruction);
                Assert.AreEqual("Le réveil du gardien", ObjectiveTracker.Text.title, "le titre du palier ne change pas");
                ObjectiveTracker.Complete("Test", 5);
                ObjectiveTracker.Refine("Test", 5, GameText.StepGuardianCalm);        // palier terminé : plus de mise à jour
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
            // refonte de l'équipe du 18/12 : rendus 2D et une place par caméléon (« Place_… ») ; la place dit qui la joue (J1, prêt, appareil)
            var menu = Object.FindFirstObjectByType<TitleScreen>();
            menu.Go(TitleScreen.Page.Team);
            yield return TestKit.Wait(0.8f);
            var places = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Where(r => r.name.StartsWith("Place_") && r.gameObject.activeInHierarchy).ToList();
            Assert.AreEqual(4, places.Count, "une place par caméléon");
            string Text(string place, string field) => places.First(p => p.name == place).GetComponentsInChildren<TMPro.TMP_Text>(true).First(t => t.name == field).text;
            StringAssert.Contains("J1", Text("Place_Caléa", "Texte"), "la place de Caléa indique le premier joueur");
            Assert.AreNotEqual("Bot", Text("Place_Caléa", "Statut"), "Caléa est prise par un joueur");
            foreach (var other in new[] { "Place_Caléo", "Place_Caléon", "Place_Caléane" })
                Assert.AreEqual("Bot", Text(other, "Statut"), $"{other} reste aux bots");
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
            Assert.AreEqual(4, Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Count(r => r.name.StartsWith("Place_") && r.gameObject.activeInHierarchy), "une place par caméléon");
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

        /// <summary>Accueil et choix en 16:9, 21:9 et 4:3 : le décor couvre tout l'écran, le QR code est grand et ne gêne rien.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Menus_decor_jusqu_aux_bords_et_QR_lisible([Values("1920x1080", "2560x1080", "1024x768")] string format)
        {
            int w = int.Parse(format.Split('x')[0]), h = int.Parse(format.Split('x')[1]);
            SceneManager.LoadScene("Accueil");
            yield return null;
            yield return TestKit.WaitUntil(() => Object.FindFirstObjectByType<TitleScreen>(), 10f);
            var menu = Object.FindFirstObjectByType<TitleScreen>();
            // sans fenêtre, les menus ne se photographient pas : on les fait passer par une caméra, à la taille voulue
            var target = new RenderTexture(w, h, 24);
            var cam = new GameObject("Camera_Photo").AddComponent<Camera>();
            cam.targetTexture = target;
            cam.cullingMask = 1 << 5 | 1;
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas.isRootCanvas) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 5f; }
            foreach (var page in new[] { TitleScreen.Page.Home, TitleScreen.Page.Team })
            {
                menu.Go(page);
                yield return new WaitForSecondsRealtime(3f);
                var root = GameObject.Find(page == TitleScreen.Page.Home ? "Page_Accueil" : "Page_Equipe").GetComponent<RectTransform>();
                Rect screen = On(cam, root);
                foreach (var cover in root.GetComponentsInChildren<CoverScreen>())
                {
                    Rect r = On(cam, (RectTransform)cover.transform);
                    Assert.IsTrue(r.xMin <= screen.xMin + 1f && r.xMax >= screen.xMax - 1f && r.yMin <= screen.yMin + 1f && r.yMax >= screen.yMax - 1f, $"{page} {format} : décor {r}, écran {screen}");
                }
                Assert.IsTrue(root.GetComponentInChildren<CoverScreen>(), "un décor couvre l'écran");
                var qr = root.GetComponentInChildren<JoinQrPanel>();
                Rect card = On(cam, (RectTransform)qr.transform), code = On(cam, (RectTransform)qr.GetComponentInChildren<UnityEngine.UI.RawImage>(true).transform);
                float unit = Mathf.Min(w / 1920f, h / 1080f);
                Assert.Greater(code.height, (page == TitleScreen.Page.Home ? 220f : 145f) * unit, $"{page} : QR code assez grand pour être scanné de loin");
                Assert.IsTrue(card.xMin >= 0f && card.yMin >= 0f && card.xMax <= w && card.yMax <= h, $"{page} : carte entière à l'écran {card}");
                foreach (var t in root.GetComponentsInChildren<TMPro.TMP_Text>())
                {
                    if (t.transform.IsChildOf(qr.transform) || t.text.Length == 0 || t.color.a < 0.05f) continue;
                    var b = t.textBounds;
                    Vector2 lo = cam.WorldToScreenPoint(t.transform.TransformPoint(b.min)), hi = cam.WorldToScreenPoint(t.transform.TransformPoint(b.max));
                    Assert.IsFalse(card.Overlaps(Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y)), $"{page} : la carte recouvre « {t.text} »");
                }
                Shoot(cam, target, $"{page}_{format}");
            }
            Object.Destroy(cam.gameObject);
            Object.Destroy(target);
        }

        /// <summary>Photo de ce que voit la caméra, menus compris s'ils passent par elle (Logs/Menus, hors du dépôt).</summary>
        static void Shoot(Camera cam, RenderTexture target, string name)
        {
            string folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/Menus"));
            System.IO.Directory.CreateDirectory(folder);
            cam.targetTexture = target;
            cam.Render();
            RenderTexture.active = target;
            var shot = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".jpg"), shot.EncodeToJPG(90));
            Object.Destroy(shot);
        }

        /// <summary>Fin de map : le compte des paliers est celui annoncé pendant la partie (« Palier 6 sur 6 », puis « Finale »).</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator Victoire_compte_des_paliers_et_titre([Values("Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere", "Niveau04_Canopee")] string scene)
        {
            yield return TestKit.TvScreen(1280, 720);
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(dir.zones.Length - 1, true);
            Time.timeScale = 3f;
            yield return TestKit.WaitUntil(() => dir.LevelFinished, 420f);              // map 4 : la fusion et la fin comprises
            Assert.IsTrue(dir.LevelFinished, "map finie");
            Time.timeScale = 1f;
            yield return TestKit.WaitUntil(() => GameObject.Find("Bilan"), 30f);
            yield return new WaitForSecondsRealtime(2f);
            var cam = Camera.main;
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = cam.nearClipPlane + 0.2f; }
            yield return null;
            var target = new RenderTexture(1280, 720, 24);
            Shoot(cam, target, "Victoire_" + scene);
            if (scene == "Niveau04_Canopee")
                foreach (var c in ChameleonCharacter.All)
                {
                    float feet = cam.WorldToViewportPoint(c.Feet).y;
                    Assert.IsTrue(feet > 0.38f && feet < 0.62f, $"{c.DisplayName} fêté entre le bilan et le titre, pas caché derrière (hauteur {feet:0.00})");
                }
            yield return new WaitForSecondsRealtime(5f);                          // la caméra a fini sa course
            Shoot(cam, target, "Victoire_" + scene + "_fin");
            cam.targetTexture = null;
            Object.Destroy(target);
            var finale = dir.zones.OfType<Level02.RainbowFinale>().First();
            foreach (var r in finale.sourceRenderers)
                Assert.IsFalse(r.sharedMaterials.Any(m => m && m.name.Contains("Eteint")), "le cristal de la finale a pris sa couleur");
            Assert.AreEqual(scene == "Niveau02_ChutesEmeraude", (bool)Object.FindFirstObjectByType<Level02.SourceDesCouleurs>(), "nappe des quatre couleurs : la Source de la map 2, et elle seule");
            string said = $"{dir.zones.Length - 1} sur {dir.zones.Length - 1}";
            Assert.IsTrue(Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t => t.text == said), $"le bilan dit « {said} »");
        }

        static Rect On(Camera cam, RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector2 lo = cam.WorldToScreenPoint(c[0]), hi = cam.WorldToScreenPoint(c[2]);
            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }
    }
}
