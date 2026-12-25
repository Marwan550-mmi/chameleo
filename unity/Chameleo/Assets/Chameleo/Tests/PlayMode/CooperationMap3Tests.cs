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
    /// <summary>Map 3 (grottes de lumière) : une seule idée par épreuve, repères au sol là où un pouvoir est nécessaire.</summary>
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
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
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
            // paliers 1, 5 et finale : aucun pouvoir nécessaire, donc aucune couleur au sol
            Assert.AreEqual(new[] { 2, 3, 4, 6 }, signs.Select(s => s.zone.index).ToArray(), "un repère seulement là où un pouvoir est nécessaire");
            Assert.AreEqual(new[] { CharacterId.Caleo }, signs[0].Steps, "orgues");
            Assert.AreEqual(new[] { CharacterId.Caleane }, signs[1].Steps, "piliers");
            Assert.AreEqual(new[] { CharacterId.Calea }, signs[2].Steps, "sentier");
            Assert.AreEqual(new[] { CharacterId.Caleo }, signs[3].Steps, "pont vivant");
            foreach (var s in signs)
                Assert.IsTrue(Physics.Raycast(s.transform.position + Vector3.up, Vector3.down, 1.3f, Layers.SolidMask, QueryTriggerInteraction.Ignore),
                              $"repère du palier {s.zone.index} posé sur le sol ({s.transform.position})");
        }

        /// <summary>Palier 6 : le levier se voit, seul Caléo le tire, et les trous ne s'éveillent qu'une fois le pont levé.</summary>
        [UnityTest]
        public IEnumerator Pont_vivant_Caleo_leve_le_pont()
        {
            yield return Load();
            for (int i = 0; i < 4; i++) Human((CharacterId)i);
            var dir = LevelDirector.Current;
            dir.JumpToZone(5, true);
            var zone = (Palier6PontPierre)dir.zones[5];
            yield return TestKit.Wait(1f);
            Assert.IsTrue(zone.vents.Length == 2 && zone.vents.All(v => !v.Armed), "deux trous, endormis");
            Assert.IsFalse(zone.bridge.ApplyForce(ChameleonCharacter.Find(CharacterId.Calea), Vector3.forward), "trop lourd pour Caléa");
            Assert.IsTrue(zone.bridge.ApplyForce(ChameleonCharacter.Find(CharacterId.Caleo), Vector3.forward), "Caléo le tire");
            yield return TestKit.WaitUntil(() => zone.bridge.IsTight, 5f);
            yield return null;
            Assert.AreEqual(1, zone.RelayDone);
            Assert.IsTrue(zone.vents.All(v => v.Armed), "le pont levé, les trous s'éveillent");
        }

        /// <summary>
        /// Palier 6 : avertissement, éruption, extinction, toujours dans cet ordre ; des cailloux sans collision, qui retombent dans le cercle ;
        /// aucune lumière ajoutée ; l'un après l'autre ; et longtemps éteints.
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator Trous_volcaniques_previennent_crachent_puis_s_eteignent()
        {
            yield return Load();
            for (int i = 0; i < 4; i++) Human((CharacterId)i);
            var dir = LevelDirector.Current;
            dir.JumpToZone(5, true);
            var zone = (Palier6PontPierre)dir.zones[5];
            zone.bridge.ForceTight();
            yield return TestKit.Wait(0.1f);
            var order = new System.Collections.Generic.List<CaveHazard.Phase>();
            var h = zone.vents[0];
            float far = 0f, top = 0f, bothOut = 0f, start = Time.time;
            int most = 0, outRocks = 0, together = 0;
            while (Time.time - start < 1f + CaveHazard.Period + CaveHazard.WarningTime * 0.5f)
            {
                if (order.Count == 0 || order[order.Count - 1] != h.Now) order.Add(h.Now);
                most = Mathf.Max(most, h.RocksInAir);
                if (h.Now == CaveHazard.Phase.Out) outRocks = Mathf.Max(outRocks, h.RocksInAir);
                if (zone.vents.All(v => v.Now == CaveHazard.Phase.Erupting)) together++;
                if (zone.vents.All(v => v.Now == CaveHazard.Phase.Out)) bothOut += Time.deltaTime;
                foreach (var r in h.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("Caillou_")))
                {
                    Vector3 d = r.transform.position - h.transform.position;
                    top = Mathf.Max(top, d.y);
                    d.y = 0f;
                    far = Mathf.Max(far, d.magnitude);
                }
                yield return null;
            }
            Debug.Log($"M3L_TROU {string.Join(">", order)}, cailloux {most}, éteint {outRocks}, hauteur {top:0.0} m, écart {far:0.00}/{h.radius} m, ensemble {together}, tous deux éteints {bothOut:0.0} s");
            Assert.AreEqual(new[] { CaveHazard.Phase.Out, CaveHazard.Phase.Warning, CaveHazard.Phase.Erupting, CaveHazard.Phase.Out, CaveHazard.Phase.Warning }, order.ToArray(), "toujours le même ordre");
            Assert.Greater(most, 12, "de vrais cailloux");
            Assert.AreEqual(0, outRocks, "éteint : plus un seul caillou");
            Assert.Greater(top, 1.2f, "ils montent");
            Assert.LessOrEqual(far, h.radius + 0.05f, "ils retombent dans la zone touchée");
            Assert.AreEqual(0, together, "l'un après l'autre");
            Assert.Greater(bothOut, 3f, "du temps, les deux trous éteints");
            Assert.AreEqual(0, h.GetComponentsInChildren<Light>().Length, "pas de halo");
            Assert.AreEqual(0, h.GetComponentInChildren<RockBurst>().GetComponentsInChildren<Collider>(true).Length, "les cailloux ne bloquent pas le chemin");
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
            Assert.AreEqual(1, zone.RelayDone);
        }

        /// <summary>Palier 1 : le pont tient tant qu'une dalle est tenue, sur l'une ou l'autre rive, par n'importe qui.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Pont_de_cristal_tient_tant_qu_une_dalle_est_tenue()
        {
            yield return Load();
            for (int i = 0; i < 4; i++) Human((CharacterId)i);
            var dir = LevelDirector.Current;
            dir.JumpToZone(0, true);
            var zone = (Palier1PontCristal)dir.zones[0];
            yield return TestKit.Wait(0.5f);
            Assert.IsFalse(zone.bridge.IsActive, "personne sur une dalle : pas de pont");
            var calea = ChameleonCharacter.Find(CharacterId.Calea);
            Vector3 home = calea.Feet;
            foreach (var plate in new[] { zone.nearPlate, zone.farPlate })
            {
                calea.Teleport(plate.transform.position + Vector3.up * 0.1f, Quaternion.identity);
                yield return TestKit.WaitUntil(() => zone.bridge.IsActive, 2f);
                Assert.IsTrue(zone.bridge.IsActive, plate.name + " tenue : le pont est là");
                calea.Teleport(home + Vector3.up * 0.1f, Quaternion.identity);
                yield return TestKit.WaitUntil(() => !zone.bridge.IsActive, 3f);
                Assert.IsFalse(zone.bridge.IsActive, plate.name + " quittée : il disparaît");
            }
        }

        static void GatherAt(Vector3 at)
        {
            foreach (var c in ChameleonCharacter.All.ToArray()) c.Teleport(at + PuzzleZone.Formation(c) * 0.7f + Vector3.up * 0.1f, Quaternion.identity);
        }

        /// <summary>Palier 5 : le cercle rouge se voit dès la visée et sans pouvoir, se fige avant le choc ; touché, on est repoussé ; le dôme protège.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator Lucioche_cercle_rouge_visible_puis_fige([Values(false, true)] bool dome)
        {
            yield return Load();
            var inputs = Enumerable.Range(0, 4).ToDictionary(i => (CharacterId)i, i => Human((CharacterId)i));
            var dir = LevelDirector.Current;
            dir.JumpToZone(4, true);
            var l = ((NidLucioche)dir.zones[4]).lucioche;
            Assert.IsNotNull(l.rig.Model, "modèle chargé");
            Assert.IsNotNull(l.rig.Skin.GetTexture("_BaseMap"), "sa vraie texture");
            Assert.AreEqual(1f, l.rig.Skin.GetColor("_BaseColor").a, "opaque");
            GatherAt(l.Nest);
            yield return TestKit.WaitUntil(() => l.Now == LuciocheDuNid.Mood.Aiming, 15f);
            yield return null;
            var ring = GameObject.Find("Cercle_Rouge");
            Assert.IsTrue(ring && l.MarkVisible, "cercle au sol dès le début de la visée");
            Color c = ring.GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor");
            Assert.IsTrue(c.r > 0.9f && c.g < 0.3f && c.b < 0.3f && c.a > 0.5f, $"rouge et bien visible ({c})");
            yield return TestKit.WaitUntil(() => l.Frozen, 5f);
            Vector3 frozen = l.Impact;
            float warned = l.TimeToImpact;
            Assert.Greater(warned, 1.5f, "figé assez tôt pour sortir");
            yield return TestKit.WaitUntil(() => l.TimeToImpact < 0.8f, 5f);
            inputs[CharacterId.Caleon].Power = dome;
            yield return TestKit.WaitUntil(() => l.Dives == 1, 5f);
            Debug.Log($"M3L_LUCIOCHE dôme {dome} : figé {warned:0.0} s avant, touchés {l.Hits}, esquivés {l.Dodged}, chutes {dir.Falls}");
            Assert.Less(Vector3.Distance(frozen, l.Impact), 0.01f, "le cercle figé ne bouge plus");
            if (dome) Assert.AreEqual(1, l.Dodged, "sous le dôme : personne n'est touché"); else Assert.Greater(l.Hits, 0, "dans le cercle : touché");
            yield return TestKit.Wait(1f);
            Assert.AreEqual(0, dir.Falls, "repoussé, jamais renvoyé au départ");
        }

        /// <summary>Palier 5 : trois piqués esquivés la calment ; une équipe qui se fait toujours toucher passe quand même.</summary>
        [UnityTest, Timeout(150000)]
        public IEnumerator Lucioche_se_calme_dans_tous_les_cas([Values(false, true)] bool dodge)
        {
            yield return Load();
            for (int i = 0; i < 4; i++) Human((CharacterId)i);
            var dir = LevelDirector.Current;
            dir.JumpToZone(4, true);
            var zone = (NidLucioche)dir.zones[4];
            var l = zone.lucioche;
            Time.timeScale = 2f;
            float start = Time.time;
            while (!zone.Calm && Time.time - start < 100f)
            {
                if (l.Now == LuciocheDuNid.Mood.Circling) GatherAt(l.Nest);
                else if (dodge && l.Frozen) GatherAt(l.Impact + Vector3.back * 5f);
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"M3L_CALME esquive {dodge} : calmée {zone.Calm} en {Time.time - start:0} s, piqués {l.Dives}, esquivés {l.Dodged}, touchés {l.Hits}, chutes {dir.Falls}");
            Assert.IsTrue(zone.Calm && !zone.curtainBody.enabled, "calmée, passage ouvert");
            Assert.AreEqual(dodge ? NidLucioche.DodgesNeeded : NidLucioche.DivesAtMost, l.Dives);
            Assert.AreEqual(0, dir.Falls);
        }

        /// <summary>Palier 6 : les cailloux repoussent sans renvoyer au départ, le dôme les arrête.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Cailloux_repoussent_et_le_dome_les_arrete([Values(false, true)] bool dome)
        {
            yield return Load();
            var inputs = Enumerable.Range(0, 4).ToDictionary(i => (CharacterId)i, i => Human((CharacterId)i));
            var dir = LevelDirector.Current;
            dir.JumpToZone(5, true);
            var zone = (Palier6PontPierre)dir.zones[5];
            zone.bridge.ForceTight();
            yield return TestKit.Wait(0.1f);
            var h = zone.vents[0];
            var caleon = ChameleonCharacter.Find(CharacterId.Caleon);
            caleon.Teleport(h.transform.position + Vector3.up * 0.1f, Quaternion.identity);
            yield return TestKit.WaitUntil(() => h.Now == CaveHazard.Phase.Warning && h.TimeToStrike < 0.6f, 8f);
            Assert.AreEqual(0, h.Hits + h.Blocked, "l'avertissement ne touche personne");
            inputs[CharacterId.Caleon].Power = dome;
            yield return TestKit.WaitUntil(() => h.Hits + h.Blocked > 0, 4f);
            yield return TestKit.Wait(1.5f);
            Debug.Log($"M3L_CAILLOUX dôme {dome} : touchés {h.Hits}, arrêtés {h.Blocked}, chutes {dir.Falls}, pieds {caleon.Feet}");
            if (dome) Assert.IsTrue(h.Hits == 0 && h.Blocked > 0); else Assert.Greater(h.Hits, 0);
            Assert.AreEqual(0, dir.Falls, "jamais jeté dans l'abîme");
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
            var heart = Object.FindAnyObjectByType<FusionLumiere>().sourceRenderers.SelectMany(r => r.sharedMaterials).Where(m => m.name.StartsWith("Coeur_Eveille")).ToList();
            Assert.AreEqual(4, heart.Select(m => m.GetColor("_BaseColor")).Distinct().Count(), "le cœur s'allume aux quatre couleurs");
        }

        /// <summary>
        /// Un joueur seul fait ce qu'il faut : il tient la première dalle. Aucun bot ne doit venir la tenir avec lui et rester derrière (vu le
        /// 24/12 dans une partie simulée : Caléane restait sur la dalle à côté de Caléo, l'équipe n'avançait plus).
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator Joueur_seul_tient_la_dalle_les_trois_bots_passent_puis_lui()
        {
            yield return Load();
            var zone = (Palier1PontCristal)LevelDirector.Current.zones[0];
            var input = Human(CharacterId.Caleo);
            var player = ChameleonCharacter.Find(CharacterId.Caleo);
            Vector3 plate = zone.nearPlate.transform.position;
            yield return TestKit.WaitUntil(() => zone.IsStarted, 20f);
            player.Teleport(plate + Vector3.up * 0.1f, Quaternion.identity);
            Time.timeScale = 2f;
            float start = Time.time;
            bool Past(ChameleonCharacter c) => c.Feet.z > zone.bridgeEnd.position.z - 0.3f;
            int Passed() => ChameleonCharacter.All.Count(c => c != player && Past(c));
            string Where() => string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.Id} {c.Feet} « {(c.Bot ? c.Bot.Status : "")} »"));
            while (Time.time - start < 45f && !(Passed() == 3 && zone.farPlate.IsPressed))
            {
                Vector3 d = plate - player.Feet;                       // il reste sur la dalle et bouge un peu : il n'est pas absent
                d.y = 0f;
                input.Move = d.magnitude > 0.3f ? CharacterMotor.WorldToInput(d.normalized) * 0.5f
                                                : Mathf.Repeat(Time.time, 3f) < 0.15f ? CharacterMotor.WorldToInput(Vector3.right) * 0.4f : Vector2.zero;
                yield return null;
            }
            Debug.Log($"M3L_SEUL {Passed()} bots passés en {Time.time - start:0} s — {Where()}");
            Assert.AreEqual(3, Passed(), "les trois bots traversent pendant que le joueur tient la dalle : " + Where());
            Assert.IsTrue(zone.farPlate.IsPressed, "un bot tient l'autre dalle pour lui : " + Where());
            foreach (var to in new[] { zone.bridgeStart.position, zone.bridgeEnd.position + Vector3.forward * 3f })
                for (float until = Time.time + 15f; Time.time < until && !zone.IsComplete;)
                {
                    Vector3 d = to - player.Feet;
                    d.y = 0f;
                    if (d.magnitude < 0.3f) break;
                    input.Move = CharacterMotor.WorldToInput(d.normalized);
                    yield return null;
                }
            Assert.IsTrue(Past(player), "le joueur traverse à son tour : " + Where());
            Assert.AreEqual(0, LevelDirector.Current.Falls, "personne ne tombe");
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
            string where = string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.Id} {c.Feet} « {(c.Bot ? c.Bot.Status : "")} » v{c.Motor.HorizontalVelocity.magnitude:0.0} {c.State} sol {c.Motor.IsGrounded} bord {CameraFrameLimit.IsHeld(c)} joueur {c.IsHuman}"));
            Debug.Log($"M3L_ABSENT palier {stage + 1}, {idle} : relayé {relayed} à {relayedAt:0} s, terminé {zone.IsComplete} à {Time.time - start:0} s, encore relayé {absent.IsAutoPiloted} — {where}");
            Assert.IsTrue(relayed, "un bot relaie le joueur absent");
            Assert.IsTrue(zone.IsComplete, where);
        }
    }
}
