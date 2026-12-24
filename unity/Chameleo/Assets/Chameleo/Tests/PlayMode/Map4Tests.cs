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

        /// <summary>
        /// La map jouée d'un bout à l'autre : la jauge monte à chaque étape, n'est jamais pleine avant la dernière réunion, la fusion ne part
        /// qu'à 100 %, Venon se montre puis disparaît, sans combat, et la map se termine.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator M4_partie_complete_jauge_progressive_fusion_a_la_fin_sans_combat()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            var finale = (FinaleCouronne)dir.zones[4];
            Assert.IsFalse(finale.bossFight, "le combat appartient au futur boss");
            Time.timeScale = 3f;
            var levels = new List<float>();
            float last = AffectionGauge.Value, start = Time.time, venonSeen = 0f;
            int done = 0, rises = 0;
            Assert.Less(last, 30f, "la jauge ne part pas presque pleine");
            while (!dir.LevelFinished && Time.time - start < 420f)
            {
                float v = AffectionGauge.Value;
                bool trials = dir.zones.Take(4).All(z => z.IsComplete);
                if (!trials) Assert.Less(v, AffectionGauge.BeforeReunion, "jamais complète avant la fin des épreuves");
                if (!trials) Assert.GreaterOrEqual(v, last - 0.001f, "elle ne redescend pas pendant les épreuves");
                if (v > last + 0.5f) rises++;
                last = v;
                int n = dir.zones.Count(z => z.IsComplete);
                if (n > done) { done = n; levels.Add(v); }
                if (FusionCinematic.Current != FusionCinematic.Step.None) Assert.IsTrue(trials && AffectionGauge.IsFull, "fusion seulement à 100 %, épreuves finies");
                if (finale.venon.Shown) venonSeen += Time.deltaTime;
                Assert.IsNull(CombatVenon.Current, "aucun combat");
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"MAP4 PARTIE COMPLÈTE {(dir.LevelFinished ? "terminée" : "NON TERMINÉE")} en {Time.time - start:0} s de jeu — jauge après chaque palier {string.Join(" / ", levels.Select(l => l.ToString("0")))} — {rises} montées — Venon visible {venonSeen:0.0} s — chutes {dir.Falls}");
            Assert.IsTrue(dir.LevelFinished, "la map 4 se termine");
            Assert.GreaterOrEqual(rises, 8, "elle monte étape après étape, pas d'un coup");
            for (int i = 1; i < 4; i++) Assert.Greater(levels[i], levels[i - 1] + 10f, "chaque palier compte");
            Assert.Greater(venonSeen, 4f, "Venon se montre");
            Assert.IsFalse(finale.venon.Shown, "puis il replonge");
            foreach (var c in ChameleonCharacter.All) Assert.AreEqual(1f, c.Visual.CinematicScale, 0.01f, $"{c.DisplayName} a retrouvé son corps");
        }

        /// <summary>Si quelqu'un s'éloigne avant la fin de l'union, la jauge retombe et la fusion attend.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator M4_Finale_l_union_attend_les_quatre()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(4, true);
            var finale = (FinaleCouronne)dir.zones[4];
            yield return TestKit.WaitUntil(() => finale.Union > 0.55f, 60f);
            Assert.Greater(AffectionGauge.Value, AffectionGauge.BeforeReunion, "elle se complète pendant l'union");
            Assert.IsFalse(AffectionGauge.IsFull);
            float radius = finale.gatherRadius;
            finale.gatherRadius = 0.01f;
            yield return TestKit.WaitUntil(() => finale.Union <= 0f, 5f);
            Assert.AreEqual(AffectionGauge.BeforeReunion, AffectionGauge.Value, 0.01f, "les derniers points repartent");
            Assert.IsFalse(finale.FinaleStarted, "pas de fusion");
            finale.gatherRadius = radius;
            yield return TestKit.WaitUntil(() => finale.FinaleStarted, 10f);
            Assert.IsTrue(finale.FinaleStarted && AffectionGauge.IsFull, "réunis : 100 %, puis la fusion");
        }

        static ChameleonCharacter Human(CharacterId id, out ProgrammableInputSource pad)
        {
            var c = ChameleonCharacter.Find(id);
            pad = new ProgrammableInputSource(ControllerKind.Scripted);
            c.SetHumanInput(pad);
            return c;
        }

        /// <summary>Le geste attendu est montré sans texte ni pause, puis s'efface dès que le bon pouvoir a servi.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator M4_demonstration_sans_retenir_les_joueurs()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            var human = Human(CharacterId.Caleo, out _);
            var zone = (Palier1Ruisseau)dir.zones[0];
            dir.JumpToZone(0, true);
            var demo = dir.GetComponent<TrialDemo>();
            human.Teleport(zone.caleoStand.position + Vector3.back * 6f, Quaternion.identity);
            yield return TestKit.WaitUntil(() => demo.Playing, 8f);
            Assert.IsTrue(demo.Playing, "la démonstration part d'elle-même");
            Assert.AreEqual(CharacterId.Caleo, demo.Who, "c'est la Force qu'il faut");
            Assert.IsTrue(demo.Ghost, "une silhouette fait le geste");
            Assert.IsFalse(human.InputLocked, "le joueur garde la main");
            Assert.AreEqual(1, TrialDemo.Glances, "un seul coup d'œil");
            yield return TestKit.Wait(0.5f);
            human.Teleport(zone.caleoStand.position, Quaternion.LookRotation(Vector3.ProjectOnPlane(zone.dam.transform.position - zone.caleoStand.position, Vector3.up)));
            yield return null;
            Assert.IsTrue(human.Power.TryActivate(), "la Force part");
            yield return null;
            Assert.IsFalse(demo.Playing, "compris : elle s'efface");
            yield return TestKit.WaitUntil(() => TrialDemo.Shown.Contains("1:Caleane"), 12f);
            Assert.Contains("1:Caleane", TrialDemo.Shown, "l'étape suivante a la sienne");
            Assert.AreEqual(1, TrialDemo.Glances, "sans nouveau mouvement de caméra");
        }

        /// <summary>Un joueur passif : à chaque étape, les bots lui laissent le temps, puis l'aident ; la map ne se bloque pas.</summary>
        [UnityTest, Timeout(200000)]
        public IEnumerator M4_les_bots_laissent_du_temps_a_chaque_etape()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            var human = Human(CharacterId.Calea, out _);
            var zone = (Palier1Ruisseau)dir.zones[0];
            dir.JumpToZone(0, true);
            human.Teleport(zone.caleoStand.position + Vector3.back * 7f, Quaternion.identity);        // les bots ne quittent jamais l'écran du joueur
            Time.timeScale = 3f;
            float start = Time.time, broken = -1f, woken = -1f, nextNote = 0f;
            while (woken < 0f && Time.time - start < 60f)
            {
                if (zone.Broken && broken < 0f) broken = Time.time - start;
                if (zone.Woken) woken = Time.time - start;
                if (Time.time > nextNote)
                {
                    nextNote = Time.time + 6f;
                    Debug.Log($"MAP4 SUIVI {Time.time - start:0} s — " + string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.Feet} {(c.IsHuman ? "joueur" : c.Bot.Status)}")));
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"MAP4 RYTHME barrage {broken:0.0} s, nénuphars {woken:0.0} s");
            Assert.Greater(broken, BotPacing.OwnPowerDelay - 0.5f, "Caléo laisse regarder");
            Assert.Greater(woken - broken, BotPacing.EngageTime - 0.5f, "Caléane n'enchaîne pas aussitôt");
            Assert.Less(woken, 45f, "mais personne ne reste bloqué");
        }

        /// <summary>La Vigilance fait hésiter les chardons une fois par salve et donne à lire leur rythme.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator M4_Vigilance_prolonge_l_accalmie_des_chardons()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(2, true);
            var thistle = ((Palier3Epines)dir.zones[2]).thistles[0];
            yield return TestKit.WaitUntil(() => thistle.Alert && thistle.Current == Chardon.Phase.Rest, 30f);
            float before = thistle.PhaseLeft;
            var calea = ChameleonCharacter.Find(CharacterId.Calea);
            thistle.Anticipate(7f, calea);
            Assert.Greater(thistle.PhaseLeft, before + 1f, "l'accalmie dure plus longtemps");
            float once = thistle.PhaseLeft;
            thistle.Anticipate(7f, calea);
            Assert.AreEqual(once, thistle.PhaseLeft, 0.05f, "une seule fois par salve");
            Assert.IsTrue(thistle.Foreseen);
        }

        /// <summary>Futur boss, coupé dans le jeu : le combat complet reste jouable. Fusion, trois actes, un dernier geste, puis la fin.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator M4_Finale_fusion_puis_combat_de_Venon_puis_fin()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(4, true);
            var finale = (FinaleCouronne)dir.zones[4];
            finale.bossFight = true;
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
