using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Compréhension (tests joueurs de décembre 2026) : l'information utile apparaît près du caméléon concerné (jauges au-dessus de lui),
    /// et une consigne montre à qui elle s'adresse (prénom coloré, pastille « pour », signal au-dessus du caméléon).
    /// </summary>
    public class ComprehensionTests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [TearDown] public void TearDown() => TestKit.Teardown();

        static void Camera()
        {
            var cam = TestKit.Empty("Camera_Test", new Vector3(0f, 6f, -9f));
            cam.tag = "MainCamera";
            cam.AddComponent<Camera>();
            cam.transform.LookAt(Vector3.up);
        }

        [Test]
        public void Les_prenoms_sont_colores_un_par_un_sans_confondre_Caleo_et_Caleon()
        {
            string s = GameText.TintNames("Caléon protège Caléo et Caléane aide Caléa.", true);
            foreach (var name in GameText.Names) StringAssert.Contains(">" + name + "</color></b>", s, name);
            Assert.AreEqual(CharacterId.Caleo, GameText.Addressee("Caléo, pousse le rondin !"));
            Assert.AreEqual(CharacterId.Caleon, GameText.Addressee("Caléon : ton bouclier !"));
            Assert.IsNull(GameText.Addressee("Le pont de Caléo s'ouvre."), "phrase pour tout le monde");
        }

        [UnityTest]
        public IEnumerator Le_camouflage_et_la_recharge_du_pouvoir_s_affichent_au_dessus_du_cameleon()
        {
            TestKit.FlatGround();
            Camera();
            var gauges = CharacterGauges.Ensure();
            var c = TestKit.Spawn(CharacterId.Caleon, Vector3.zero, out var input);
            yield return TestKit.Wait(0.5f);
            Assert.IsFalse(gauges.Showing(c, out _, out _), "rien au-dessus d'un caméléon au repos");

            input.Camouflage = true;
            yield return TestKit.Wait(1.2f);
            Assert.IsTrue(c.IsCamouflaged);
            Assert.IsTrue(gauges.Showing(c, out bool camo, out _) && camo, "jauge du camouflage visible pendant qu'il se vide");
            input.Camouflage = false;

            yield return TestKit.Press(b => input.Power = b);
            yield return TestKit.Wait(0.5f);
            Assert.IsTrue(gauges.Showing(c, out _, out bool power) && power, "anneau du pouvoir visible pendant l'effet et la recharge");
            Object.Destroy(gauges.gameObject);
        }

        [UnityTest]
        public IEnumerator Une_consigne_montre_a_qui_elle_s_adresse()
        {
            TestKit.FlatGround();
            Camera();
            var gauges = CharacterGauges.Ensure();
            var canvas = UIFactory.ScreenCanvas("HUD_Test", 10);
            TestKit.Created.Add(canvas.gameObject);
            var panel = CaleaGuidePanel.Create((RectTransform)canvas.transform);
            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(1f, 0f, 0f), out _);
            TestKit.Spawn(CharacterId.Caleane, new Vector3(-1f, 0f, 0f), out _);
            yield return TestKit.Wait(0.3f);
            CaleaGuide.ResetAll();
            Assert.IsTrue(CaleaGuide.Say("test_pour", "Caléo : pousse le rondin avec ta Force.", GuideKind.Tip));
            yield return TestKit.Wait(0.4f);
            Assert.AreEqual(CharacterId.Caleo, panel.Target, "pastille « pour » au nom de Caléo");
            Assert.IsTrue(gauges.Calling(caleo), "signal qui rebondit au-dessus de Caléo");
            Assert.IsTrue(gauges.Showing(caleo, out _, out _));
            Object.Destroy(gauges.gameObject);
        }
    }
}
