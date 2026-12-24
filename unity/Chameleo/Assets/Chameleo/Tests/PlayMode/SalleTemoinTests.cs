using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Chameleo.Level02;
using Chameleo.SalleTemoin;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Salle témoin : chaque mécanique vérifiée seule dans la vraie scène (déclenchement, signal, conséquence, remise à zéro), puis
    /// chaque palier et la salle entière joués par quatre bots. Les chiffres du journal (chutes, repérages, diversions, erreurs) sont
    /// ceux mesurés pendant le test.
    /// </summary>
    public class SalleTemoinTests
    {
        const string Scene = "Salle_Temoin";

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
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
        }

        static IEnumerator LoadLevel()
        {
            SceneManager.LoadScene(Scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            Assert.IsNotNull(LevelDirector.Current, "salle témoin chargée");
        }

        /// <summary>Palier choisi, caméléons au point de contrôle et immobiles (pilotés par le test, comme des joueurs).</summary>
        static IEnumerator Prepare(int zone, Dictionary<CharacterId, ProgrammableInputSource> inputs)
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(zone, true);
            foreach (var c in ChameleonCharacter.All)
            {
                var input = new ProgrammableInputSource(ControllerKind.Scripted);
                c.SetHumanInput(input);
                inputs[c.Id] = input;
            }
            yield return TestKit.Wait(0.4f);
            // tests de mécanique : les mini-présentations d'épreuve (testées à part) retiendraient les caméléons pendant l'action
            TrialTeaser.AskSkip();
            yield return TestKit.WaitUntil(() => !TrialTeaser.AnyPlaying, 15f);
            foreach (var teaser in Object.FindObjectsByType<TrialTeaser>(FindObjectsSortMode.None)) teaser.enabled = false;
        }

        static ChameleonCharacter Get(CharacterId id) => ChameleonCharacter.All.First(c => c.Id == id);

        static IEnumerator Place(ChameleonCharacter c, Vector3 at, Vector3 look)
        {
            c.Teleport(at + Vector3.up * 0.05f, Quaternion.LookRotation(Flat(look - at)));
            Physics.SyncTransforms();
            yield return TestKit.Wait(0.25f);
            c.FaceTowards(look);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.001f ? v : Vector3.forward; }

        // ------------------------------------------------------------------ structure

        [UnityTest]
        public IEnumerator Salle_charge_quatre_paliers_et_un_seul_chemin_sur()
        {
            yield return LoadLevel();
            yield return TestKit.Wait(0.5f);
            var zones = LevelDirector.Current.zones;
            Assert.AreEqual(4, zones.Length, "pont, clairière, porte, finale");
            Assert.IsInstanceOf<SallePontFragile>(zones[0]);
            Assert.IsInstanceOf<SalleClairiere>(zones[1]);
            Assert.IsInstanceOf<SallePorteSymboles>(zones[2]);
            Assert.IsInstanceOf<RainbowFinale>(zones[3]);
            foreach (var c in ChameleonCharacter.All) Assert.IsTrue(c.Motor.IsGrounded, $"{c.DisplayName} posé au sol ({c.Feet})");
            var pont = (SallePontFragile)zones[0];
            Assert.AreEqual(12, pont.tiles.Length);
            Assert.AreEqual(6, pont.tiles.Count(t => t.fragile), "six dalles fragiles");
            Assert.AreEqual(5, SafePathLength(pont), "un chemin sûr de cinq dalles relie le départ à l'arrivée");
        }

        /// <summary>Longueur du plus court chemin de dalles solides (−1 : aucun), calculée indépendamment du code des bots.</summary>
        static int SafePathLength(SallePontFragile pont)
        {
            int cols = pont.columns, rows = pont.tiles.Length / cols;
            var dist = Enumerable.Repeat(-1, pont.tiles.Length).ToArray();
            var queue = new Queue<int>();
            for (int c = 0; c < cols; c++) if (!pont.tiles[c].fragile) { dist[c] = 1; queue.Enqueue(c); }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                if (i / cols == rows - 1) return dist[i];
                foreach (int j in new[] { i + cols, i - cols, i % cols > 0 ? i - 1 : -1, i % cols < cols - 1 ? i + 1 : -1 })
                    if (j >= 0 && j < pont.tiles.Length && dist[j] < 0 && !pont.tiles[j].fragile) { dist[j] = dist[i] + 1; queue.Enqueue(j); }
            }
            return -1;
        }

        // ------------------------------------------------------------------ piège : le pont fragile

        [UnityTest]
        public IEnumerator Dalle_fragile_craque_tombe_renvoie_au_point_de_controle_puis_se_reforme()
        {
            var inputs = new Dictionary<CharacterId, ProgrammableInputSource>();
            yield return Prepare(0, inputs);
            var dir = LevelDirector.Current;
            var pont = (SallePontFragile)dir.zones[0];
            var fragile = pont.tiles[1];
            var safe = pont.tiles[0];
            Assert.IsTrue(fragile.fragile && !safe.fragile, "rangée 1 : centre fragile, gauche sûre");
            int falls = dir.Falls;
            var caleo = Get(CharacterId.Caleo);
            var calea = Get(CharacterId.Calea);
            yield return Place(calea, safe.transform.position, safe.transform.position + Vector3.forward);
            yield return Place(caleo, fragile.transform.position, fragile.transform.position + Vector3.forward);
            yield return TestKit.WaitUntil(() => fragile.IsCracking, 1f);
            Assert.IsTrue(fragile.IsCracking, "la dalle fragile craque dès qu'on s'y pose (avertissement)");
            yield return TestKit.WaitUntil(() => !fragile.IsSolid, 2f);
            Assert.AreEqual(1, fragile.Collapses, "puis elle s'effondre");
            Assert.IsTrue(fragile.Known, "une dalle tombée est connue de l'équipe");
            yield return TestKit.WaitUntil(() => dir.Falls > falls, 5f);
            Assert.Greater(dir.Falls, falls, "Caléo tombe dans le gouffre et revient au point de contrôle");
            Assert.IsTrue(safe.IsSolid && !safe.IsCracking && safe.Collapses == 0, "la dalle sûre ne bouge pas sous Caléa");
            yield return TestKit.WaitUntil(() => fragile.IsSolid && !fragile.IsCracking, 9f);
            Assert.IsTrue(fragile.IsSolid, "la dalle se reforme quelques secondes plus tard");
        }

        [UnityTest]
        public IEnumerator Vigilance_de_Calea_montre_toutes_les_dalles_fragiles_depuis_le_bord()
        {
            var inputs = new Dictionary<CharacterId, ProgrammableInputSource>();
            yield return Prepare(0, inputs);
            var pont = (SallePontFragile)LevelDirector.Current.zones[0];
            Assert.IsFalse(pont.Scouted, "rien n'est connu au départ");
            var calea = Get(CharacterId.Calea);
            yield return Place(calea, pont.startEdge.position, pont.tiles[4].transform.position);
            yield return TestKit.Press(b => inputs[CharacterId.Calea].Power = b);
            yield return TestKit.Wait(0.2f);
            foreach (var t in pont.tiles.Where(t => t.fragile))
                Assert.IsTrue(t.Known && t.IsAnticipated, $"{t.name} signalée par la Vigilance (fissures rouges)");
            Assert.IsTrue(pont.Scouted);
            Assert.AreNotEqual(SallePontFragile.NoPath, pont.NextStep(-1), "un chemin sûr connu existe");
        }

        // ------------------------------------------------------------------ ennemi : le serpent de la clairière

        [UnityTest]
        public IEnumerator Force_sur_la_souche_creuse_attire_le_serpent()
        {
            var inputs = new Dictionary<CharacterId, ProgrammableInputSource>();
            yield return Prepare(1, inputs);
            var zone = (SalleClairiere)LevelDirector.Current.zones[1];
            var caleo = Get(CharacterId.Caleo);
            yield return Place(caleo, zone.lureSpot.position, zone.stump.transform.position);
            Assert.IsTrue(TallGrass.Hides(caleo), "Caléo frappe la souche caché dans les hautes herbes");
            Assert.IsFalse(zone.snake.IsInvestigating);
            yield return TestKit.Press(b => inputs[CharacterId.Caleo].Power = b);
            yield return TestKit.Wait(0.2f);
            Assert.AreEqual(1, zone.stump.Hits, "la souche résonne");
            Assert.AreEqual(1, zone.snake.Distractions, "le serpent l'entend");
            Assert.IsTrue(zone.snake.IsInvestigating, "et va voir");
            float before = Vector3.Distance(zone.snake.transform.position, zone.stump.transform.position);
            yield return TestKit.Wait(2f);
            float after = Vector3.Distance(zone.snake.transform.position, zone.stump.transform.position);
            Assert.Less(after, before - 2f, $"il s'approche de la souche ({before:0.0} → {after:0.0} m)");
            Assert.AreEqual(0, zone.snake.Detections, "sans repérer Caléo, caché dans les herbes");
            yield return TestKit.WaitUntil(() => !zone.snake.IsInvestigating, 8f);
            Assert.IsFalse(zone.snake.IsInvestigating, "puis il reprend sa ronde");
        }

        [UnityTest]
        public IEnumerator Hautes_herbes_et_camouflage_cachent_du_serpent()
        {
            var inputs = new Dictionary<CharacterId, ProgrammableInputSource>();
            yield return Prepare(1, inputs);
            var zone = (SalleClairiere)LevelDirector.Current.zones[1];
            var snake = zone.snake;
            var caleon = Get(CharacterId.Caleon);
            var tuft = zone.covers[1].transform.position;
            yield return Place(caleon, tuft, tuft + Vector3.right);
            var open = tuft + Vector3.right * 2.4f;
            snake.transform.SetPositionAndRotation(open + Vector3.forward * 3f, Quaternion.LookRotation(Vector3.back + Vector3.left * 0.5f));
            Physics.SyncTransforms();
            Assert.IsTrue(TallGrass.Hides(caleon), "Caléon est dans la touffe");
            Assert.IsFalse(snake.CanSee(caleon), "le serpent ne voit pas dans les hautes herbes");
            caleon.Teleport(open + Vector3.up * 0.05f, Quaternion.identity);
            Physics.SyncTransforms();
            snake.transform.SetPositionAndRotation(open + Vector3.forward * 3f, Quaternion.LookRotation(Vector3.back));
            Assert.IsTrue(snake.CanSee(caleon), "à découvert, devant lui, il le voit");
            inputs[CharacterId.Caleon].Camouflage = true;
            yield return TestKit.WaitUntil(() => caleon.IsCamouflaged, 1f);
            snake.transform.SetPositionAndRotation(open + Vector3.forward * 3f, Quaternion.LookRotation(Vector3.back));
            Assert.IsFalse(snake.CanSee(caleon), "camouflé, il passe inaperçu");
        }

        // ------------------------------------------------------------------ énigme : la porte aux symboles

        [UnityTest]
        public IEnumerator Porte_erreur_qui_remet_a_zero_puis_revelation_cage_brisee_et_ordre_juste()
        {
            var inputs = new Dictionary<CharacterId, ProgrammableInputSource>();
            yield return Prepare(2, inputs);
            var zone = (SallePorteSymboles)LevelDirector.Current.zones[2];
            var door = zone.door;
            Assert.AreEqual(SymbolDoor.Steps, door.sequence.Distinct().Count());
            Assert.Contains(door.cagedPlate, door.sequence, "la plaque en cage fait partie de l'ordre");
            Assert.AreNotEqual(door.cagedPlate, door.sequence[0], "jamais en premier");
            var walker = Get(CharacterId.Calea);
            int decoy = Enumerable.Range(0, SymbolDoor.Symbols).First(s => !door.sequence.Contains(s));
            yield return Place(walker, door.plates[decoy].transform.position, door.transform.position);
            yield return TestKit.Wait(0.3f);
            Assert.AreEqual(1, door.Mistakes, "mauvaise plaque : la porte gronde");
            Assert.IsTrue(door.IsLocked && door.Progress == 0 && !door.IsOpen);
            yield return Place(walker, zone.waitSpot.position, door.transform.position);
            yield return TestKit.WaitUntil(() => !door.IsLocked, 2f);

            var caleane = Get(CharacterId.Caleane);
            Assert.IsTrue(zone.WantsReveal, "l'ordre n'a jamais été vu : il faut Caléane");
            yield return Place(caleane, zone.revealSpot.position, door.transform.position + Vector3.up * 2f);
            yield return TestKit.Press(b => inputs[CharacterId.Caleane].Power = b);
            yield return TestKit.Wait(0.2f);
            Assert.IsTrue(door.KnowsSequence && door.IsRevealed, "la Révélation fait apparaître l'ordre gravé");

            var caleo = Get(CharacterId.Caleo);
            Vector3 cage = zone.cage.transform.position;
            Vector3 stand = cage + Flat(zone.waitSpot.position - cage).normalized * 1.75f;
            yield return Place(caleo, stand, cage + Vector3.up * 0.8f);
            yield return TestKit.Press(b => inputs[CharacterId.Caleo].Power = b);
            yield return TestKit.Wait(0.3f);
            Assert.IsTrue(zone.cage.IsBroken, "la Force de Caléo brise la cage de cristal");
            yield return Place(caleo, zone.waitSpot.position + Vector3.left * 2f, door.transform.position);

            for (int step = 0; step < SymbolDoor.Steps; step++)
            {
                var plate = door.NextPlate;
                yield return Place(walker, plate.transform.position, door.transform.position);
                int expected = step + 1;
                yield return TestKit.WaitUntil(() => door.Progress >= expected, 2f);
                Assert.AreEqual(expected, door.Progress, $"plaque {SymbolDoor.SymbolNames[door.sequence[step]]} validée");
                yield return Place(walker, zone.waitSpot.position, door.transform.position);
            }
            Assert.IsTrue(door.IsOpen, "les trois symboles dans l'ordre ouvrent la porte");
            yield return TestKit.Wait(2.5f);
            Assert.IsFalse(door.panelCollider.enabled, "le battant est descendu : on passe");
        }

        // ------------------------------------------------------------------ bots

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
            Debug.Log($"SALLE PALIER {zone.index} ({zone.title}) : {(zone.IsComplete ? "réussi" : "ÉCHEC")} en {Time.time - start:0} s de jeu — chutes {dir.Falls} — {Metrics(dir)} — {status}");
            Assert.IsTrue(zone.IsComplete, $"salle témoin, palier {zone.index} « {zone.title} » non terminé par les bots. État : {status}");
        }

        static string Metrics(LevelDirector dir)
        {
            var pont = (SallePontFragile)dir.zones[0];
            var clairiere = (SalleClairiere)dir.zones[1];
            var porte = (SallePorteSymboles)dir.zones[2];
            return $"dalles effondrées {pont.tiles.Sum(t => t.Collapses)}, serpent : repérages {clairiere.snake.Detections} coups {clairiere.snake.Hits} " +
                   $"diversions {clairiere.snake.Distractions}, souche {clairiere.stump.Hits}, porte : erreurs {porte.door.Mistakes} révélations {porte.door.RevealCount}";
        }

        [UnityTest, Timeout(400000)] public IEnumerator S1_Pont_fragile_par_quatre_bots() { yield return PlayZone(0, 150f); }
        [UnityTest, Timeout(400000)] public IEnumerator S2_Clairiere_du_serpent_par_quatre_bots() { yield return PlayZone(1, 240f); }
        [UnityTest, Timeout(400000)] public IEnumerator S3_Porte_aux_symboles_par_quatre_bots() { yield return PlayZone(2, 180f); }

        [UnityTest, Timeout(900000)]
        public IEnumerator S4_Salle_entiere_par_quatre_bots()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            Time.timeScale = 3f;
            float start = Time.time, last = start, end = start + 900f;
            int seen = dir.CurrentIndex;
            var steps = new List<string>();
            while (!dir.LevelFinished && Time.time < end)
            {
                if (dir.CurrentIndex != seen)
                {
                    steps.Add($"palier {seen + 1} en {Time.time - last:0} s");
                    seen = dir.CurrentIndex;
                    last = Time.time;
                }
                yield return null;
            }
            Time.timeScale = 1f;
            string status = string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.State} {c.Feet} « {c.Bot.Status} »"));
            Debug.Log($"SALLE ENTIERE : {(dir.LevelFinished ? "terminée" : "ÉCHEC")} en {Time.time - start:0} s de jeu ({string.Join(", ", steps)}) — chutes {dir.Falls} — {Metrics(dir)} — {status}");
            Assert.IsTrue(dir.LevelFinished, $"salle témoin non terminée par les bots (palier {dir.CurrentIndex + 1}). État : {status}");
        }
    }
}
