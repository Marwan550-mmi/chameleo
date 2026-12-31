using System.Collections;
using System.Linq;
using Chameleo.Level02;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>31 décembre 2026 : défauts vus en jouant les maps 2 et 3 au clavier, et nouvelle eau de la map 3.</summary>
    public class EauEtReperesTests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [TearDown] public void TearDown() { Time.captureDeltaTime = 0f; TestKit.Teardown(); TestKit.RestoreScreen(); }

        static IEnumerator Load(string scene)
        {
            yield return TestKit.TvScreen();
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            LevelDirector.Current.autoTransition = false;
        }

        /// <summary>Une image figée d'un tiers de seconde en plein saut : il traversait l'eau et restait debout au fond, invisible.</summary>
        [UnityTest]
        public IEnumerator Map2_une_image_figee_en_plein_saut_ne_fait_pas_traverser_la_riviere()
        {
            LogAssert.ignoreFailingMessages = true;                          // une image si longue fait râler des composants sans rapport
            yield return Load("Niveau02_ChutesEmeraude");
            LevelDirector.Current.JumpToZone(6, true);
            yield return TestKit.Wait(0.5f);
            foreach (var other in ChameleonCharacter.All) other.SetHumanInput(new ProgrammableInputSource(ControllerKind.Scripted));
            var c = ChameleonCharacter.All[0];
            foreach (float height in new[] { 11.4f, 10.4f, 9.4f, 8.6f })
                foreach (float speed in new[] { -2f, -6f, -10f })
                {
                    Time.captureDeltaTime = 1f / 60f;
                    c.Teleport(new Vector3(28f, height, 168.2f), Quaternion.identity);
                    yield return null;
                    c.Motor.Velocity = Vector3.up * speed;
                    Time.captureDeltaTime = 0.333f;
                    yield return null;
                    yield return null;
                    Time.captureDeltaTime = 1f / 60f;
                    yield return TestKit.WaitUntil(() => c.State == CharacterState.InWater, 1.5f);
                    Assert.AreEqual(CharacterState.InWater, c.State, $"depuis {height} m à {speed} m/s : l'eau doit le rattraper, il est en {c.Feet}");
                    c.ReleaseState(c.StateOwner);
                }
        }

        [UnityTest]
        public IEnumerator Tyrolienne_tendue_une_mention_dit_ou_sauter_et_le_saut_y_accroche()
        {
            if (LevelDirector.Current)                                       // une map d'un essai précédent garde sa caméra et sa mention
            {
                var before = SceneManager.GetActiveScene();
                SceneManager.SetActiveScene(SceneManager.CreateScene("Terrain_Vide"));
                yield return SceneManager.UnloadSceneAsync(before);
            }
            TestKit.FlatGround();
            var camera = TestKit.Empty("Camera", new Vector3(0f, 9f, -9f)).AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.LookAt(new Vector3(0f, 0f, 2f));
            var plate = TestKit.Empty("Plaque", Vector3.zero).AddComponent<PressurePlate>();
            var station = TestKit.Empty("Tyrolienne", Vector3.zero).AddComponent<ZiplineStation>();
            station.plate = plate;
            station.ring = TestKit.Empty("Anneau", new Vector3(0f, 1.4f, 5f)).transform;
            station.arrival = TestKit.Empty("Arrivee", new Vector3(0f, 0.05f, 7f)).transform;
            var caleon = TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.05f, 0f), out _);
            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.05f, -2.2f), out _);   // derrière Caléon : là, un saut n'accroche pas
            var jump = new ProgrammableInputSource(ControllerKind.Keyboard);
            caleo.SetHumanInput(jump);
            var prompt = TonguePrompt.Ensure();
            TestKit.Created.Add(prompt.gameObject);
            yield return TestKit.Wait(0.5f);
            Assert.AreNotEqual("Sauter ici (Espace)", prompt.Shown, "ligne pas encore tendue");
            Assert.IsTrue(caleon.Tongue.FireAt(station));
            yield return TestKit.WaitUntil(() => station.LineReady && prompt.Shown != null, 3f);
            yield return TestKit.Wait(0.3f);
            Assert.AreEqual("Sauter ici (Espace)", prompt.Shown, "la mention dit quoi faire, avec sa touche");
            caleo.Teleport(station.BoardPoint, Quaternion.identity);
            yield return TestKit.Wait(0.3f);
            yield return TestKit.Press(b => jump.Jump = b);
            yield return TestKit.Wait(0.1f);
            Assert.AreSame(caleo, station.Rider, "sauter là où elle est accroche à la ligne");
            yield return TestKit.Wait(0.4f);
            Assert.AreNotEqual("Sauter ici (Espace)", prompt.Shown, "quelqu'un traverse : elle s'efface");
        }

        [Test]
        public void Aide_clavier_donne_toutes_les_touches()
        {
            foreach (string key in new[] { "ZQSD", "Espace", "E :", "F :", "Maj" }) StringAssert.Contains(key, TeamPage.KeyboardHelp(false));
            foreach (string key in new[] { "Flèches", "J :", "K :", "L :", "M :" }) StringAssert.Contains(key, TeamPage.KeyboardHelp(true));
        }

        [UnityTest]
        public IEnumerator Map3_cascades_et_flaques_ont_leur_vraie_matiere_d_eau()
        {
            yield return Load("Niveau03_GrottesLumiere");
            var pieces = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            var falls = pieces.Where(r => r.name.Contains("_Cascade_0") && !r.name.EndsWith("_Roche") && !r.name.EndsWith("_Brume")).ToList();
            Assert.AreEqual(8, falls.Count);
            foreach (var r in falls)
            {
                Assert.AreEqual(1, r.sharedMaterials.Length, $"{r.name} : une seule couche (plus de barres blanches)");
                Water(r.sharedMaterial, "Chameleo/CascadeGrotte", r.name);
                if (!r.name.StartsWith("ENV_")) continue;
                var pillar = pieces.First(p => p.name == r.name + "_Roche");
                Assert.That(pillar.bounds.max.y, Is.LessThan(r.bounds.max.y + 1.2f), $"{r.name} coule par-dessus son pilier, pas à travers");
            }
            var pools = pieces.Single(r => r.name == "REP_Flaques");
            Assert.AreEqual(2, pools.sharedMaterials.Length, "sol mouillé et eau, sans croissant blanc");
            Water(pools.sharedMaterials[1], "Chameleo/FlaqueGrotte", "flaques");
        }

        /// <summary>Une seule règle sur toute la map 3 : à la couleur d'un caméléon = à lui seul ; doré = à tout le monde.</summary>
        [UnityTest]
        public IEnumerator Map3_chaque_dalle_socle_et_levier_a_la_couleur_de_son_cameleon()
        {
            yield return Load("Niveau03_GrottesLumiere");
            Hue(CharacterId.Caleo, Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).First(r => r.name == "INT_Z4_LevierCristal").sharedMaterials[1], "levier de Caléo");
            var bridge = Object.FindFirstObjectByType<Level03.Palier1PontCristal>();
            foreach (var p in new[] { bridge.nearPlate, bridge.farPlate })
            {
                Assert.IsFalse(p.requireSpecific, "les dalles du pont sont à tout le monde");
                Near(Level01.PowerColors.Tongue, p.glow.sharedMaterials[1], "dalle du pont, dorée");
            }
            var chord = Object.FindFirstObjectByType<Level03.ChordLock>();
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, chord.plates.Select(p => (int)p.requiredCharacter), "une dalle chacun");
            for (int i = 0; i < 4; i++)
            {
                var p = chord.plates[i];
                Assert.IsTrue(p.requireSpecific);
                foreach (var m in p.glow.sharedMaterials) Hue(p.requiredCharacter, m, "dalle " + (i + 1));
                Hue(p.requiredCharacter, chord.organs[i].GetComponentInChildren<Renderer>().sharedMaterial, "orgue de la dalle " + (i + 1));
            }
            var final = Object.FindFirstObjectByType<Level03.FusionLumiere>();
            for (int i = 0; i < 4; i++)
            {
                foreach (var m in final.socleSlabs[i].sharedMaterials) Hue((CharacterId)i, m, "socle " + (CharacterId)i);
                Hue((CharacterId)i, final.socleCrystals[i].sharedMaterial, "cristal du socle " + (CharacterId)i);
                Assert.That(final.socles[i].position.y, Is.EqualTo(final.socles[0].position.y).Within(0.05f), "les quatre rais partent de la même hauteur");
                Vector3 off = final.socleSlabs[i].bounds.center - final.socles[i].position;
                Assert.Less(new Vector2(off.x, off.z).magnitude, 0.2f, "la dalle est à la place du caméléon");
            }
        }

        [UnityTest]
        public IEnumerator Map2_les_cascades_de_la_fin_ont_leur_vraie_matiere_d_eau()
        {
            yield return Load("Niveau02_ChutesEmeraude");
            var pieces = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            foreach (string name in new[] { "Modele_Chute_Fin_Eau", "Z4_Grande_Cascade_Amont", "Z4_Chute_Aval", "Z0_Ilot_Fond_07_Cascade", "Z0_Ilot_Fond_09_Cascade", "Z0_Ilot_Fond_11_Cascade" })
            {
                var r = pieces.Single(p => p.name == name);
                Assert.AreEqual(1, r.sharedMaterials.Length, name);
                Water(r.sharedMaterial, "Chameleo/CascadeGrotte", name);
            }
            var spring = pieces.Single(p => p.name == "Modele_Chute_Fin_Eau").bounds;
            Assert.Less(spring.min.y, -13f, "la chute descend jusqu'au lac");
            Assert.That(new Vector2(spring.min.x, spring.max.z - 236f).magnitude, Is.LessThan(3.5f), "le ruisseau part du bassin de la Source");
        }

        static void Hue(CharacterId id, Material m, string where) => Near(Level01.PowerColors.Of(id), m, where);

        static void Near(Color wanted, Material m, string where)
        {
            Assert.IsNotNull(m, where);
            Color.RGBToHSV(wanted, out float h, out _, out _);
            Color.RGBToHSV(m.GetColor("_BaseColor"), out float g, out float s, out _);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(h * 360f, g * 360f)), 25f, $"{where} : mauvaise teinte ({m.name})");
            Assert.Greater(s, 0.3f, $"{where} : trop gris ({m.name})");
        }

        static void Water(Material m, string shader, string where)
        {
            Assert.IsNotNull(m, where);
            Assert.AreEqual(shader, m.shader.name, where);
            Assert.IsTrue(m.shader.isSupported, where);
        }
    }
}
