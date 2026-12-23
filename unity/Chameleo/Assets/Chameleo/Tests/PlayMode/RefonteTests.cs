using System.Collections;
using System.Linq;
using Chameleo.Level02;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Refonte de décembre 2026 : présentation des épreuves par Caléane, informations réservées au pouvoir de Caléa, bots mesurés
    /// et qui ne font pas attendre les joueurs, repères de couleur.
    /// </summary>
    public class RefonteTests
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            TestKit.Teardown();
            TestKit.RestoreScreen();
            if (GameSession.Instance) Object.Destroy(GameSession.Instance.gameObject);
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        static IEnumerator Load(string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && GroupCamera.Main, 30f);
            LevelDirector.Current.autoTransition = false;
        }

        static ProgrammableInputSource Play(CharacterId id, ControllerKind kind, out ChameleonCharacter c)
        {
            c = ChameleonCharacter.Find(id);
            var input = new ProgrammableInputSource(kind);
            c.SetHumanInput(input);
            return input;
        }

        static TrialTeaser Intro() => LevelDirector.Current.CurrentZone.GetComponentInChildren<TrialTeaser>(true);

        /// <summary>Quatre joueurs : l'épreuve est présentée une fois, personne ne bouge ni n'est frappé pendant ce temps, puis chacun reprend la main.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Presentation_d_epreuve_une_seule_fois_et_commandes_rendues()
        {
            TestKit.Setup();
            yield return TestKit.TvScreen();
            yield return Load("Niveau02_ChutesEmeraude");
            var kinds = new[] { ControllerKind.Phone, ControllerKind.Gamepad, ControllerKind.Keyboard, ControllerKind.Phone };
            var inputs = kinds.Select((k, i) => Play((CharacterId)i, k, out _)).ToArray();
            LevelDirector.Current.JumpToZone(1, true);
            var intro = Intro();
            Assert.IsNotNull(intro, "l'épreuve a une présentation");
            Assert.IsTrue(TrialTeaserCatalog.Presents(LevelDirector.Current.CurrentZone));
            yield return TestKit.WaitUntil(() => intro.Playing, 12f);
            Assert.IsTrue(intro.Playing, "présentée au début de l'épreuve");
            yield return null;
            var all = ChameleonCharacter.All.ToList();
            Assert.IsTrue(all.All(c => c.InputLocked), "les quatre regardent");
            var before = all.Select(c => c.Feet).ToList();
            foreach (var i in inputs) i.Move = Vector2.up;
            Assert.IsFalse(all[0].ReceiveHit(new HitInfo { source = "essai", sendToCheckpoint = true }), "personne n'est frappé sans pouvoir réagir");
            yield return TestKit.Wait(1f);
            for (int i = 0; i < 4; i++) Assert.Less(TestKit.Horizontal(all[i].Feet - before[i]), 0.5f, "pas de mouvement involontaire");
            yield return TestKit.WaitUntil(() => !intro.Playing, 6f);
            Assert.IsTrue(all.All(c => !c.InputLocked && !TrialTeaser.Holds(c)), "chacun reprend la main");
            foreach (var i in inputs) i.Move = Vector2.zero;

            // même épreuve recommencée (map rechargée) : pas de seconde présentation
            yield return Load("Niveau02_ChutesEmeraude");
            LevelDirector.Current.JumpToZone(1, true);
            intro = Intro();
            bool again = false;
            for (float t = 0f; t < 9f; t += Time.deltaTime) { again |= intro.Playing; yield return null; }
            Assert.IsFalse(again, "jouée une seule fois par partie");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Presentation_interrompue_les_commandes_sont_rendues()
        {
            TestKit.Setup();
            yield return Load("Niveau02_ChutesEmeraude");
            LevelDirector.Current.JumpToZone(1, true);
            var intro = Intro();
            yield return TestKit.WaitUntil(() => intro.Playing, 12f);
            yield return null;
            intro.gameObject.SetActive(false);
            Assert.IsTrue(ChameleonCharacter.All.All(c => !c.InputLocked), "jamais de commandes bloquées");
        }

        /// <summary>Captures (diagnostic) : chaque présentation d'épreuve d'une map, avec un joueur par type de manette.</summary>
        [UnityTest, Timeout(200000)]
        public IEnumerator Diag_Presentations_captures([Values(0, 1, 2, 3)] int map)
        {
            TestKit.Setup();
            yield return TestKit.TvScreen();
            yield return Load(MapCatalog.Maps[map].scene);
            var dir = LevelDirector.Current;
            var kinds = new[] { ControllerKind.Keyboard, ControllerKind.Gamepad, ControllerKind.Phone, ControllerKind.Gamepad };
            for (int i = 0; i < 4; i++) Play((CharacterId)i, kinds[i], out _);
            string folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/Presentations"));
            System.IO.Directory.CreateDirectory(folder);
            for (int z = 0; z < dir.zones.Length; z++)
            {
                if (!TrialTeaserCatalog.Presents(dir.zones[z])) continue;
                dir.JumpToZone(z, true);
                var intro = Intro();
                yield return TestKit.WaitUntil(() => intro.Playing, 12f);
                Assert.IsTrue(intro.Playing, $"map {map + 1} palier {z + 1} : présentée");
                bool held = ChameleonCharacter.All.All(c => c.InputLocked);
                yield return TestKit.Wait(1.3f);
                yield return Shot(System.IO.Path.Combine(folder, $"m{map + 1}_p{z + 1}_a.png"));
                yield return TestKit.Wait(2.1f);
                yield return Shot(System.IO.Path.Combine(folder, $"m{map + 1}_p{z + 1}_b.png"));
                yield return TestKit.WaitUntil(() => !intro.Playing, 5f);
                Debug.Log($"REFONTE présentation map {map + 1} palier {z + 1} {intro.featured} « {intro.line} » commandes retenues {held}");
                Assert.IsTrue(ChameleonCharacter.All.All(c => !c.InputLocked), "commandes rendues");
            }
        }

        static IEnumerator Shot(string path)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        /// <summary>Mini-trailer : la caméra part, revient exactement au cadrage de jeu, et un saut le passe.</summary>
        [UnityTest]
        public IEnumerator Trailer_revient_au_cadrage_et_se_passe([Values(false, true)] bool skip)
        {
            TestKit.Setup();
            yield return Load("Niveau02_ChutesEmeraude");
            var dir = LevelDirector.Current;
            ProgrammableInputSource pad = null;
            for (int i = 0; i < 4; i++) { var p = Play((CharacterId)i, ControllerKind.Gamepad, out _); if (i == 0) pad = p; }
            dir.JumpToZone(1, true);
            var intro = Intro();
            yield return TestKit.WaitUntil(() => intro.Playing, 12f);
            Assert.IsTrue(intro.IsTrailer, "équipe au calme : mini-trailer");
            float zoom = GroupCamera.Main.Zoom, far = 0f, t0 = Time.time;
            Vector3 home = Camera.main.transform.position;
            float fov = Camera.main.fieldOfView;
            bool ghost = false;
            if (skip) { yield return TestKit.Wait(1f); pad.Jump = true; yield return null; yield return null; pad.Jump = false; }
            while (intro.Playing && Time.time - t0 < 8f)
            {
                yield return null;
                far = Mathf.Max(far, TrailerCamera.Active ? TrailerCamera.Active.Weight : 0f);
                ghost |= intro.Ghost && intro.Ghost.Acted;
            }
            float took = Time.time - t0;
            yield return TestKit.Wait(0.3f);
            Debug.Log($"REFONTE trailer passé {skip} durée {took:0.0} s, poids {far:0.00}, silhouette {ghost}, zoom {zoom:0.000}→{GroupCamera.Main.Zoom:0.000}, écart {Vector3.Distance(home, Camera.main.transform.position):0.00} m");
            Assert.Greater(far, 0.95f, "la caméra filme vraiment l'épreuve");
            Assert.IsNull(TrailerCamera.Active, "trailer terminé");
            Assert.AreEqual(fov, Camera.main.fieldOfView, 0.01f, "champ rendu");
            Assert.AreEqual(zoom, GroupCamera.Main.Zoom, 0.05f, "zoom de jeu intact");
            Assert.Less(Vector3.Distance(home, Camera.main.transform.position), 1.5f, "cadrage de jeu rendu");
            Assert.IsTrue(ChameleonCharacter.All.All(c => !c.InputLocked), "commandes rendues");
            if (skip) Assert.Less(took, 3f, "passé par un saut"); else Assert.IsTrue(ghost, "la silhouette a montré le geste");
        }

        /// <summary>Serrure de couleurs : le bon ordre ouvre, une erreur recommence, Caléo ne peut pas frapper avant.</summary>
        [UnityTest]
        public IEnumerator Serrure_de_couleurs()
        {
            TestKit.Setup();
            yield return Load("Niveau03_GrottesLumiere");
            var dir = LevelDirector.Current;
            for (int i = 0; i < 4; i++) Play((CharacterId)i, ControllerKind.Gamepad, out _);
            dir.JumpToZone(1, true);
            var zone = (Level03.Palier2CristalBloquant)dir.zones[1];
            var k = zone.Lock;
            yield return TestKit.WaitUntil(() => k.Listening, 25f);
            Assert.IsTrue(k.Listening, "la suite a été jouée");
            Assert.IsTrue(zone.wall.locked, "cristal verrouillé");
            zone.wall.ApplyForce(ChameleonCharacter.Find(CharacterId.Caleo), Vector3.forward);
            Assert.IsFalse(zone.wall.IsBroken, "la force seule ne suffit pas");
            yield return TestKit.WaitUntil(() => k.Listening, 8f);
            yield return Answer(k, k.Sequence[1]);
            Assert.AreEqual(1, k.Mistakes, "mauvais ordre");
            Assert.AreEqual(0, k.Step);
            yield return TestKit.WaitUntil(() => k.Listening, 10f);
            for (int i = 0; i < 4; i++) yield return Answer(k, k.Sequence[i]);
            Assert.IsTrue(k.Chord && !k.Solved, "bon ordre : reste l'accord, tous ensemble");
            yield return TestKit.WaitUntil(() => k.Listening, 8f);
            for (int i = 0; i < 3; i++) ChameleonCharacter.Find((CharacterId)i).Teleport(k.PadOf((CharacterId)i) + Vector3.up * 0.1f, Quaternion.identity);
            yield return TestKit.Wait(1.6f);
            Assert.IsFalse(k.Solved, "à trois, l'accord ne sonne pas");
            ChameleonCharacter.Find(CharacterId.Caleane).Teleport(k.PadOf(CharacterId.Caleane) + Vector3.up * 0.1f, Quaternion.identity);
            yield return TestKit.WaitUntil(() => k.Solved, 8f);
            Assert.IsTrue(k.Solved, "à quatre : ouvert");
            Assert.IsFalse(zone.wall.locked);
            zone.wall.ApplyForce(ChameleonCharacter.Find(CharacterId.Caleo), Vector3.forward);
            Assert.IsTrue(zone.wall.IsBroken, "Caléo le brise");
        }

        static IEnumerator Answer(Level03.ColorLock k, CharacterId id)
        {
            var c = ChameleonCharacter.Find(id);
            c.Teleport(k.PadOf(id) + Vector3.back * 1.6f + Vector3.up * 0.1f, c.transform.rotation);
            yield return TestKit.Wait(0.4f);
            c.Teleport(k.PadOf(id) + Vector3.up * 0.1f, c.transform.rotation);
            yield return TestKit.Wait(0.4f);
            c.Teleport(k.PadOf(id) + Vector3.back * 1.6f + Vector3.up * 0.1f, c.transform.rotation);
            yield return TestKit.Wait(0.2f);
        }

        /// <summary>Le sentier reste noir tant que Caléa ne l'éveille pas, puis se rendort.</summary>
        [UnityTest]
        public IEnumerator Sentier_eveille_par_Calea()
        {
            TestKit.Setup();
            yield return Load("Niveau03_GrottesLumiere");
            var dir = LevelDirector.Current;
            ProgrammableInputSource pad = null;
            for (int i = 0; i < 4; i++) { var p = Play((CharacterId)i, ControllerKind.Gamepad, out _); if (i == (int)CharacterId.Calea) pad = p; }
            dir.JumpToZone(3, true);
            var zone = (Level03.SentierObscur)dir.zones[3];
            Assert.IsNull(Intro(), "map 3 : plus de présentation qui retient les commandes");
            yield return TestKit.Wait(1.5f);
            Assert.IsFalse(zone.IsLit, "sombre tant que personne ne l'éveille");
            Assert.IsTrue(ChameleonCharacter.Find(CharacterId.Calea).Power.Senses, "Caléa le pressent");
            pad.Power = true;
            yield return TestKit.Wait(0.15f);
            pad.Power = false;
            yield return TestKit.Wait(1.2f);
            Assert.IsTrue(zone.IsLit, "éveillé par sa Vigilance");
            int on = zone.GetComponentsInChildren<Renderer>().Count(r => r.name.StartsWith("Lumiere_Guide") && r.enabled);
            Assert.Greater(on, 5, "les lumières courent le long du sentier");
            yield return TestKit.WaitUntil(() => !zone.IsLit, 20f);
            Assert.IsFalse(zone.IsLit, "puis il se rendort");
        }

        /// <summary>Le bouton montré est celui de la manette utilisée.</summary>
        [UnityTest]
        public IEnumerator Bouton_du_pouvoir_selon_la_manette()
        {
            TestKit.Setup();
            TestKit.FlatGround();
            var c = TestKit.Spawn(CharacterId.Caleane, Vector3.up * 0.1f, out _);
            yield return null;
            foreach (var (kind, key) in new[] { (ControllerKind.Keyboard, "F"), (ControllerKind.Gamepad, "Y"), (ControllerKind.Phone, null) })
            {
                c.SetHumanInput(new ProgrammableInputSource(kind));
                yield return null;
                string shown = CaleaGuide.PowerKey(c);
                Debug.Log($"REFONTE bouton {kind} : {shown ?? "icône"}");
                if (key == null) Assert.IsNull(shown, "téléphone : icône du bouton");
                else Assert.IsFalse(string.IsNullOrEmpty(shown) || shown.Length > 2, $"{kind} : une touche courte ({shown})");
            }
        }

        /// <summary>Ce que la Vigilance de Caléa révèle n'est visible qu'après son activation, et seulement pendant sa durée.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Regard_des_serpents_visible_seulement_avec_le_pouvoir_de_Calea()
        {
            TestKit.Setup();
            yield return Load("Niveau02_ChutesEmeraude");
            LevelDirector.Current.JumpToZone(3, true);
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;
            yield return TestKit.Wait(1f);
            var snake = Object.FindObjectsByType<SnakeSentinel>(FindObjectsSortMode.None).First(s => s.IsDangerActive);
            var cone = snake.cone;
            Assert.IsFalse(cone.enabled, "rien d'affiché sans le pouvoir");
            ((IDanger)snake).Anticipate(2f, ChameleonCharacter.Find(CharacterId.Calea));
            yield return TestKit.WaitUntil(() => cone.enabled, 1.5f);
            Assert.IsTrue(cone.enabled, "montré par la Vigilance");
            yield return TestKit.Wait(2.6f);
            Assert.IsFalse(cone.enabled, "puis de nouveau caché");
        }

        class FakeDanger : MonoBehaviour, IDanger
        {
            public Vector3 DangerPosition => transform.position;
            public bool IsDangerActive => true;
            public string DangerLabel => "essai";
            public void Anticipate(float duration, ChameleonCharacter by) { }
            public bool Threatens(Vector3 position, float horizon) => false;
            void OnEnable() => Registry<IDanger>.Add(this);
            void OnDisable() => Registry<IDanger>.Remove(this);
        }

        /// <summary>Un bot ne dépense sa Vigilance que si quelqu'un marche vers un danger encore inconnu.</summary>
        [UnityTest]
        public IEnumerator Bot_Calea_n_utilise_son_pouvoir_que_s_il_sert()
        {
            TestKit.Setup();
            TestKit.FlatGround();
            var calea = TestKit.Spawn(CharacterId.Calea, new Vector3(0f, 0.1f, 0f), out _);
            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(2f, 0.1f, 0f), out var input);
            yield return TestKit.Wait(0.5f);
            var power = (AnticipationPower)calea.Power;
            Assert.IsFalse(power.WorthUsing(), "aucun danger");
            var danger = TestKit.Empty("Danger", new Vector3(2f, 0.5f, 6f));
            danger.AddComponent<FakeDanger>();
            yield return null;
            Assert.IsFalse(power.WorthUsing(), "personne ne s'en approche");
            input.Move = Toward(caleo, danger.transform.position);
            yield return TestKit.Wait(0.35f);
            Assert.IsTrue(power.WorthUsing(), "Caléo marche dessus : utile");
            input.Move = Vector2.zero;
            Assert.IsTrue(power.TryActivate());
            input.Move = Toward(caleo, danger.transform.position);
            yield return TestKit.Wait(0.2f);
            Assert.IsFalse(power.WorthUsing(), "déjà montré");
        }

        static Vector2 Toward(ChameleonCharacter c, Vector3 point)
        {
            Vector3 d = point - c.Feet;
            d.y = 0f;
            d.Normalize();
            return new Vector2(Vector3.Dot(d, CharacterMotor.InputToWorld(Vector2.right)), Vector3.Dot(d, CharacterMotor.InputToWorld(Vector2.up)));
        }

        /// <summary>Le joueur a fini, les bots traînent : ils le rejoignent vite, l'épreuve se termine.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Les_bots_ne_font_pas_attendre_les_joueurs()
        {
            TestKit.Setup();
            yield return Load("Niveau02_ChutesEmeraude");
            LevelDirector.Current.JumpToZone(3, true);
            var zone = LevelDirector.Current.CurrentZone;
            Play(CharacterId.Caleo, ControllerKind.Phone, out var caleo);
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;
            yield return TestKit.Wait(0.5f);
            caleo.Teleport(zone.exitPoint.position + Vector3.up * 0.1f, Quaternion.identity);
            float t0 = Time.time;
            yield return TestKit.WaitUntil(() => zone.IsComplete, GameplayTuning.BotCatchUpDelay + 4f);
            Debug.Log($"REFONTE bots ramenés en {Time.time - t0:0.0} s");
            Assert.IsTrue(zone.IsComplete, "l'épreuve se termine sans attendre les bots");
        }

        /// <summary>Repère de couleur : discret, puis vif quand le bon caméléon approche, pas pour un autre ; jamais sur un danger.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Repere_de_couleur_reagit_au_bon_cameleon()
        {
            TestKit.Setup();
            yield return Load("Niveau02_ChutesEmeraude");
            yield return TestKit.Wait(0.5f);
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;
            var cues = Object.FindObjectsByType<AffinityCue>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(cues, "des mécanismes marqués");
            Assert.IsFalse(cues.Any(c => c.GetComponent<IDanger>() != null), "aucun danger marqué");
            Debug.Log("REFONTE repères " + string.Join(", ", cues.Select(c => c.name + ":" + c.Who)));
            var cue = cues.First(c => c.Who == CharacterId.Caleo);
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            var other = ChameleonCharacter.Find(CharacterId.Calea);
            TestKit.Ground(cue.transform.position + new Vector3(0f, 29.5f, 0f), new Vector3(30f, 1f, 30f));   // plateforme d'essai au-dessus du décor
            cue.transform.position += Vector3.up * 30f;
            other.Teleport(cue.transform.position + new Vector3(2f, 0.2f, -2f), Quaternion.identity);
            yield return TestKit.Wait(1.5f);
            float wrong = cue.Glow;
            caleo.Teleport(cue.transform.position + new Vector3(-2f, 0.2f, -2f), Quaternion.identity);
            yield return TestKit.Wait(1.2f);
            Debug.Log($"REFONTE repère : autre {wrong:0.00}, Caléo {cue.Glow:0.00}");
            Assert.That(wrong, Is.InRange(0.2f, 0.5f), "discret pour les autres");
            Assert.Greater(cue.Glow, 0.9f, "vif pour Caléo");
        }
    }
}
