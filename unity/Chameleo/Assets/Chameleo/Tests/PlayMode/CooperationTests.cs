using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Coopération (décembre 2026) : les caméléons se bousculent sans se traverser ni se faire tomber, une laisse douce garde le
    /// groupe dans une zone commune (sans bloquer le retour, les mécaniques ni les secours), la caméra garde tout le monde à l'écran.
    /// </summary>
    public class CooperationTests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [TearDown] public void TearDown() => TestKit.Teardown();

        static float Flat(Vector3 a, Vector3 b) => TestKit.Horizontal(a - b);

        static float MinGap(List<ChameleonCharacter> cs)
        {
            float m = float.MaxValue;
            for (int i = 0; i < cs.Count; i++)
                for (int j = i + 1; j < cs.Count; j++) m = Mathf.Min(m, Flat(cs[i].Feet, cs[j].Feet));
            return m;
        }

        [UnityTest]
        public IEnumerator Deux_cameleons_se_poussent_sans_se_traverser()
        {
            TestKit.FlatGround();
            var a = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.1f, 0f), out var ia);
            var b = TestKit.Spawn(CharacterId.Calea, new Vector3(0f, 0.1f, 1.5f), out _);
            yield return TestKit.Wait(0.4f);
            Vector3 start = b.Feet;
            float gap = float.MaxValue;
            ia.Move = Vector2.up;
            for (float t = 0f; t < 2.5f; t += Time.deltaTime) { gap = Mathf.Min(gap, Flat(a.Feet, b.Feet)); yield return null; }
            ia.Move = Vector2.zero;
            Assert.Greater(Flat(b.Feet, start), 1.2f, "Caléa est poussée devant Caléo");
            Assert.Greater(gap, 0.45f, "ils ne se traversent jamais");
            Assert.Greater(b.Feet.z, a.Feet.z, "Caléa reste devant");
        }

        /// <summary>
        /// Vigilance de Caléa : un serpent caché derrière un rocher (hors de sa vue) est pressenti, révélé à toute l'équipe avec une
        /// pastille « ! », annoncé une seule fois au milieu de l'écran ; repéré, il met bien plus longtemps à remarquer un caméléon.
        /// </summary>
        [UnityTest]
        public IEnumerator Vigilance_de_Calea_revele_un_serpent_cache_et_ralentit_son_reperage()
        {
            TestKit.FlatGround();
            var calea = TestKit.Spawn(CharacterId.Calea, new Vector3(0f, 0.1f, 0f), out var ic);
            var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rock.transform.position = new Vector3(0f, 1f, 3f);
            rock.transform.localScale = new Vector3(4f, 2f, 1f);
            var snake = new GameObject("Serpent_Cache").AddComponent<Level02.SnakeSentinel>();
            snake.hidden = true;
            snake.transform.position = new Vector3(0f, 0f, 6f);                  // dos tourné à Caléa, derrière le rocher
            yield return TestKit.Wait(0.3f);
            Assert.IsFalse(snake.IsVisible, "caché avant la Vigilance");
            Assert.IsTrue(calea.Power.Senses, "Caléa pressent le serpent caché (sa manette l'appelle)");

            int posted = NotificationCenter.PostedCount;
            yield return TestKit.Press(b => ic.Power = b);
            yield return null;
            Assert.IsTrue(snake.IsVisible && snake.IsAnticipated, "révélé à toute l'équipe, même derrière le rocher");
            Assert.IsTrue(WorldBubble.HasAlert(snake.transform), "pastille « ! » au-dessus du serpent");
            Assert.AreEqual(posted + 1, NotificationCenter.PostedCount, "un seul message pour l'équipe");
            StringAssert.Contains("a repéré : serpent caché", NotificationCenter.LastText);

            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.1f, 9f), out _);   // droit devant le serpent
            float t = 0f;
            while (snake.Detections == 0 && t < 3f) { t += Time.deltaTime; yield return null; }
            Debug.Log($"VIGILANCE serpent repéré par Caléa : remarque Caléo en {t:0.00} s (sans Vigilance : {snake.detectTime:0.00} s)");
            Assert.Greater(t, snake.detectTime * 2f, "prévenue par Caléa, l'équipe a le temps de réagir");
            Object.Destroy(caleo.gameObject);
        }

        [UnityTest]
        public IEnumerator Quatre_cameleons_se_regroupent_se_bousculent_puis_se_separent()
        {
            TestKit.FlatGround();
            var spots = new[] { new Vector3(-3f, 0.1f, -3f), new Vector3(3f, 0.1f, -3f), new Vector3(-3f, 0.1f, 3f), new Vector3(3f, 0.1f, 3f) };
            var ids = new[] { CharacterId.Caleo, CharacterId.Calea, CharacterId.Caleon, CharacterId.Caleane };
            var cs = new List<ChameleonCharacter>();
            var inputs = new List<ProgrammableInputSource>();
            for (int i = 0; i < 4; i++) { cs.Add(TestKit.Spawn(ids[i], spots[i], out var inp)); inputs.Add(inp); }
            yield return TestKit.Wait(0.4f);
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                for (int i = 0; i < 4; i++) inputs[i].Move = CharacterMotor.WorldToInput(-cs[i].Feet);   // tous vers le centre
                yield return null;
            }
            Assert.Greater(MinGap(cs), 0.4f, "serrés au centre, ils ne se traversent pas");
            foreach (var inp in inputs) inp.Move = Vector2.zero;
            yield return TestKit.Wait(1.5f);
            Assert.Greater(MinGap(cs), 0.55f, "à l'arrêt, ils se séparent naturellement");
            foreach (var c in cs) Assert.IsTrue(c.Motor.IsGrounded && c.State == CharacterState.Normal, $"{c.name} n'est ni bloqué ni renversé");
        }

        [UnityTest]
        public IEnumerator Un_contact_ne_pousse_jamais_dans_le_vide()
        {
            TestKit.Ground(new Vector3(0f, -0.5f, 0f), new Vector3(6f, 1f, 6f));           // plateforme de 6 m entourée de vide
            var a = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.1f, 0f), out var ia);
            var b = TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.1f, 2.2f), out _);
            yield return TestKit.Wait(0.4f);
            ia.Move = Vector2.up;
            yield return TestKit.Wait(4f);
            ia.Move = Vector2.zero;
            yield return TestKit.Wait(0.5f);
            Assert.Greater(b.Feet.y, -0.3f, "Caléon reste sur la plateforme");
            Assert.Less(b.Feet.z, 3f, "il n'a pas été poussé par-dessus le bord");
            Assert.Greater(a.Feet.y, -0.3f, "Caléo non plus ne tombe pas");
        }

        [UnityTest]
        public IEnumerator Face_a_face_ils_s_ecartent_et_se_croisent()
        {
            TestKit.FlatGround();
            var a = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.1f, -3f), out var ia);
            var b = TestKit.Spawn(CharacterId.Caleane, new Vector3(0.05f, 0.1f, 3f), out var ib);
            yield return TestKit.Wait(0.4f);
            ia.Move = Vector2.up;
            ib.Move = Vector2.down;
            yield return TestKit.Wait(4f);
            Assert.Greater(a.Feet.z, 2f, "Caléo est passé de l'autre côté");
            Assert.Less(b.Feet.z, -2f, "Caléane aussi : personne ne reste coincé");
        }

        [UnityTest]
        public IEnumerator Un_joueur_ne_peut_pas_partir_tres_loin_devant()
        {
            TestKit.FlatGround(120f);
            var runner = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.1f, 0f), out var ir);
            var others = new List<ChameleonCharacter>
            {
                TestKit.Spawn(CharacterId.Calea, new Vector3(-1.5f, 0.1f, -1f), out _),
                TestKit.Spawn(CharacterId.Caleon, new Vector3(1.5f, 0.1f, -1f), out _),
                TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.1f, -2.5f), out _),
            };
            yield return TestKit.Wait(0.4f);
            ir.Move = Vector2.up;
            yield return TestKit.Wait(10f);
            Vector3 mid = (others[0].Feet + others[1].Feet + others[2].Feet) / 3f;
            float d = Flat(runner.Feet, mid);
            Assert.Less(d, CoopGroup.Spread * 1.45f, $"retenu près du groupe ({d:F1} m)");
            Assert.Greater(d, CoopGroup.Spread * 0.6f, "mais libre d'explorer devant");
            ir.Move = Vector2.down;
            yield return TestKit.Wait(1f);
            Assert.Greater(runner.Motor.HorizontalVelocity.magnitude, 2f, "revenir vers le groupe n'est jamais freiné");
        }

        [UnityTest]
        public IEnumerator Le_groupe_n_est_pas_bloque_par_un_retardataire_qui_peut_le_rejoindre()
        {
            TestKit.FlatGround(160f);
            var late = TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.1f, 0f), out var il);
            var group = new List<(ChameleonCharacter c, ProgrammableInputSource i)>();
            foreach (var (id, x) in new[] { (CharacterId.Caleo, -1.5f), (CharacterId.Calea, 0f), (CharacterId.Caleon, 1.5f) })
            {
                var c = TestKit.Spawn(id, new Vector3(x, 0.1f, 2f), out var inp);
                group.Add((c, inp));
            }
            yield return TestKit.Wait(0.4f);
            foreach (var g in group) g.i.Move = Vector2.up;
            yield return TestKit.Wait(9f);
            foreach (var g in group) Assert.Greater(g.c.Feet.z, 20f, $"{g.c.name} avance avec le groupe malgré le retardataire");
            foreach (var g in group) g.i.Move = Vector2.zero;
            il.Move = Vector2.up;
            yield return TestKit.Wait(1f);
            Assert.Greater(late.Motor.HorizontalVelocity.magnitude, 2f, "le retardataire rejoint les autres sans frein");
        }

        [UnityTest]
        public IEnumerator Aller_secourir_un_ami_dans_l_eau_n_est_jamais_freine()
        {
            TestKit.FlatGround(160f);
            var helper = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.1f, 0f), out var ih);
            TestKit.Spawn(CharacterId.Calea, new Vector3(-1.5f, 0.1f, 0f), out _);
            TestKit.Spawn(CharacterId.Caleon, new Vector3(1.5f, 0.1f, 0f), out _);
            var friend = TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.1f, 18f), out _);
            yield return TestKit.Wait(0.4f);
            friend.ForceState(CharacterState.InWater, this);
            ih.Move = Vector2.up;
            yield return TestKit.Wait(8f);
            Assert.Less(Flat(helper.Feet, friend.Feet), 4f, "Caléo rejoint Caléane malgré la distance au groupe");
            friend.ReleaseState(this);
        }

        [UnityTest]
        public IEnumerator Pendant_une_mecanique_la_laisse_ne_s_applique_pas()
        {
            TestKit.FlatGround(120f);
            var a = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.1f, 30f), out _);
            TestKit.Spawn(CharacterId.Calea, new Vector3(0f, 0.1f, 0f), out _);
            TestKit.Spawn(CharacterId.Caleon, new Vector3(1.5f, 0.1f, 0f), out _);
            yield return TestKit.Wait(0.4f);
            Vector3 wish = Vector3.forward * 4f;
            Assert.Less(CoopGroup.Limit(a, wish).magnitude, 0.5f, "au sol, loin devant : l'éloignement est freiné");
            foreach (var s in new[] { CharacterState.Swinging, CharacterState.Ziplining, CharacterState.BeingPulled })
            {
                a.ForceState(s, this);
                Assert.AreEqual(wish, CoopGroup.Limit(a, wish), $"{s} : rien n'est freiné (langue, tyrolienne, catapulte)");
                a.ReleaseState(this);
            }
        }

        [UnityTest]
        public IEnumerator La_camera_garde_les_quatre_cameleons_a_l_ecran()
        {
            TestKit.FlatGround(120f);
            var camGo = TestKit.Empty("Camera_Test", Vector3.zero);
            camGo.AddComponent<Camera>();
            var rig = camGo.AddComponent<GroupCamera>();
            var ids = new[] { CharacterId.Caleo, CharacterId.Calea, CharacterId.Caleon, CharacterId.Caleane };
            var spots = new[] { new Vector3(-9.5f, 0.1f, -3f), new Vector3(9.5f, 0.1f, -3f), new Vector3(-9f, 0.1f, 4f), new Vector3(9f, 0.1f, 4f) };
            var cs = new List<ChameleonCharacter>();
            for (int i = 0; i < 4; i++) cs.Add(TestKit.Spawn(ids[i], spots[i], out _));
            yield return TestKit.Wait(3f);
            var cam = camGo.GetComponent<Camera>();
            foreach (var c in cs)
            {
                var v = cam.WorldToViewportPoint(c.Center);
                Assert.IsTrue(v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f, $"{c.name} est à l'écran ({v})");
            }
            Assert.Greater(rig.Zoom, 1.05f, "la caméra a reculé pour tout cadrer");
            Assert.AreEqual(0, rig.Stragglers.Count, "personne n'est laissé hors du cadre");
        }
    }
}
