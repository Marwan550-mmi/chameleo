using System.Collections;
using System.Linq;
using Chameleo.Level02;
using Chameleo.Level03;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Mécaniques ajoutées pour la map 3, testées hors du niveau.</summary>
    public class MecaniquesMap3Tests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [TearDown] public void TearDown() => TestKit.Teardown();

        static PressurePlate Plate(Vector3 pos)
        {
            var p = TestKit.Empty("Plaque", pos).AddComponent<PressurePlate>();
            p.size = new Vector2(1.5f, 1.5f);
            return p;
        }

        [UnityTest]
        public IEnumerator Pont_de_cristal_n_existe_que_tant_qu_un_cristal_est_tenu()
        {
            TestKit.FlatGround();
            var plate = Plate(new Vector3(5f, 0f, 0f));
            var deck = TestKit.Ground(new Vector3(0f, -0.25f, 10f), new Vector3(3f, 0.5f, 8f));
            var bridge = TestKit.Empty("Pont", Vector3.zero).AddComponent<HeldBridge>();
            bridge.plates = new[] { plate };
            bridge.colliders = new[] { deck.GetComponent<Collider>() };
            bridge.solid = new[] { deck.GetComponent<Renderer>() };
            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.05f, 0f), out _);
            yield return TestKit.Wait(0.3f);
            Assert.IsFalse(bridge.IsActive || deck.GetComponent<Collider>().enabled, "pont absent sans cristal tenu");
            caleo.Teleport(new Vector3(5f, 0.05f, 0f), Quaternion.identity);
            yield return TestKit.Wait(0.3f);
            Assert.IsTrue(bridge.IsActive && deck.GetComponent<Collider>().enabled, "pont présent tant que le cristal est tenu");
            caleo.Teleport(new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            yield return TestKit.Wait(0.3f);
            Assert.IsFalse(bridge.IsActive, "le pont disparaît dès qu'on lâche le cristal");
        }

        [UnityTest]
        public IEnumerator Levier_cristal_seul_Caleo_remonte_le_pont_de_pierre()
        {
            TestKit.FlatGround();
            var lever = TestKit.Ground(new Vector3(0f, 0.8f, 2f), new Vector3(1f, 1.6f, 1f));
            var deck = TestKit.Ground(new Vector3(0f, -0.3f, 12f), new Vector3(3.6f, 0.6f, 10f));
            var winch = deck.AddComponent<WinchBridge>();
            winch.winch = lever.GetComponent<Collider>();
            winch.bridge = deck.transform;
            winch.deck = new[] { deck.GetComponent<Collider>() };
            winch.slack = new Vector3(0f, -12f, 0f);
            winch.riseTime = 0.5f;
            var calea = TestKit.Spawn(CharacterId.Calea, new Vector3(3f, 0.05f, 0f), out _);
            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.05f, 0.9f), out var input);
            yield return TestKit.Wait(0.3f);
            Assert.That(deck.transform.position.y, Is.LessThan(-10f), "pont tombé dans l'abîme au départ");
            Assert.IsFalse(winch.ApplyForce(calea, Vector3.forward), "Caléa n'a pas la force de tirer le levier");
            yield return TestKit.Press(b => input.Power = b);
            yield return TestKit.Wait(0.8f);
            Assert.IsTrue(winch.IsTight, "la Force de Caléo remonte le pont");
            Assert.That(deck.transform.position.y, Is.EqualTo(-0.3f).Within(0.01f));
            Assert.IsTrue(deck.GetComponent<Collider>().enabled, "le pont porte les caméléons");
        }

        [UnityTest]
        public IEnumerator La_chose_du_noir_epargne_le_cameleon_camoufle_dans_une_niche()
        {
            TestKit.FlatGround();
            var niche = TestKit.Empty("Niche", new Vector3(1f, 0f, 0f)).transform;
            var root = TestKit.Empty("Chose", new Vector3(0f, 10f, 0f));
            var body = TestKit.Empty("Corps", new Vector3(0f, 10f, 0f)).transform;
            var p = root.AddComponent<DivingPredator>();
            p.body = body;
            p.areaCenter = Vector3.zero;
            p.areaRadius = 15f;
            p.shelters = new[] { niche };
            p.shelterRadius = 2.3f;
            p.period = 3f;
            p.warning = 1f;
            p.diveTime = 0.5f;
            p.phase = 3f - Time.time % 3f + 0.2f;
            var calea = TestKit.Spawn(CharacterId.Calea, new Vector3(0f, 0.05f, 0f), out _);
            var caleane = TestKit.Spawn(CharacterId.Caleane, new Vector3(1.2f, 0.05f, 0f), out var input);
            input.Camouflage = true;
            yield return TestKit.WaitUntil(() => p.Dives >= 1, 6f);
            Assert.AreEqual(1, p.Dives, "un plongeon");
            Assert.IsTrue(caleane.IsCamouflaged && p.IsHidden(caleane), "Caléane camouflée dans la niche");
            Assert.AreEqual(1, p.Hits, "seule Caléa, à découvert, est touchée");
            Assert.That(TestKit.Horizontal(caleane.Feet - new Vector3(1.2f, 0f, 0f)), Is.LessThan(0.3f), "Caléane n'a pas été renvoyée au point de contrôle");
        }

        /// <summary>Corps du caméléon (au-dessus de la hauteur de marche) dans un objet solide.</summary>
        static bool InsideSolid(ChameleonCharacter c)
        {
            var cc = c.Motor.Controller;
            float r = cc.radius * 0.8f;
            Vector3 feet = c.transform.position;
            Vector3 low = feet + Vector3.up * (cc.stepOffset + 0.05f + r), high = feet + Vector3.up * Mathf.Max(cc.height - r, cc.stepOffset + 0.05f + r);
            return Physics.CheckCapsule(low, high, r, Layers.SolidMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// Anneau fixé sur le rebord, en retrait de la paroi (cas des grottes) : le point de suspension sous l'anneau est dans la roche.
        /// Le caméléon se suspend devant la paroi puis passe par-dessus le rebord, sans jamais traverser la roche.
        /// </summary>
        [UnityTest]
        public IEnumerator Traction_vers_un_anneau_pose_sur_le_rebord_ne_traverse_pas_la_paroi()
        {
            TestKit.FlatGround();
            TestKit.Ground(new Vector3(0f, 2f, 5f), new Vector3(8f, 4f, 8f));          // corniche : face à z = 1, sommet à 4 m
            var top = TestKit.Empty("Sommet", new Vector3(0f, 4f, 2.6f)).transform;
            var a = TestKit.Empty("Anneau", new Vector3(0f, 5f, 1.4f)).AddComponent<TongueAnchor>();
            a.kind = TongueTargetKind.Grapple;
            a.landingPoint = top;
            var c = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.05f, -1.5f), out var input);   // en recul : la langue voit l'anneau
            yield return TestKit.Wait(0.3f);
            c.FaceTowards(a.AttachPoint);
            Assert.IsTrue(c.Tongue.FireAt(a), "anneau à portée de langue");
            float inside = 0f, end = Time.time + 5f;
            while (Time.time < end && !(c.State == CharacterState.Normal && !c.Tongue.IsBusy && c.Feet.y > 3.5f))
            {
                if (InsideSolid(c)) inside += Time.deltaTime;
                yield return null;
            }
            yield return TestKit.Wait(0.3f);
            Assert.That(c.Feet.y, Is.EqualTo(4f).Within(0.15f), $"hissé sur la corniche ({c.Feet})");
            Assert.That(inside, Is.LessThan(0.02f), "jamais à travers la paroi");
        }

        [UnityTest]
        public IEnumerator Traction_a_la_langue_hisse_sur_une_corniche_de_4_metres()
        {
            TestKit.FlatGround();
            TestKit.Ground(new Vector3(0f, 2f, 5f), new Vector3(8f, 4f, 8f));          // corniche : face à z = 1, sommet à 4 m
            var top = TestKit.Empty("Sommet", new Vector3(0f, 4f, 2.6f)).transform;
            var a = TestKit.Empty("Anneau", new Vector3(0f, 5.3f, 0.9f)).AddComponent<TongueAnchor>();
            a.kind = TongueTargetKind.Grapple;
            a.landingPoint = top;
            var c = TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.05f, -0.1f), out var input);
            yield return TestKit.Wait(0.3f);
            c.FaceTowards(a.AttachPoint);
            Assert.IsTrue(c.Tongue.FireAt(a), "anneau à portée de langue");
            float inside = 0f, end = Time.time + 4f;
            while (Time.time < end && !(c.State == CharacterState.Normal && !c.Tongue.IsBusy && c.Feet.y > 3.5f))
            {
                if (InsideSolid(c)) inside += Time.deltaTime;
                yield return null;
            }
            yield return TestKit.Wait(0.3f);
            Assert.That(c.Feet.y, Is.EqualTo(4f).Within(0.15f), $"hissé sur la corniche ({c.Feet})");
            Assert.That(inside, Is.LessThan(0.02f), "hissé par-dessus le rebord, jamais à travers la paroi");
            Assert.IsTrue(c.Motor.IsGrounded, "posé sur le sommet");
        }
    }

    /// <summary>Map 3 jouée par quatre bots dans la vraie scène.</summary>
    public class Map3BotsTests
    {
        const string Scene = "Niveau03_GrottesCristal";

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
            Assert.IsNotNull(LevelDirector.Current, "scène de la map 3 chargée");
            Assert.AreEqual(4, ChameleonCharacter.All.Count, "quatre caméléons");
        }

        [UnityTest]
        public IEnumerator Scene_map3_charge_le_decor_GLB_et_ses_paliers()
        {
            yield return LoadLevel();
            yield return TestKit.Wait(0.5f);
            Assert.AreEqual(7, LevelDirector.Current.zones.Length, "six paliers et la finale");
            Assert.IsNotNull(GameObject.Find("Decor_Grottes_Cristal"), "décor GLB de l'équipe");
            foreach (var c in ChameleonCharacter.All)
            {
                Assert.IsTrue(c.Motor.IsGrounded, $"{c.DisplayName} posé au sol au départ ({c.Feet})");
                Assert.IsFalse(c.Visual.IsPlaceholder, $"{c.DisplayName} : modèle définitif");
            }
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
            yield return TestKit.WaitUntil(() => zone.IsComplete, timeout);
            Time.timeScale = 1f;
            string status = string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.State} {c.Feet} « {c.Bot.Status} »"));
            Debug.Log($"MAP3 PALIER {zone.index} ({zone.title}) : {(zone.IsComplete ? "réussi" : "ÉCHEC")} en {Time.time - start:0} s de jeu — chutes {dir.Falls} — {status}");
            Assert.IsTrue(zone.IsComplete, $"map 3, palier {zone.index} « {zone.title} » non terminé par les bots. État : {status}");
        }

        [UnityTest] public IEnumerator M3_Palier1_bots_tiennent_le_cristal_et_passent_le_pont() { yield return PlayZone(0, 150f); }
        [UnityTest] public IEnumerator M3_Palier2_Caleo_bot_brise_le_cristal() { yield return PlayZone(1, 120f); }
        [UnityTest] public IEnumerator M3_Palier3_bots_se_balancent_et_se_hissent() { yield return PlayZone(2, 200f); }
        [UnityTest] public IEnumerator M3_Palier4_bots_franchissent_les_deux_gouffres() { yield return PlayZone(3, 240f); }
        [UnityTest] public IEnumerator M3_Palier5_bots_echappent_a_la_chose_du_noir() { yield return PlayZone(4, 240f); }
        [UnityTest] public IEnumerator M3_Palier6_Caleo_remonte_le_pont_et_tous_traversent() { yield return PlayZone(5, 200f); }

        [UnityTest]
        public IEnumerator M3_Finale_fusion_de_lumiere()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(6, true);
            Time.timeScale = 3f;
            var finale = (RainbowFinale)dir.zones[6];
            yield return TestKit.WaitUntil(() => dir.LevelFinished, 120f);
            Time.timeScale = 1f;
            Assert.IsTrue(finale.FinaleStarted && dir.LevelFinished, "les quatre bots rejoignent le cœur de cristal et la map 3 se termine");
            Assert.That(finale.RainbowProgress, Is.EqualTo(1f).Within(0.01f), "arc-en-ciel complet");
        }
    }
}
