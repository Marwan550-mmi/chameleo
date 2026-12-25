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
    /// <summary>
    /// Map 1, décembre 2026 : deux caméléons au plus de l'autre côté du pont de la branche avant qu'il s'abaisse, leviers balisés de
    /// lumière (celui du premier pont rapproché), buissons de camouflage aux couleurs des caméléons dans la clairière de l'esprit,
    /// repères au sol aux couleurs des pouvoirs attendus.
    /// </summary>
    public class LisibiliteMap1Tests
    {
        const string Map1 = "Niveau01_GrandeForet";
        const int Branche = 2, Esprit = 3, Leviers = 5;
        static readonly CharacterId[] Order = { CharacterId.Caleon, CharacterId.Calea, CharacterId.Caleane, CharacterId.Caleo };

        static IEnumerator Load()
        {
            TestKit.Setup();
            yield return TestKit.TvScreen();
            SceneManager.LoadScene(Map1);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            Assert.IsNotNull(LevelDirector.Current, "map 1 chargée");
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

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
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
        }

        // ------------------------------------------------------------------ pont de la branche : deux au plus

        /// <summary>
        /// 1, 2, 3 ou 4 joueurs (entrées simulées, les autres sont des bots) tentent l'un après l'autre de passer le trou à la branche.
        /// Avant que le pont soit abaissé, jamais plus de deux caméléons de l'autre côté ; un joueur n'est refusé que si deux sont déjà
        /// passés ; le levier ne répond qu'à ceux de l'autre rive ; une fois le pont abaissé, tout le monde passe, personne ne tombe.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator M1_Pont_deux_au_plus_de_l_autre_cote_avant_l_abaissement([Values(1, 2, 3, 4)] int joueurs)
        {
            yield return Load();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(Branche, true);
            var zone = (Palier2Branche)dir.zones[Branche];
            yield return TestKit.Wait(1f);
            var humans = new List<(ChameleonCharacter c, ProgrammableInputSource input)>();
            foreach (var id in Order.Take(joueurs))
            {
                var c = ChameleonCharacter.Find(id);
                var input = new ProgrammableInputSource(ControllerKind.Phone);
                c.SetHumanInput(input);
                humans.Add((c, input));
            }
            // les joueurs attendent au bord du trou, comme de vrais joueurs (restés au point de contrôle, ils retiendraient le cadre)
            var takeoff = zone.crossings[0].takeoff.position;
            for (int i = 0; i < humans.Count; i++)
                humans[i].c.Teleport(takeoff + new Vector3(1.2f + 0.9f * i, 0.05f, -1.5f), Quaternion.LookRotation(Vector3.forward));
            yield return TestKit.Wait(0.5f);
            int maxAcross = 0;
            var log = new List<string>();
            bool watching = true;
            IEnumerator Watch()
            {
                while (watching)
                {
                    if (!zone.bridge.IsDown)
                    {
                        int across = ChameleonCharacter.All.Count(c => OnFarBank(zone, c));
                        maxAcross = Mathf.Max(maxAcross, across);
                    }
                    yield return null;
                }
            }
            var watcher = dir.StartCoroutine(Watch());
            int refused = 0, crossed = 0;
            try
            {
                foreach (var (c, input) in humans)
                {
                    var attempt = new Attempt();
                    yield return Swing(c, input, zone, attempt);
                    log.Add($"{c.DisplayName} : {(attempt.crossed ? "passé" : attempt.refused ? "refusé" : "manqué")} " +
                            $"(déjà {attempt.committedAtPress} de l'autre côté ou en route, {attempt.tries} essai(s)" +
                            (attempt.crossed || attempt.refused ? ")" : $", fini en {c.Feet} {c.State}, chutes {dir.Falls})"));
                    if (attempt.crossed) crossed++;
                    if (attempt.refused) refused++;
                    Assert.IsTrue(attempt.crossed || attempt.refused, $"{c.DisplayName} n'a ni traversé ni été refusé : " + string.Join(" | ", log));
                    if (attempt.refused)
                        Assert.GreaterOrEqual(attempt.committedAtPress, Palier2Branche.MaxBeforeBridge,
                                              $"{c.DisplayName} refusé alors que {attempt.committedAtPress} seulement sont passés : " + string.Join(" | ", log));
                }
                // le levier : pas depuis la rive de départ, oui depuis l'autre rive
                var near = ChameleonCharacter.All.FirstOrDefault(c => !c.IsRespawning && !zone.Across(c) && c.Feet.z < zone.bridgeStart.position.z + 0.5f);
                if (near) Assert.IsFalse(zone.lever.CanBeTargetedBy(near), $"{near.DisplayName} ne tire pas le levier depuis la rive de départ");
                var puller = humans.Select(h => h.c).FirstOrDefault(zone.Across);
                if (puller && !zone.bridge.IsDown)
                {
                    Assert.IsTrue(zone.lever.CanBeTargetedBy(puller), $"{puller.DisplayName}, de l'autre côté, peut tirer le levier");
                    var input = humans.First(h => h.c == puller).input;
                    puller.Teleport(zone.leverStand.position + Vector3.up * 0.05f, Quaternion.LookRotation(Flat(zone.lever.AttachPoint - zone.leverStand.position)));
                    yield return TestKit.Wait(0.4f);
                    yield return TestKit.Press(b => input.Tongue = b);
                }
                Time.timeScale = 2f;
                yield return TestKit.WaitUntil(() => zone.bridge.IsDown, 40f);   // sinon un bot de l'autre côté le tire
                Assert.IsTrue(zone.bridge.IsDown, "le pont-levis s'abaisse : " + string.Join(" | ", log));
                // les joueurs restés sur la rive de départ passent par le pont abaissé ; les bots y vont seuls
                foreach (var (c, input) in humans)
                {
                    if (zone.Across(c)) continue;
                    c.Teleport(zone.bridgeStart.position + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.forward));
                    input.Move = CharacterMotor.WorldToInput(Vector3.forward);
                    yield return TestKit.WaitUntil(() => c.Feet.z > zone.bridgeEnd.position.z + 1f, 12f);
                    input.Move = Vector2.zero;
                }
                yield return TestKit.WaitUntil(() => ChameleonCharacter.All.All(zone.Across), 40f);
            }
            finally
            {
                watching = false;
                dir.StopCoroutine(watcher);
                Time.timeScale = 1f;
            }
            string state = string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.Feet} {c.State} « {c.Bot.Status} »"));
            Debug.Log($"M1 PONT {joueurs} JOUEUR(S) : {crossed} passés, {refused} refusés, au plus {maxAcross} de l'autre côté avant l'abaissement, chutes {dir.Falls} — {string.Join(" | ", log)} — {state}");
            Assert.LessOrEqual(maxAcross, Palier2Branche.MaxBeforeBridge, "jamais plus de deux caméléons de l'autre côté avant l'abaissement");
            if (joueurs >= 3) Assert.GreaterOrEqual(refused, 1, "à partir du troisième, la branche est fermée");
            Assert.GreaterOrEqual(crossed, 1, "le premier joueur passe à la branche : " + string.Join(" | ", log));
            Assert.IsTrue(ChameleonCharacter.All.All(zone.Across), "tout le monde est passé, personne ne reste bloqué : " + state);
            Assert.AreEqual(0, dir.Falls, "aucune chute dans le trou");
        }

        /// <summary>
        /// Pont de la branche (restes de l'audit UX du 18/12/2026) : la poignée du levier porte l'anneau doré de la branche (il se
        /// tire à la langue, pas à la Force) tant qu'il n'a pas servi ; deux déjà passés, une joueuse au bord du trou voit sous le
        /// cadenas « 2/2 passés » au lieu de croire à une panne.
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator M1_Pont_branche_fermee_2_sur_2_et_anneau_sur_la_poignee()
        {
            yield return Load();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(Branche, true);
            var zone = (Palier2Branche)dir.zones[Branche];
            var caleane = ChameleonCharacter.Find(CharacterId.Caleane);
            caleane.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            caleo.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));      // immobile, en retrait : la joueuse reste la plus proche
            yield return TestKit.Wait(1f);

            var grip = zone.transform.Find("Anneau_Poignee");
            Assert.IsNotNull(grip, "anneau d'accroche sur la poignée du levier");
            Assert.IsTrue(grip.gameObject.activeInHierarchy, "visible tant que le levier n'a pas servi");
            Assert.Less(Vector3.Distance(grip.position, zone.lever.AttachPoint), 0.05f, "au bout de la poignée");
            var anchor = zone.crossings[0].anchors[0];
            Assert.AreSame(anchor.highlight.GetComponent<MeshFilter>().sharedMesh, grip.GetComponent<MeshFilter>().sharedMesh, "le même anneau que la branche");

            var far = zone.leverStand.position;                                           // deux sont déjà passés
            ChameleonCharacter.Find(CharacterId.Caleon).Teleport(far + new Vector3(1f, 0.05f, 0.8f), Quaternion.identity);
            ChameleonCharacter.Find(CharacterId.Calea).Teleport(far + new Vector3(-1f, 0.05f, 0.8f), Quaternion.identity);
            var takeoff = zone.crossings[0].takeoff.position;
            caleo.Teleport(takeoff + new Vector3(0f, 0.05f, -6f), Quaternion.LookRotation(Vector3.forward));
            yield return TestKit.Wait(0.5f);
            Assert.IsTrue(zone.BranchClosed, "deux de l'autre côté : branche fermée");
            caleane.Teleport(takeoff + Vector3.up * 0.05f, Quaternion.LookRotation(Flat(anchor.AttachPoint - takeoff)));
            yield return TestKit.WaitUntil(() => AnchorMarkers.Instance && AnchorMarkers.Instance.Chip(anchor) != null, 3f);
            string chip = AnchorMarkers.Instance ? AnchorMarkers.Instance.Chip(anchor) : null;
            Debug.Log($"M1 BRANCHE FERMÉE : repère « {chip} », anneau de la poignée {grip.position}");
            Assert.AreEqual("2/2 passés", chip, "sous le cadenas : combien sont déjà passés");
            yield return TestKit.Wait(1.5f);
            TestKit.Photo("Niveau01_palier3_2_sur_2");

            zone.lever.Toggle();                                                          // tiré : l'anneau s'en va
            yield return TestKit.Wait(0.3f);
            Assert.IsFalse(grip.gameObject.activeSelf, "levier tiré : plus d'anneau sur la poignée");
        }

        /// <summary>Debout de l'autre côté du trou : au-delà du milieu du trou, au sol, pas tombé dedans (compté sans le code du jeu).</summary>
        static bool OnFarBank(Palier2Branche zone, ChameleonCharacter c)
        {
            float middle = (zone.crossings[0].takeoff.position.z + zone.crossings[0].landing.position.z) * 0.5f;
            return c && !c.IsRespawning && c.Motor.IsGrounded && c.Feet.z > middle && c.Feet.y > zone.bridgeEnd.position.y - 0.5f;
        }

        class Attempt { public bool crossed, refused; public int committedAtPress, tries; }

        /// <summary>
        /// Un joueur prend son élan, lance la langue sur la branche, se balance et lâche au bon moment, comme un bot. Il attend que
        /// personne ne soit pendu à la branche (une seule accroche) ; refusé : la langue n'accroche pas alors que la branche est fermée.
        /// </summary>
        static IEnumerator Swing(ChameleonCharacter c, ProgrammableInputSource input, Palier2Branche zone, Attempt result)
        {
            var crossing = zone.crossings[0];
            var anchor = crossing.anchors[0];
            Vector3 dir = anchor.SwingDirection;
            for (int tries = 1; tries <= 3; tries++)
            {
                result.tries = tries;
                input.Clear();
                yield return TestKit.WaitUntil(() => !ChameleonCharacter.All.Any(o => o != c && ReferenceEquals(o.Tongue.Target, anchor)), 10f);
                c.Teleport(crossing.takeoff.position + Vector3.up * 0.05f, Quaternion.LookRotation(Flat(anchor.AttachPoint - crossing.takeoff.position)));
                yield return TestKit.Wait(0.5f);
                result.committedAtPress = zone.Committed;
                bool closed = zone.BranchClosed;
                yield return TestKit.Press(b => input.Tongue = b);
                float end = Time.time + 1.2f;
                while (Time.time < end && c.State != CharacterState.Swinging) yield return null;
                if (c.State == CharacterState.Swinging) break;
                if (closed) { result.refused = true; input.Clear(); yield break; }
            }
            if (c.State != CharacterState.Swinging) { input.Clear(); yield break; }
            input.Move = CharacterMotor.WorldToInput(dir);
            float swingEnd = Time.time + 6f;
            while (Time.time < swingEnd && c.State == CharacterState.Swinging)
            {
                float along = Vector3.Dot(c.Center - anchor.AttachPoint, dir);
                if (along > 0.9f && Vector3.Dot(c.Tongue.SwingVelocity, dir) > 0f) input.Jump = true;
                yield return null;
            }
            input.Jump = false;
            float landEnd = Time.time + 4f;
            while (Time.time < landEnd && !(c.Motor.IsGrounded && c.State == CharacterState.Normal))
            {
                input.Move = CharacterMotor.WorldToInput(Flat(crossing.landing.position - c.Feet).normalized);
                yield return null;
            }
            input.Clear();
            yield return TestKit.Wait(0.3f);
            result.crossed = OnFarBank(zone, c) && zone.Across(c);
        }

        // ------------------------------------------------------------------ leviers balisés

        /// <summary>Chaque levier de la map 1 est balisé et s'allume quand l'équipe arrive ; celui du premier pont est tout près du pont.</summary>
        [UnityTest, Timeout(200000)]
        public IEnumerator M1_Leviers_balises_et_levier_du_premier_pont_rapproche()
        {
            yield return Load();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            var beacons = Object.FindObjectsByType<LeverBeacon>(FindObjectsSortMode.None);
            var levers = Object.FindObjectsByType<Lever>(FindObjectsSortMode.None);
            Assert.AreEqual(4, levers.Length, "quatre leviers dans la map 1");
            foreach (var l in levers) Assert.IsTrue(beacons.Any(b => b.lever == l), $"{l.name} a sa balise lumineuse");

            var branch = (Palier2Branche)dir.zones[Branche];
            float afterBridge = branch.lever.transform.position.z - branch.bridgeEnd.position.z;
            Assert.That(afterBridge, Is.InRange(0f, 2.5f), $"levier du premier pont juste après le pont ({afterBridge:0.0} m)");
            float fromStart = Vector3.Distance(branch.bridgeStart.position + Vector3.up * 0.5f, branch.lever.AttachPoint);
            Debug.Log($"M1 LEVIER BRANCHE à {branch.lever.transform.position} : {afterBridge:0.0} m après le pont, {fromStart:0.0} m de la rive de départ");

            foreach (int index in new[] { Branche, Leviers })
            {
                dir.JumpToZone(index, true);
                yield return TestKit.Wait(2.5f);
                int onScreen = 0;
                foreach (var b in beacons.Where(b => b.zone == dir.zones[index]))
                {
                    Assert.Greater(b.Shown, 0.9f, $"{b.lever.name} s'allume quand l'équipe arrive");
                    var cam = Camera.main.WorldToViewportPoint(b.lever.transform.position);
                    bool seen = cam.z > 0f && cam.x > 0f && cam.x < 1f && cam.y > 0f && cam.y < 1f;
                    if (seen) onScreen++;
                    Debug.Log($"M1 BALISE {b.lever.name} : allumée {b.Shown:0.00}, à l'écran {cam}");
                    if (b.lever == branch.lever) Assert.IsTrue(seen, $"le levier du premier pont est à l'écran dès l'arrivée ({cam})");
                    if (b.paintBody)
                    {
                        var r = b.lever.GetComponentInChildren<Renderer>();
                        Assert.Greater(r.material.GetColor("_EmissionColor").maxColorComponent, 0.3f, $"{b.lever.name} lui-même s'illumine");
                    }
                }
                Assert.GreaterOrEqual(onScreen, 1, $"au moins un levier du palier {dir.zones[index].index} à l'écran dès l'arrivée");
            }
            var branchBeacon = beacons.First(b => b.lever == branch.lever);
            branch.lever.Toggle();
            yield return TestKit.Wait(1.5f);
            Assert.Less(branchBeacon.Shown, 0.1f, "le levier tiré s'éteint");
        }

        /// <summary>Les rais de lumière tombent derrière le chemin : aucun ne voile l'équipe ni ce qu'elle doit lire (caméra côté x positif).</summary>
        [UnityTest]
        public IEnumerator M1_Rais_de_lumiere_derriere_le_chemin()
        {
            yield return Load();
            var beams = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.name.StartsWith("REP_Rai_Lumiere")).ToArray();
            Assert.IsNotEmpty(beams, "la forêt a ses rais de lumière");
            foreach (var b in beams) Assert.Less(b.transform.position.x, -3f, $"{b.name} tombe derrière le chemin");
        }

        // ------------------------------------------------------------------ buissons de camouflage

        /// <summary>
        /// Chaque caméléon est caché dans le buisson de sa couleur (pas dans celui d'un autre) ; un buisson vert le cache s'il se
        /// camoufle. Tous cachés, l'esprit plonge sans viser ni toucher personne ; Caléo ressort, l'esprit le vise de nouveau.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator M1_Esprit_buissons_de_couleur_cachent_leur_cameleon()
        {
            yield return Load();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(Esprit, true);
            var zone = (ShelterCrossing)dir.zones[Esprit];
            var spirit = zone.predator;
            yield return TestKit.Wait(0.5f);
            var inputs = new Dictionary<ChameleonCharacter, ProgrammableInputSource>();
            foreach (var c in ChameleonCharacter.All)
            {
                var input = new ProgrammableInputSource(ControllerKind.Phone);
                c.SetHumanInput(input);
                inputs[c] = input;
            }
            var bushes = spirit.shelters.Select(s => s.GetComponent<CamouflageBush>()).Where(b => b).ToArray();
            var colored = bushes.Where(b => !b.anyone).ToArray();
            var green = bushes.Where(b => b.anyone).ToArray();
            Assert.AreEqual(4, colored.Length, "un buisson par couleur de caméléon");
            Assert.GreaterOrEqual(green.Length, 2, "des buissons verts");
            foreach (var b in bushes) Assert.IsNotEmpty(b.leaves, $"{b.name} a son feuillage");

            foreach (var c in ChameleonCharacter.All)
            {
                // les essais à découvert durent 1,4 s : on les commence loin d'un plongeon, qui ramènerait ce caméléon au point de contrôle
                yield return TestKit.WaitUntil(() => !c.IsRespawning && !spirit.IsDiving && spirit.TimeToDive > 2.6f, 20f);
                var own = colored.Single(b => b.owner == c.Id);
                yield return Put(c, own.transform.position);
                Assert.IsTrue(spirit.IsHidden(c), $"{c.DisplayName} est caché dans son buisson ({own.name})");
                Assert.IsTrue(own.Occupied, $"{own.name} sait qu'il protège {c.DisplayName}");
                var other = colored.First(b => b.owner != c.Id);
                yield return Put(c, other.transform.position);
                Assert.IsFalse(spirit.IsHidden(c), $"{c.DisplayName} n'est pas caché dans le buisson d'un autre ({other.name})");
                yield return Put(c, green[0].transform.position);
                Assert.IsFalse(spirit.IsHidden(c), $"{c.DisplayName} sans camouflage n'est pas caché dans un buisson vert");
                c.Camouflage.Refill();
                inputs[c].Camouflage = true;
                yield return TestKit.WaitUntil(() => c.IsCamouflaged, 2f);
                Assert.IsTrue(spirit.IsHidden(c), $"{c.DisplayName} camouflé est caché dans un buisson vert");
                inputs[c].Camouflage = false;
                yield return TestKit.Wait(0.6f);
                c.Camouflage.Refill();
            }

            // tous dans leur buisson : l'esprit plonge sans viser ni toucher personne (après les réapparitions des essais à découvert,
            // qui ramèneraient un caméléon au point de contrôle)
            yield return TestKit.WaitUntil(() => !ChameleonCharacter.All.Any(c => c.IsRespawning), 10f);
            // un piqué lancé contre un caméléon encore à découvert peut l'atteindre pendant qu'on place les autres : on replace alors
            // l'équipe (cinq essais au plus) ; ce que le test vérifie commence une fois les quatre à l'abri
            for (int attempt = 0; attempt < 5 && ChameleonCharacter.All.Any(c => !spirit.IsHidden(c)); attempt++)
            {
                yield return TestKit.WaitUntil(() => !ChameleonCharacter.All.Any(c => c.IsRespawning), 10f);
                foreach (var c in ChameleonCharacter.All) yield return Put(c, colored.Single(b => b.owner == c.Id).transform.position);
            }
            foreach (var c in ChameleonCharacter.All)
                Assert.IsTrue(spirit.IsHidden(c), $"{c.DisplayName} caché dans son buisson au départ (état {c.State}, réapparaît {c.IsRespawning}, touches de l'esprit {spirit.Hits}, à {Vector3.Distance(c.Feet, colored.Single(b => b.owner == c.Id).transform.position):0.0} m du buisson)");
            var exposed = new HashSet<string>();
            Time.timeScale = 2f;
            // le plongeon en cours a pu viser quelqu'un encore à découvert juste avant : on regarde les deux plongeons suivants
            int first = spirit.Dives;
            yield return TestKit.WaitUntil(() => spirit.Dives > first, spirit.period * 1.3f);
            int dives = spirit.Dives, hits = spirit.Hits;
            var aimed = new HashSet<string>();
            yield return TestKit.WaitUntil(() =>
            {
                if (spirit.IsWarning && spirit.Prey) aimed.Add(spirit.Prey.DisplayName);
                foreach (var c in ChameleonCharacter.All) if (!spirit.IsHidden(c)) exposed.Add($"{c.DisplayName} {c.Feet}");
                return spirit.Dives >= dives + 2;
            }, spirit.period * 2.6f);
            Assert.IsEmpty(exposed, "tous restent dans leur buisson pendant les deux plongeons");
            Assert.GreaterOrEqual(spirit.Dives - dives, 2, "l'esprit a plongé deux fois");
            Assert.AreEqual(hits, spirit.Hits, "personne n'est touché dans son buisson");
            Assert.IsEmpty(aimed, "l'esprit ne vise personne quand tous sont cachés : " + string.Join(", ", aimed));

            // Caléo ressort : l'esprit le vise et plonge sur lui
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            yield return Put(caleo, spirit.areaCenter);
            Assert.IsFalse(spirit.IsHidden(caleo), "Caléo ressorti n'est plus caché");
            yield return TestKit.WaitUntil(() => spirit.Prey == caleo, spirit.period * 1.5f);
            Assert.AreEqual(caleo, spirit.Prey, "l'esprit vise de nouveau Caléo une fois sorti du buisson");
            int before = spirit.Hits;
            yield return TestKit.WaitUntil(() => spirit.Hits > before || caleo.IsRespawning, spirit.period * 1.5f);
            Time.timeScale = 1f;
            Assert.IsTrue(spirit.Hits > before || caleo.IsRespawning, "à découvert, Caléo est touché");
            foreach (var c in ChameleonCharacter.All.Where(c => c != caleo)) Assert.IsFalse(c.IsRespawning, $"{c.DisplayName}, resté dans son buisson, est épargné");
        }

        static IEnumerator Put(ChameleonCharacter c, Vector3 at)
        {
            c.Teleport(at + Vector3.up * 0.1f, c.transform.rotation);
            yield return TestKit.Wait(0.35f);
        }

        // ------------------------------------------------------------------ repères au sol

        /// <summary>
        /// Un repère au sol à l'entrée de chaque épreuve qui demande des pouvoirs, aux couleurs des pouvoirs vraiment attendus et dans
        /// leur ordre ; aucun là où aucun pouvoir ne sert (la branche, la finale). Il s'allume dès l'arrivée et se voit à l'écran.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator M1_Reperes_au_sol_couleurs_des_pouvoirs_attendus()
        {
            yield return Load();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            var signs = Object.FindObjectsByType<PowerFloorSign>(FindObjectsSortMode.None);
            var expected = new Dictionary<int, CharacterId[]>();
            for (int i = 0; i < dir.zones.Length; i++)
            {
                var z = dir.zones[i];
                if (z is IPowerRelay r) expected[i] = r.RelaySteps;
                else if (z is ShelterCrossing) expected[i] = new[] { CharacterId.Caleon };
            }
            foreach (var kv in expected)
            {
                var zone = dir.zones[kv.Key];
                var sign = signs.SingleOrDefault(s => s.zone == zone);
                Assert.IsNotNull(sign, $"repère au sol au palier {zone.index} « {zone.title} »");
                CollectionAssert.AreEqual(kv.Value, sign.Steps, $"repère du palier {zone.index} : les pouvoirs attendus, dans l'ordre");
            }
            Assert.AreEqual(expected.Count, signs.Length, "aucun repère là où aucun pouvoir n'est attendu (branche, finale)");
            foreach (var kv in expected)
            {
                dir.JumpToZone(kv.Key, true);
                var sign = signs.Single(s => s.zone == dir.zones[kv.Key]);
                yield return TestKit.Wait(2.5f);
                Assert.Greater(sign.Shown, 0.9f, $"repère du palier {sign.zone.index} allumé dès l'arrivée");
                var v = Camera.main.WorldToViewportPoint(sign.transform.position);
                Debug.Log($"M1 REPÈRE palier {sign.zone.index} « {sign.zone.title} » : {string.Join(" → ", sign.Steps)}, à l'écran en {v}");
                Assert.IsTrue(v.z > 0f && v.x > 0.03f && v.x < 0.97f && v.y > 0.03f && v.y < 0.97f, $"repère du palier {sign.zone.index} à l'écran ({v})");
                int pips = sign.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Pastille_"));
                Assert.AreEqual(sign.Steps.Length, pips, "une pastille par pouvoir");
            }
        }
    }
}
