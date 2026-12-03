using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Polissage de décembre 2026 : camouflage à énergie limitée, caméra plafonnée qui ne suit plus un joueur isolé, poussée d'un
    /// camarade par Caléo, sauvetage à la langue d'un camarade isolé sur un appui précaire, retours sur téléphone, rôles des deux voix.
    /// </summary>
    public class PolissageTests
    {
        [SetUp] public void SetUp() { TestKit.Setup(); PhoneFeedback.Reset(); CaleaGuide.ResetAll(); }
        [TearDown] public void TearDown() => TestKit.Teardown();

        [UnityTest]
        public IEnumerator Camouflage_s_epuise_se_bloque_puis_se_recharge()
        {
            TestKit.FlatGround();
            var c = TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.1f, 0f), out var input);
            yield return TestKit.Wait(0.3f);
            bool exhausted = false;
            GameEvents.CamouflageExhausted += x => { if (x == c) exhausted = true; };
            input.Camouflage = true;
            Time.timeScale = 4f;
            yield return TestKit.Wait(1.2f);
            Assert.IsTrue(c.IsCamouflaged, "camouflé en maintenant le bouton");
            yield return TestKit.WaitUntil(() => exhausted, 20f);
            Assert.IsTrue(exhausted, $"la jauge s'épuise (≈ {GameplayTuning.CamouflageCapacity} s)");
            yield return TestKit.Wait(0.2f);
            Assert.IsFalse(c.IsCamouflaged, "jauge vide : le camouflage tombe même bouton maintenu");
            Assert.IsTrue(c.Camouflage.Locked, "pas de réactivation tant que la jauge n'est pas remontée");
            input.Camouflage = false;
            yield return TestKit.WaitUntil(() => !c.Camouflage.Locked, 20f);
            Assert.GreaterOrEqual(c.Camouflage.Energy, GameplayTuning.CamouflageReactivate - 0.01f, "déblocage après recharge partielle");
            yield return TestKit.WaitUntil(() => c.Camouflage.Energy >= 0.999f, 30f);
            Time.timeScale = 1f;
            Assert.AreEqual(1f, c.Camouflage.Energy, 0.001f, "recharge complète");
        }

        [UnityTest]
        public IEnumerator Camera_plafonne_le_recul_et_signale_le_joueur_isole()
        {
            TestKit.FlatGround(200f);
            var group = new[] { CharacterId.Caleo, CharacterId.Calea, CharacterId.Caleon }
                .Select((id, i) => TestKit.Spawn(id, new Vector3(i * 1.5f, 0.1f, 0f), out _)).ToArray();
            var loner = TestKit.Spawn(CharacterId.Caleane, new Vector3(2f, 0.1f, 2f), out _);
            var camGo = TestKit.Empty("Camera_Test", Vector3.zero);
            camGo.AddComponent<Camera>();
            var rig = camGo.AddComponent<GroupCamera>();
            yield return TestKit.Wait(1f);
            Assert.AreEqual(0, rig.Stragglers.Count, "groupe réuni : personne d'éloigné");
            float together = rig.Zoom;
            loner.Teleport(new Vector3(45f, 0.1f, 30f), Quaternion.identity);
            yield return TestKit.Wait(4f);
            Assert.Contains(loner, rig.Stragglers, "le caméléon parti loin est signalé (flèche, manette)");
            Assert.LessOrEqual(rig.Zoom, GameplayTuning.CameraMaxZoom + 0.001f, "recul plafonné");
            Assert.Less(rig.Zoom, together + 0.5f, "un joueur isolé n'impose pas de dézoom au groupe");
            var cam = camGo.GetComponent<Camera>();
            foreach (var c in group)
            {
                var v = cam.WorldToViewportPoint(c.Feet);
                Assert.IsTrue(v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f, $"{c.DisplayName} reste à l'écran");
            }
            Assert.Greater(rig.FarFor(loner), 3f, "durée d'éloignement mesurée");
            loner.Teleport(new Vector3(3f, 0.1f, 1f), Quaternion.identity);
            yield return TestKit.Wait(1f);
            Assert.AreEqual(0, rig.Stragglers.Count, "de retour dans le groupe");
        }

        [UnityTest]
        public IEnumerator Caleo_pousse_un_camarade_volontairement()
        {
            TestKit.FlatGround();
            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.1f, 0f), out _);
            var calea = TestKit.Spawn(CharacterId.Calea, new Vector3(0f, 0.1f, 1.05f), out _);
            yield return TestKit.Wait(0.4f);
            caleo.FaceTowards(calea.Feet);
            bool pushed = false;
            GameEvents.AllyPushed += (a, b) => { if (a == calea && b == caleo) pushed = true; };
            var feedback = new GameObject("Retours").AddComponent<CoopFeedback>();
            TestKit.Created.Add(feedback.gameObject);
            Vector3 before = calea.Feet;
            Assert.IsTrue(caleo.Power.TryActivate(), "la Force de Caléo agit sur le camarade au contact");
            yield return TestKit.Wait(1f);
            Assert.IsTrue(pushed, "poussée signalée (retours, réplique)");
            Assert.Greater(Vector3.Distance(before, calea.Feet), 1.5f, "le camarade est poussé de plus de 1,5 m");
            Assert.AreEqual(CharacterState.Normal, calea.State, "il reprend la main aussitôt");
            Assert.IsTrue(PhoneFeedback.History.Any(h => h.who == CharacterId.Calea && h.msg.m.Contains("Caléo")), "message sur la manette du poussé");
        }

        [UnityTest]
        public IEnumerator La_langue_ramene_un_camarade_isole_sur_un_appui_precaire()
        {
            TestKit.Ground(new Vector3(0f, -0.5f, 0f), new Vector3(10f, 1f, 6f));
            var pad = TestKit.Ground(new Vector3(0f, -0.5f, 7f), new Vector3(2.4f, 1f, 2.4f));
            pad.AddComponent<UnsafeGround>();                                       // nénuphar piège, pierre qui s'enfonce…
            var rescuer = TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.1f, 2f), out _);
            var ally = TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.1f, 7f), out _);
            yield return TestKit.Wait(0.6f);
            Assert.IsFalse(ally.IsStranded, "simple passage sur un nénuphar : pas encore isolé (énigmes intactes)");
            yield return TestKit.Wait(GameplayTuning.StrandedDelay);
            Assert.IsTrue(ally.IsStranded && ally.NeedsRescue, "immobile sur un appui précaire : il a besoin d'aide");
            rescuer.FaceTowards(ally.Feet);
            bool rescued = false;
            GameEvents.CharacterRescued += (s, r) => { if (s == ally && r == rescuer) rescued = true; };
            Assert.IsTrue(rescuer.Tongue.FireAt(ally), "on peut accrocher le camarade à la langue");
            yield return TestKit.WaitUntil(() => rescued, 6f);
            Assert.IsTrue(rescued, "sauvetage réussi");
            Assert.Less(ally.Feet.z, 3.5f, "ramené sur la terre ferme, du côté du sauveteur");
            Assert.IsFalse(ally.IsStranded, "plus isolé");
        }

        [UnityTest]
        public IEnumerator Les_retours_arrivent_sur_la_manette_du_joueur_concerne()
        {
            TestKit.FlatGround();
            var feedback = new GameObject("Retours").AddComponent<CoopFeedback>();
            TestKit.Created.Add(feedback.gameObject);
            var caleon = TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.1f, 0f), out _);
            TestKit.Spawn(CharacterId.Calea, new Vector3(1f, 0.1f, 0f), out _);
            yield return TestKit.Wait(0.4f);
            Assert.IsTrue(caleon.Power.TryActivate(), "bouclier activé");
            yield return null;
            Assert.IsTrue(PhoneFeedback.History.Any(h => h.who == CharacterId.Caleon && h.msg.m == "Bouclier activé !" && h.msg.v == (int)PhoneFeedback.Strength.Medium),
                          "message et vibration moyenne sur la manette de Caléon");
            Assert.IsFalse(PhoneFeedback.History.Any(h => h.who == CharacterId.Calea && h.msg.m == "Bouclier activé !"), "seulement sur la manette concernée");
            int count = PhoneFeedback.History.Count;
            caleon.Power.ResetCooldown();
            Assert.IsTrue(caleon.Power.TryActivate());
            yield return null;
            Assert.IsFalse(PhoneFeedback.History.Skip(count).Any(h => h.msg.m == "Bouclier activé !"), "même message : pas de répétition immédiate");
        }

        [Test]
        public void Calea_s_adresse_aux_freres_par_leur_prenom()
        {
            Assert.AreEqual("Caléo, utilise ta Force sur le cristal !", CaleaGuide.Address(null, "Caléo : utilise ta Force sur le cristal !"));
            Assert.AreEqual("Repère le danger avec ton pouvoir.", CaleaGuide.Address(null, "Caléa : repère le danger avec ton pouvoir.", CharacterId.Calea),
                            "Caléa ne se nomme pas elle-même");
            Assert.AreEqual("Révéler montre la pierre solide.", CaleaGuide.Address(null, "Révéler montre la pierre solide."));
        }

        [Test]
        public void Pas_de_repetition_ni_d_indication_deja_comprise()
        {
            Assert.IsTrue(CaleaGuide.Say("a", "Bleu, puis orange !", GuideKind.Hint));
            Assert.IsFalse(CaleaGuide.Say("a", "Bleu, puis orange !", GuideKind.Hint), "même indication, aussitôt : refusée");
            Assert.IsFalse(CaleaGuide.Say("b", "Bleu, puis orange !", GuideKind.Hint), "même phrase sous une autre clé : refusée");
            CaleaGuide.MarkUnderstood("saut:Caleo");
            Assert.IsFalse(CaleaGuide.Say("tuto-saut", "Saute avec le bouton Saut.", GuideKind.Tutorial, null, 30f, "saut:Caleo"),
                           "geste déjà fait : Caléa ne l'explique plus");
            Assert.AreEqual(1, CaleaGuide.Count, "une seule intervention prononcée");
        }

        [Test]
        public void Calea_avertit_des_dangers_et_Caleane_donne_les_pistes()
        {
            CaleaGuide.Say("t1", "Attention, pierre piège tout près !", GuideKind.Warning);
            Assert.AreEqual(CharacterId.Calea, CaleaGuide.History.Last().speaker, "danger : Caléa");
            CaleaGuide.ResetLevel();
            CaleaGuide.Say("t2", "Révéler montre les pierres qui tiennent.", GuideKind.Hint);
            Assert.AreEqual(CharacterId.Caleane, CaleaGuide.History.Last().speaker, "piste : Caléane");
            Assert.AreEqual(CharacterId.Caleane, CaleaGuide.SpeakerFor(GuideKind.Tutorial));
            Assert.AreEqual(CharacterId.Caleane, CaleaGuide.SpeakerFor(GuideKind.Reminder));
            Assert.AreEqual(CharacterId.Calea, CaleaGuide.SpeakerFor(GuideKind.Warning));
        }
    }
}
