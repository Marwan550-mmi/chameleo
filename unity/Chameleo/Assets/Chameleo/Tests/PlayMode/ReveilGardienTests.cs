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
    /// Map 1, palier 7 « Le réveil du gardien » (décembre 2026), joué par quatre joueurs simulés : la Vigilance de Caléa trouve le
    /// mécanisme caché, la Force de Caléo rebondit tant qu'il est scellé, la Révélation de Caléane montre la combinaison, chacun
    /// recopie un symbole en montant sur une dalle (rester dessus ne la fait pas tourner), Caléo pousse le bloc, le géant se réveille,
    /// le dôme de Caléon arrête ses rochers et le géant s'écarte du passage. Des captures de la télé sont écrites dans Logs/Palier7.
    /// </summary>
    public class ReveilGardienTests
    {
        const string Map1 = "Niveau01_GrandeForet", Captures = "Logs/Palier7/";
        const int Gardien = 6;
        static readonly CharacterId[] DialOrder = { CharacterId.Calea, CharacterId.Caleane, CharacterId.Caleo, CharacterId.Caleon };

        readonly Dictionary<CharacterId, ProgrammableInputSource> inputs = new Dictionary<CharacterId, ProgrammableInputSource>();

        static IEnumerator Load()
        {
            TestKit.Setup();
            yield return TestKit.TvScreen();
            SceneManager.LoadScene(Map1);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            Assert.IsNotNull(LevelDirector.Current, "map 1 chargée");
        }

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

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward; }

        static void Put(ChameleonCharacter c, Vector3 at, Vector3 look) => c.Teleport(at + Vector3.up * 0.05f, Quaternion.LookRotation(Flat(look - at)));

        IEnumerator Power(CharacterId id) => TestKit.Press(b => inputs[id].Power = b);

        [UnityTest, Timeout(300000)]
        public IEnumerator M1_Palier7_reveil_du_gardien_a_quatre_joueurs()
        {
            yield return Load();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(Gardien, true);
            var zone = (Palier5Gardien)dir.zones[Gardien];
            var mech = zone.mechanism;
            var giant = zone.giant;
            foreach (var id in DialOrder)                                   // la main aux joueurs tout de suite : sinon les bots jouent déjà
            {
                var input = new ProgrammableInputSource(ControllerKind.Phone);
                ChameleonCharacter.Find(id).SetHumanInput(input);
                inputs[id] = input;
            }
            yield return TestKit.Wait(1f);
            var points = zone.checkpoint.points;
            for (int i = 0; i < 4; i++) Put(ChameleonCharacter.Find(DialOrder[i]), points[i].position + Vector3.forward * 1.5f, giant.HeadPosition);
            yield return TestKit.Wait(2f);
            Film("1_gardien_endormi");
            Assert.AreEqual(GuardianMechanism.Stage.Hidden, mech.State, "mécanisme caché à l'arrivée");
            Assert.IsFalse(mech.IsForceAvailable, "la Force ne trouve rien tant que Caléa n'a rien vu");
            Assert.AreEqual(StoneGiant.Mood.Asleep, giant.State);
            Assert.IsTrue(giant.blockWall.enabled, "le géant ferme le passage");
            Assert.IsTrue(Physics.Linecast(Above(96f), Above(100.6f), 1 << Layers.Gameplay, QueryTriggerInteraction.Ignore), "rien ne passe tant qu'il dort");

            // 1. Caléa : sa Vigilance trouve le mécanisme
            var calea = ChameleonCharacter.Find(CharacterId.Calea);
            Put(calea, zone.scoutStand.position, giant.HeadPosition);
            yield return TestKit.Wait(0.3f);
            yield return Power(CharacterId.Calea);
            yield return TestKit.WaitUntil(() => mech.State == GuardianMechanism.Stage.Found, 3f);
            Assert.AreEqual(GuardianMechanism.Stage.Found, mech.State, "la Vigilance de Caléa trouve le mécanisme caché");
            Assert.IsTrue(mech.dials.All(d => d.IsAwake), "les quatre dalles sortent de la mousse");
            yield return TestKit.Wait(1f);
            Film("2_mecanisme_trouve");

            // Caléo pousse trop tôt : le bloc est scellé
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            Put(caleo, zone.pushStand.position, mech.block.transform.position);
            yield return TestKit.Wait(0.4f);
            yield return Power(CharacterId.Caleo);
            yield return TestKit.Wait(0.4f);
            Assert.GreaterOrEqual(mech.Refusals, 1, "la Force fait trembler le bloc scellé");
            Assert.AreEqual(GuardianMechanism.Stage.Found, mech.State, "le bloc n'a pas bougé");

            // 2. Caléane révèle la combinaison
            var caleane = ChameleonCharacter.Find(CharacterId.Caleane);
            Put(caleane, zone.revealStand.position, mech.RevealPosition);
            yield return TestKit.Wait(0.3f);
            yield return Power(CharacterId.Caleane);
            yield return TestKit.WaitUntil(() => mech.State == GuardianMechanism.Stage.Revealed, 3f);
            Assert.AreEqual(GuardianMechanism.Stage.Revealed, mech.State, "la Révélation de Caléane montre les symboles");
            Assert.AreEqual(4, mech.Combination.Distinct().Count(), "quatre symboles différents");
            Assert.IsFalse(mech.dials.Any(d => d.IsRight), "aucune dalle juste au départ");
            yield return TestKit.Wait(1.5f);
            Film("3_symboles_reveles");

            // 3. l'énigme : rester sur une dalle ne la fait pas tourner ; en descendre et remonter, si
            var first = mech.dials[0];
            Put(calea, first.transform.position, giant.HeadPosition);
            yield return TestKit.Wait(0.3f);
            int turns = first.Turns;
            Assert.AreEqual(1, turns, "monter sur la dalle la fait tourner d'un cran");
            yield return TestKit.Wait(0.8f);
            Assert.AreEqual(turns, first.Turns, "rester dessus ne la fait pas tourner");
            for (int i = 0; i < 4; i++)
            {
                var dial = mech.dials[i];
                var c = ChameleonCharacter.Find(DialOrder[i]);
                for (int n = 0; n < 6 && !dial.IsRight; n++)
                {
                    Put(c, dial.transform.position + Vector3.right * 1.6f, giant.HeadPosition);
                    yield return TestKit.Wait(0.25f);
                    Put(c, dial.transform.position, giant.HeadPosition);
                    yield return TestKit.Wait(0.25f);
                }
                Assert.IsTrue(dial.IsRight, $"dalle {i + 1} recopiée par {c.DisplayName}");
            }
            yield return TestKit.Wait(0.3f);
            Assert.AreEqual(GuardianMechanism.Stage.Unlocked, mech.State, "les quatre dalles justes déverrouillent le bloc");
            Assert.AreEqual(4, mech.dials.SelectMany(d => d.TurnedBy).Distinct().Count(), "les quatre joueurs ont tourné une dalle");
            Film("4_dalles_justes");

            // 4. l'équipe s'abrite, Caléo pousse le bloc
            var caleon = ChameleonCharacter.Find(CharacterId.Caleon);
            Put(caleon, zone.shelter.position, giant.HeadPosition);
            Put(calea, zone.shelter.position + new Vector3(0.8f, 0f, 0.3f), giant.HeadPosition);
            Put(caleane, zone.shelter.position + new Vector3(-0.3f, 0f, -0.9f), giant.HeadPosition);
            Put(caleo, zone.pushStand.position, mech.block.transform.position);
            yield return TestKit.Wait(0.4f);
            int refusals = mech.Refusals;
            yield return Power(CharacterId.Caleo);
            yield return TestKit.WaitUntil(() => mech.State >= GuardianMechanism.Stage.Sliding, 2f);
            Assert.AreEqual(refusals, mech.Refusals, "déverrouillé, le bloc obéit à la Force");
            yield return TestKit.Wait(0.5f);
            Put(caleo, zone.shelter.position + new Vector3(-0.6f, 0f, 0.8f), giant.HeadPosition);
            yield return TestKit.WaitUntil(() => giant.State == StoneGiant.Mood.Waking, 4f);
            Assert.AreEqual(StoneGiant.Mood.Waking, giant.State, "le bloc dans l'encoche réveille le géant");
            yield return TestKit.Wait(1.1f);
            Film("5_reveil");
            yield return Power(CharacterId.Caleon);                        // 5. Caléon : le dôme
            yield return TestKit.WaitUntil(() => giant.State == StoneGiant.Mood.Awake, 4f);
            Assert.IsFalse(zone.guardian.Silenced, "réveillé, il attaque");
            Assert.IsTrue(giant.blockWall.enabled, "réveillé, il ferme encore le passage");
            yield return TestKit.WaitUntil(() => zone.guardian.State == StoneGuardian.Phase.Charging, 4f);
            yield return TestKit.Wait(0.9f);
            Film("6_attaque_sous_le_dome");
            yield return TestKit.WaitUntil(() => giant.State >= StoneGiant.Mood.Calming, 12f);
            Assert.GreaterOrEqual(giant.State, StoneGiant.Mood.Calming, $"le dôme arrête ses rochers ({zone.guardian.Blocked} arrêtés) : il s'apaise");
            Assert.GreaterOrEqual(zone.guardian.Blocked, Palier5Gardien.CalmAfter);
            yield return TestKit.Wait(1.6f);
            Film("7_il_s_ecarte");
            yield return TestKit.WaitUntil(() => giant.State == StoneGiant.Mood.Calm, 8f);
            yield return TestKit.Wait(0.5f);
            Film("8_passage_libre");
            Assert.IsTrue(giant.PassageOpen, "le passage est libre");
            Assert.IsFalse(giant.blockWall.enabled);
            Assert.IsFalse(Physics.Linecast(Above(96f), Above(100.6f), 1 << Layers.Gameplay, QueryTriggerInteraction.Ignore), "plus rien ne ferme le chemin du pont");
            Assert.AreEqual(4, zone.RelayDone, "frise : les quatre pouvoirs ont servi");
            Debug.Log($"M1_REVEIL_GARDIEN combinaison {string.Join("-", mech.Combination)} — tours de dalles {mech.dials.Sum(d => d.Turns)} — rochers arrêtés {zone.guardian.Blocked} — refus {mech.Refusals}");
        }

        /// <summary>Point à 0,6 m au-dessus du sol, sur l'axe du chemin (x Blender = <paramref name="bx"/>).</summary>
        static Vector3 Above(float bx) => new Vector3(0f, 0.6f, bx);

        static void Film(string name)
        {
            var cam = Camera.main;
            if (!cam) return;
            var rt = new RenderTexture(1280, 720, 24);
            var previous = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = previous;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            System.IO.Directory.CreateDirectory(Captures);
            System.IO.File.WriteAllBytes(Captures + name + ".png", tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
        }
    }
}
