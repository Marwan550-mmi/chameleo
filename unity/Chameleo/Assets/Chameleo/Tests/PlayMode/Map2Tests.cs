using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Chameleo.Level02;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Base commune : valeurs officielles de déplacement, de saut, de langue et de camouflage.</summary>
    public class BaseCommuneTests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [TearDown] public void TearDown() => TestKit.Teardown();

        [UnityTest]
        public IEnumerator Marche_a_4_metres_par_seconde()
        {
            TestKit.FlatGround();
            var c = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.05f, -20f), out var input);
            yield return TestKit.Wait(0.3f);
            input.Move = Vector2.up;
            yield return TestKit.Wait(0.8f);
            Vector3 p0 = c.Feet;
            float t0 = Time.time;
            yield return TestKit.Wait(1.5f);
            float speed = TestKit.Horizontal(c.Feet - p0) / (Time.time - t0);
            Assert.That(speed, Is.EqualTo(4f).Within(0.15f), "vitesse de marche");
        }

        [UnityTest]
        public IEnumerator Saut_monte_a_1_5_metre()
        {
            TestKit.FlatGround();
            var c = TestKit.Spawn(CharacterId.Calea, new Vector3(0f, 0.05f, 0f), out var input);
            yield return TestKit.Wait(0.4f);
            float y0 = c.Feet.y, max = y0;
            input.Jump = true;
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                if (t > 0.05f) input.Jump = false;
                max = Mathf.Max(max, c.Feet.y);
                yield return null;
            }
            Assert.That(max - y0, Is.EqualTo(1.5f).Within(0.08f), "hauteur de saut");
        }

        [UnityTest]
        public IEnumerator Saut_en_course_parcourt_3_metres()
        {
            TestKit.FlatGround();
            var c = TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.05f, -25f), out var input);
            yield return TestKit.Wait(0.3f);
            input.Move = Vector2.up;
            yield return TestKit.Wait(1.0f);
            input.Jump = true;
            yield return TestKit.WaitUntil(() => !c.Motor.IsGrounded, 0.5f);
            Vector3 takeoff = c.Feet;
            input.Jump = false;
            yield return TestKit.Wait(0.2f);
            yield return TestKit.WaitUntil(() => c.Motor.IsGrounded, 2f);
            float length = TestKit.Horizontal(c.Feet - takeoff);
            Assert.That(length, Is.EqualTo(3f).Within(0.2f), "longueur de saut à 4 m/s");
        }

        [UnityTest]
        public IEnumerator Langue_atteint_6_metres_et_pas_plus()
        {
            TestKit.FlatGround();
            var c = TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.05f, 0f), out _);
            yield return TestKit.Wait(0.3f);
            Vector3 mouth = c.Mouth;
            var far = TestKit.Empty("Accroche_Loin", mouth + Vector3.forward * 6.4f).AddComponent<TongueAnchor>();
            far.kind = TongueTargetKind.Grapple;
            var near = TestKit.Empty("Accroche_Proche", mouth + Vector3.forward * 5.9f + Vector3.right * 0.5f).AddComponent<TongueAnchor>();
            near.kind = TongueTargetKind.Grapple;
            near.landingPoint = TestKit.Empty("Arrivee", new Vector3(0.5f, 0f, 5.5f)).transform;
            Assert.IsFalse(c.Tongue.FireAt(far), "6,4 m : hors de portée");
            Assert.IsTrue(c.Tongue.FireAt(near), "5,9 m : à portée");
            yield return TestKit.WaitUntil(() => c.Feet.z > 5f && c.State == CharacterState.Normal, 3f);
            Assert.That(c.Feet.z, Is.GreaterThan(5f), "traction jusqu'à l'accroche");
        }

        [UnityTest]
        public IEnumerator Camouflage_tant_que_le_bouton_est_maintenu()
        {
            TestKit.FlatGround();
            var c = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.05f, -20f), out var input);
            yield return TestKit.Wait(0.3f);
            input.Camouflage = true;
            yield return TestKit.Wait(0.4f);
            Assert.IsTrue(c.IsCamouflaged, "camouflé pendant le maintien");
            input.Move = Vector2.up;
            yield return TestKit.Wait(0.8f);
            Vector3 p0 = c.Feet;
            yield return TestKit.Wait(1f);
            Assert.That(TestKit.Horizontal(c.Feet - p0), Is.EqualTo(4f * 0.6f).Within(0.2f), "vitesse camouflée");
            input.Camouflage = false;
            yield return TestKit.Wait(0.3f);
            Assert.IsFalse(c.IsCamouflaged, "visible au relâchement");
        }
    }

    /// <summary>Les quatre pouvoirs : portées, durées, recharges et effets.</summary>
    public class PouvoirsTests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [TearDown] public void TearDown() => TestKit.Teardown();

        [UnityTest]
        public IEnumerator Force_de_Caleo_pousse_le_rondin_que_les_autres_ne_peuvent_pas_bouger()
        {
            TestKit.FlatGround();
            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.05f, 0f), out var input);
            var calea = TestKit.Spawn(CharacterId.Calea, new Vector3(3f, 0.05f, 0f), out _);
            var logGo = TestKit.Empty("Rondin", new Vector3(0f, 0.85f, 1.55f));
            var cap = logGo.AddComponent<CapsuleCollider>();
            cap.direction = 0; cap.radius = 0.85f; cap.height = 3.4f;
            var log = logGo.AddComponent<PushableLog>();
            log.mainCollider = cap;
            log.pushDirection = Vector3.forward;
            log.pushDistance = 3f;
            yield return TestKit.Wait(0.3f);
            Assert.IsFalse(log.ApplyForce(calea, Vector3.forward), "Caléa ne peut pas pousser");
            Assert.IsFalse(log.IsMoving);
            yield return TestKit.Press(b => input.Power = b);
            Assert.IsTrue(log.IsMoving || log.IsCleared, "Caléo pousse au contact");
            Assert.That(caleo.Power.CooldownRemaining, Is.EqualTo(3f).Within(0.1f), "recharge 3 s");
            yield return TestKit.WaitUntil(() => log.IsCleared, 3f);
            Assert.That(logGo.transform.position.z, Is.EqualTo(4.55f).Within(0.05f), "déplacé de 3 m");
        }

        /// <summary>Portée choisie par Radouan le 31/12/2026 : 9 m, 6 s. La fiche du jeu et les valeurs officielles disent la même chose.</summary>
        [UnityTest]
        public IEnumerator Anticipation_de_Calea_signale_les_dangers_a_9_metres_pendant_6_secondes()
        {
            var sheet = Resources.Load<CharacterRoster>(CharacterRoster.ResourcePath).Get(CharacterId.Calea).power;
            var official = CharacterRoster.CreateDefault().Get(CharacterId.Calea).power;
            Assert.AreEqual(9f, sheet.range, "portée dans la fiche du jeu");
            Assert.AreEqual(sheet.range, official.range, "même portée dans les valeurs officielles");
            Assert.AreEqual(6f, sheet.duration, "durée dans la fiche du jeu");
            Assert.AreEqual(sheet.duration, official.duration, "même durée dans les valeurs officielles");

            TestKit.FlatGround();
            var calea = TestKit.Spawn(CharacterId.Calea, new Vector3(0f, 0.05f, 0f), out var input);
            yield return TestKit.Wait(0.3f);
            DangerMarker At(float distance, Vector3 way)
            {
                var d = TestKit.Empty("Danger_" + distance, calea.Center + way * distance).AddComponent<DangerMarker>();
                d.transform.position += calea.Center + way * distance - d.DangerPosition;      // distance comptée jusqu'au point du danger
                return d;
            }
            var near = At(8.9f, Vector3.forward);
            var far = At(9.1f, Vector3.right);
            yield return TestKit.Press(b => input.Power = b);
            Assert.That(near.AnticipatedUntil, Is.GreaterThan(Time.time), "danger à 8,9 m signalé");
            Assert.That(far.AnticipatedUntil, Is.LessThan(Time.time), "danger à 9,1 m ignoré");
            Assert.IsTrue(WorldBubble.HasAlert(near.transform), "bulle « ! »");
            Assert.That(calea.Power.CooldownRemaining, Is.EqualTo(10f).Within(0.5f), "recharge de 10 s");      // le compte a déjà couru une image ou deux
            yield return TestKit.Wait(5.5f);
            Assert.IsTrue(calea.Power.IsActive, "encore actif après 5,5 s");
            yield return TestKit.Wait(0.7f);
            Assert.IsFalse(calea.Power.IsActive, "durée 6 s");
        }

        /// <summary>Règle de la refonte (décembre 2026) : dôme collectif de 3,2 m, 4 coups au total, 6 s, recharge 14 s.</summary>
        [UnityTest]
        public IEnumerator Bouclier_collectif_de_Caleon_protege_l_equipe_sous_le_dome_et_encaisse_quatre_coups()
        {
            TestKit.FlatGround();
            var caleon = TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.05f, 0f), out var input);
            var close = TestKit.Spawn(CharacterId.Caleo, new Vector3(1.5f, 0.05f, 0f), out _);
            var edge = TestKit.Spawn(CharacterId.Caleane, new Vector3(-2.6f, 0.05f, 0f), out _);
            var away = TestKit.Spawn(CharacterId.Calea, new Vector3(0f, 0.05f, 4.5f), out _);
            yield return TestKit.Wait(0.3f);
            yield return TestKit.Press(b => input.Power = b);
            Assert.IsTrue(caleon.IsShielded && close.IsShielded && edge.IsShielded, "toute l'équipe sous le dôme est protégée");
            Assert.IsFalse(away.IsShielded, "à 4,5 m : hors du dôme");
            Assert.AreEqual(3, ((ShieldPower)caleon.Power).ProtectedCount);

            away.Teleport(new Vector3(0f, 0.05f, 2f), Quaternion.identity);       // il rejoint le dôme : il est couvert
            yield return TestKit.Wait(0.15f);
            Assert.IsTrue(away.IsShielded, "qui entre sous le dôme est protégé");
            edge.Teleport(new Vector3(-6f, 0.05f, 0f), Quaternion.identity);      // elle en sort : elle ne l'est plus
            yield return TestKit.Wait(0.15f);
            Assert.IsFalse(edge.IsShielded, "qui sort du dôme n'est plus protégé");

            var hit = new HitInfo { origin = close.Feet + Vector3.forward, source = "test", knockback = 0f };
            for (int i = 0; i < 3; i++) Assert.IsFalse(close.ReceiveHit(hit), $"coup {i + 1} absorbé");
            Assert.IsTrue(caleon.IsShielded && away.IsShielded, "après 3 coups, le dôme tient encore");
            Assert.IsFalse(away.ReceiveHit(hit), "quatrième coup absorbé");
            Assert.IsFalse(caleon.IsShielded || close.IsShielded || away.IsShielded, "le dôme cède au quatrième coup");
            Assert.IsTrue(close.ReceiveHit(hit), "cinquième coup reçu");
            Assert.That(caleon.Power.CooldownRemaining, Is.EqualTo(14f).Within(0.6f));
            yield return TestKit.Press(b => input.Power = b);
            Assert.AreEqual(1, caleon.Power.UseCount, "pas de relance pendant la recharge");
        }

        [UnityTest]
        public IEnumerator Bouclier_expire_apres_6_secondes()
        {
            TestKit.FlatGround();
            var caleon = TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.05f, 0f), out var input);
            yield return TestKit.Wait(0.3f);
            yield return TestKit.Press(b => input.Power = b);
            Assert.IsTrue(caleon.IsShielded);
            Assert.AreEqual(1, ShieldPool.LiveCount, "un dôme actif");
            yield return TestKit.Wait(5.5f);
            Assert.IsTrue(caleon.IsShielded, "toujours là à 5,5 s");
            yield return TestKit.Wait(0.8f);
            Assert.IsFalse(caleon.IsShielded, "durée maximale 6 s");
            Assert.AreEqual(0, ShieldPool.LiveCount, "dôme retiré");
        }

        [UnityTest]
        public IEnumerator Revelation_de_Caleane_fait_briller_l_indice_le_plus_proche_a_10_metres()
        {
            TestKit.FlatGround();
            var caleane = TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.05f, 0f), out var input);
            var h9 = TestKit.Empty("Indice_9m", new Vector3(0f, 0.5f, 9f)).AddComponent<RevealHint>();
            var h6 = TestKit.Empty("Indice_6m", new Vector3(0f, 0.5f, -6f)).AddComponent<RevealHint>();
            var h11 = TestKit.Empty("Indice_11m", new Vector3(11f, 0.5f, 0f)).AddComponent<RevealHint>();
            yield return TestKit.Wait(0.3f);
            yield return TestKit.Press(b => input.Power = b);
            Assert.IsTrue(h6.IsRevealed, "le plus proche brille");
            Assert.IsFalse(h9.IsRevealed || h11.IsRevealed, "un seul indice à la fois");
            Assert.That(caleane.Power.CooldownRemaining, Is.EqualTo(12f).Within(0.1f));
            yield return TestKit.Wait(3.1f);
            Assert.IsFalse(h6.IsRevealed, "durée 3 s");
        }
    }

    /// <summary>Mécaniques de la map 2 testées une par une sur un terrain d'essai.</summary>
    public class MecaniquesMap2Tests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [TearDown] public void TearDown() { ChameleonCharacter.CheckpointProvider = null; TestKit.Teardown(); }

        static LilyPadTrap Channel(float flow)
        {
            TestKit.Ground(new Vector3(0f, -0.5f, -4f), new Vector3(40f, 1f, 8f));
            TestKit.Ground(new Vector3(0f, -1.35f, 2.5f), new Vector3(40f, 1f, 5f));
            TestKit.Ground(new Vector3(0f, -0.5f, 9f), new Vector3(40f, 1f, 8f));
            var w = TestKit.Empty("Courant", new Vector3(0f, -0.9f, 2.5f)).AddComponent<WaterVolume>();
            w.size = new Vector3(40f, 2f, 5f);
            w.surfaceY = -0.45f;
            w.flow = new Vector3(flow, 0f, 0f);
            w.bankMargin = 0.9f;
            var pad = TestKit.Empty("Nenuphar", new Vector3(0f, -0.38f, 2.5f));
            pad.layer = Layers.Gameplay;
            var col = pad.AddComponent<BoxCollider>();
            col.size = new Vector3(2f, 0.14f, 2f);
            pad.AddComponent<UnsafeGround>();
            var trap = pad.AddComponent<LilyPadTrap>();
            trap.padCollider = col;
            return trap;
        }

        [UnityTest]
        public IEnumerator Nenuphar_noircit_le_courant_emporte_et_la_langue_sauve()
        {
            var trap = Channel(1.6f);
            var victim = TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.4f, 2.5f), out var vInput);
            var rescuer = TestKit.Spawn(CharacterId.Caleo, new Vector3(4f, 0.05f, -0.6f), out _);
            ChameleonCharacter saved = null;
            GameEvents.CharacterRescued += (s, r) => saved = s;
            yield return TestKit.WaitUntil(() => trap.IsBlack, 1.5f);
            Assert.IsTrue(trap.IsBlack, $"le nénuphar devient noir au contact (pieds {victim.Feet}, sol {victim.Motor.IsGrounded}, " +
                                        $"collider {(victim.Motor.GroundCollider ? victim.Motor.GroundCollider.name : "aucun")}, état {victim.State})");
            yield return TestKit.WaitUntil(() => victim.State == CharacterState.InWater, 2f);
            Assert.AreEqual(CharacterState.InWater, victim.State, "il tombe dans l'eau");
            float x0 = victim.Feet.x;
            vInput.Move = Vector2.down;                     // essaie de regagner la berge seul
            yield return TestKit.Wait(2f);
            Assert.AreEqual(CharacterState.InWater, victim.State, "il ne peut pas revenir seul");
            Assert.That(victim.Feet.x - x0, Is.GreaterThan(2.5f), "le courant l'emporte progressivement");
            Assert.IsFalse(victim.IsRespawning, "pas éliminé immédiatement");
            vInput.Move = Vector2.zero;
            rescuer.FaceTowards(victim.Center);
            Assert.IsTrue(rescuer.Tongue.FireAt(victim), "visée du frère emporté");
            yield return TestKit.WaitUntil(() => saved == victim, 4f);
            Assert.AreEqual(victim, saved, "sauvetage à la langue");
            Assert.AreEqual(CharacterState.Normal, victim.State);
            Assert.That(victim.Feet.z, Is.LessThan(0.1f), "ramené sur la berge");
        }

        /// <summary>Plaqué au bout du courant, hors de portée des autres : il revient en 3 s, pas en 30 ; tant qu'il dérive, rien ne presse.</summary>
        [UnityTest]
        public IEnumerator Au_bout_du_courant_il_revient_vite_sur_la_berge()
        {
            Channel(1.6f);
            var victim = TestKit.Spawn(CharacterId.Caleane, new Vector3(16f, 0.05f, -1f), out _);
            ChameleonCharacter.CheckpointProvider = _ => new Pose(new Vector3(16f, 0.05f, -1f), Quaternion.identity);
            yield return TestKit.Wait(0.3f);
            victim.Teleport(new Vector3(13f, -0.7f, 2.5f), Quaternion.identity);
            yield return TestKit.WaitUntil(() => victim.State == CharacterState.InWater, 2f);
            Assert.AreEqual(CharacterState.InWater, victim.State, "il tombe dans l'eau");
            yield return TestKit.Wait(3.5f);
            Assert.AreEqual(CharacterState.InWater, victim.State, "il dérive encore : ses amis ont le temps de l'attraper");
            float from = Time.time;
            yield return TestKit.WaitUntil(() => victim.State == CharacterState.Normal && !victim.IsRespawning, 8f);
            Assert.AreEqual(CharacterState.Normal, victim.State, "de retour");
            Assert.Less(Time.time - from, 6f, "sans attendre 30 s");
            Assert.Greater(victim.Feet.y, -0.2f, "sur la berge, pas dans l'eau");
        }

        [UnityTest]
        public IEnumerator Serpent_repere_un_cameleon_visible_mais_pas_un_cameleon_camoufle()
        {
            TestKit.FlatGround();
            var snake = MakeSnake(new Vector3(0f, 0f, 5f));
            var hider = TestKit.Spawn(CharacterId.Calea, new Vector3(-0.5f, 0.05f, 1.5f), out var hInput);
            hInput.Camouflage = true;
            yield return TestKit.Wait(2f);
            Assert.AreEqual(0, snake.Detections, "camouflé : pas repéré");
            TestKit.Spawn(CharacterId.Caleo, new Vector3(0.5f, 0.05f, 1.5f), out _);
            yield return TestKit.WaitUntil(() => snake.Detections > 0, 2f);
            Assert.That(snake.Detections, Is.GreaterThan(0), "visible : repéré");
            Assert.IsTrue(hider.IsCamouflaged);
        }

        [UnityTest]
        public IEnumerator Anticipation_revele_le_serpent_cache()
        {
            TestKit.FlatGround();
            var snake = MakeSnake(new Vector3(0f, 0f, 6f));
            snake.hidden = true;
            snake.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            TestKit.Spawn(CharacterId.Calea, new Vector3(0f, 0.05f, 0f), out var input);
            yield return TestKit.Wait(0.3f);
            Assert.IsFalse(snake.IsVisible, $"caché au départ (hidden {snake.hidden}, alerte {snake.IsAlert}, détections {snake.Detections})");
            yield return TestKit.Press(b => input.Power = b);
            Assert.IsTrue(snake.IsVisible, "révélé par Caléa");
        }

        static SnakeSentinel MakeSnake(Vector3 position)
        {
            var go = TestKit.Empty("Serpent", position);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var head = new GameObject("Tete").transform;
            head.SetParent(go.transform, false);
            var s = go.AddComponent<SnakeSentinel>();
            s.head = head;
            s.sweepAngle = 0f;
            return s;
        }

        [UnityTest]
        public IEnumerator Plaque_de_Caleon_anneau_et_tyrolienne_un_par_un()
        {
            TestKit.Ground(new Vector3(-3f, -0.5f, 0f), new Vector3(6f, 1f, 6f));
            TestKit.Ground(new Vector3(7f, -0.5f, 0f), new Vector3(6f, 1f, 6f));
            var plate = TestKit.Empty("Plaque", new Vector3(-1f, 0f, 0f)).AddComponent<PressurePlate>();
            plate.requireSpecific = true;
            plate.requiredCharacter = CharacterId.Caleon;
            var ring = TestKit.Empty("Anneau", new Vector3(4.6f, 1.4f, 0f)).transform;
            var station = TestKit.Empty("Tyrolienne", Vector3.zero).AddComponent<ZiplineStation>();
            station.plate = plate;
            station.ring = ring;
            station.arrival = TestKit.Empty("Arrivee", new Vector3(6f, 0.05f, 0f)).transform;
            var calea = TestKit.Spawn(CharacterId.Calea, new Vector3(-1f, 0.05f, 0f), out var caleaInput);
            yield return TestKit.Wait(0.4f);
            Assert.IsFalse(plate.IsPressed, "la plaque ne réagit pas à Caléa");
            calea.Teleport(new Vector3(-3.5f, 0.05f, 0f), Quaternion.identity);
            var caleon = TestKit.Spawn(CharacterId.Caleon, new Vector3(-1f, 0.05f, 0f), out var caleonInput);
            yield return TestKit.Wait(0.3f);
            Assert.IsTrue(plate.IsPressed, "Caléon active la plaque");
            Assert.IsTrue(station.RingActive, "l'anneau s'allume");
            caleon.FaceTowards(ring.position);
            Assert.IsTrue(caleon.Tongue.FireAt(station), "langue vers l'anneau");
            yield return TestKit.WaitUntil(() => station.LineReady, 2f);
            Assert.IsTrue(station.LineReady, "la langue forme la tyrolienne");
            calea.Teleport(station.BoardPoint, Quaternion.identity);
            yield return TestKit.Wait(0.3f);
            yield return TestKit.Press(b => caleaInput.Jump = b);
            yield return TestKit.WaitUntil(() => station.Rider == calea, 1f);
            Assert.AreEqual(calea, station.Rider, "Caléa s'accroche");
            Assert.IsFalse(station.RequestRelease(caleon.Tongue), "la tyrolienne ne disparaît pas pendant la traversée");
            yield return TestKit.WaitUntil(() => station.RidesCompleted == 1, 4f);
            Assert.That(calea.Feet.x, Is.GreaterThan(4.5f), "arrivée sécurisée");
            Assert.IsTrue(station.LineReady, "la ligne reste en place");
            yield return TestKit.Press(b => caleonInput.Tongue = b);
            yield return TestKit.WaitUntil(() => caleon.Feet.x > 4.5f && caleon.State == CharacterState.Normal, 4f);
            Assert.That(caleon.Feet.x, Is.GreaterThan(4.5f), "Caléon rejoint le groupe");
        }

        [UnityTest]
        public IEnumerator Poisson_cesse_de_sauter_au_dessus_d_un_rocher_occupe()
        {
            TestKit.Ground(new Vector3(-6f, -0.5f, 0f), new Vector3(4f, 1f, 4f));
            var rockGo = TestKit.Empty("Rocher", Vector3.zero);
            rockGo.layer = Layers.Gameplay;
            var col = rockGo.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, -0.3f, 0f);
            col.size = new Vector3(1.6f, 0.6f, 1.6f);
            var rock = rockGo.AddComponent<FishRock>();
            var fish = TestKit.Empty("Poisson", new Vector3(0f, -1f, 0f)).AddComponent<JumpingFish>();
            fish.rock = rock;
            fish.body = TestKit.Empty("Corps", Vector3.zero).transform;
            fish.waterY = -1f;
            fish.period = 2f;
            fish.jumpDuration = 0.8f;
            var c = TestKit.Spawn(CharacterId.Caleo, new Vector3(-6f, 0.05f, 0f), out _);
            yield return TestKit.Wait(2.5f);
            Assert.That(fish.Jumps, Is.GreaterThan(0), "le poisson saute au-dessus du rocher libre");
            c.Teleport(new Vector3(0f, 0.1f, 0f), Quaternion.identity);
            yield return TestKit.Wait(0.3f);
            int before = fish.Jumps;
            yield return TestKit.Wait(3f);
            Assert.IsTrue(fish.IsSuppressed, "rocher occupé");
            Assert.AreEqual(before, fish.Jumps, "aucun saut tant que le rocher est occupé");
            c.Teleport(new Vector3(-6f, 0.05f, 0f), Quaternion.identity);
            yield return TestKit.Wait(4.5f);
            Assert.That(fish.Jumps, Is.GreaterThan(before), "les sauts reprennent quand le rocher est libéré");
        }
    }

    /// <summary>La vraie scène de la map 2, jouée par quatre bots (configuration « 0 humain » la plus exigeante pour l'IA).</summary>
    public class Map2BotsTests
    {
        const string Scene = "Niveau02_ChutesEmeraude";

        [SetUp] public void SetUp() => TestKit.Setup();

        /// <summary>Décharge la map 2 (et la scène de la map 3) pour que les tests suivants partent d'une scène vide.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            TestKit.RestoreScreen();
            if (GameSession.Instance) UnityEngine.Object.Destroy(GameSession.Instance.gameObject);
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
            yield return TestKit.TvScreen();                                 // format du navigateur : le cadrage retient les caméléons comme en vrai
            SceneManager.LoadScene(Scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            Assert.IsNotNull(LevelDirector.Current, "scène chargée");
            Assert.AreEqual(4, ChameleonCharacter.All.Count, "quatre caméléons");
        }

        [UnityTest]
        public IEnumerator Scene_charge_quatre_cameleons_avec_les_modeles_GLB()
        {
            yield return LoadLevel();
            yield return TestKit.Wait(0.5f);
            var roster = CharacterRoster.Load();
            Assert.IsNotNull(roster.Get(CharacterId.Caleo).modelPrefab, "Caléo : modèle GLB converti");
            Assert.IsNotNull(roster.Get(CharacterId.Caleon).modelPrefab, "Caléon : modèle GLB converti");
            Assert.IsNotNull(roster.Get(CharacterId.Caleane).modelPrefab, "Caléane : modèle GLB converti");
            Assert.IsNotNull(roster.Get(CharacterId.Calea).modelPrefab, "Caléa : modèle de l'export de l'équipe");
            foreach (var c in ChameleonCharacter.All)
                Assert.IsTrue(c.Visual.HasClips && !c.Visual.IsPlaceholder, $"{c.DisplayName} : modèle animé (export de l'équipe)");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<HUD>(), "interface en jeu");
            Assert.AreEqual(8, LevelDirector.Current.zones.Length, "sept paliers et la finale");
            foreach (var c in ChameleonCharacter.All)
                Assert.IsTrue(c.Motor.IsGrounded, $"{c.DisplayName} posé au sol au départ ({c.Feet})");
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
            Debug.Log($"PALIER {zone.index} ({zone.title}) : {(zone.IsComplete ? "réussi" : "ÉCHEC")} en {Time.time - start:0} s de jeu — chutes {dir.Falls}, sauvetages {dir.Rescues} — {status}");
            Assert.IsTrue(zone.IsComplete, $"palier {zone.index} « {zone.title} » non terminé par les bots. État : {status}");
        }

        /// <summary>Camouflé en marche, les pas suivent le sol pour les quatre caméléons (Caléon et Caléane glissaient).</summary>
        [UnityTest]
        public IEnumerator Camoufles_en_marche_leurs_pieds_ne_glissent_pas()
        {
            yield return LoadLevel();
            var inputs = ChameleonCharacter.All.ToDictionary(c => c, c => new ProgrammableInputSource(ControllerKind.Gamepad));
            foreach (var kv in inputs) { kv.Key.SetHumanInput(kv.Value); kv.Value.Camouflage = true; }
            yield return TestKit.Wait(0.6f);
            var worst = inputs.Keys.ToDictionary(c => c, c => 0f);
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                foreach (var kv in inputs) kv.Value.Move = t < 0.8f ? Vector2.right : Vector2.left;
                yield return null;
                foreach (var c in inputs.Keys)
                {
                    float speed = c.Motor.HorizontalVelocity.magnitude;
                    if (c.Visual.CurrentClip != "Hide" || speed < 1.5f || t < 0.3f) continue;
                    worst[c] = Mathf.Max(worst[c], speed / (c.Definition.sneakClipSpeed * c.Visual.CurrentClipSpeed));
                }
            }
            Debug.Log("M2_PIEDS " + string.Join(", ", worst.Select(kv => $"{kv.Key.Id} {kv.Value:0.00}")));
            foreach (var kv in worst) Assert.That(kv.Value, Is.InRange(0.8f, 1.2f), $"{kv.Key.Id} : vitesse au sol / vitesse des pas");
        }

        /// <summary>Joueuse Caléane seule : inactive, le pont finit par se montrer et les bots avancent ; active, il attend son prisme.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Palier1_Caleane_inactive_ne_bloque_pas_l_equipe([Values(false, true)] bool plays)
        {
            yield return LoadLevel();
            var input = new ProgrammableInputSource(ControllerKind.Gamepad);
            ChameleonCharacter.Find(CharacterId.Caleane).SetHumanInput(input);
            LevelDirector.Current.JumpToZone(0, true);
            var zone = (Palier1Nenuphars)LevelDirector.Current.zones[0];
            Time.timeScale = 3f;
            float start = Time.time, found = -1f;
            while (Time.time - start < 75f && !zone.sunken.Raised)
            {
                float t = Mathf.Repeat(Time.time - start, 6f);
                input.Move = !plays ? Vector2.zero : t < 0.3f ? Vector2.right * 0.3f : t < 0.6f ? Vector2.left * 0.3f : Vector2.zero;
                if (found < 0f && zone.sunken.Found) found = Time.time - start;
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"M2_CALEANE active {plays} : pont montré à {found:0} s, levé {zone.sunken.Raised} à {Time.time - start:0} s");
            Assert.AreEqual(!plays, zone.sunken.Raised, plays ? "le pont attend une joueuse active" : "le pont remonte sans elle");
        }

        /// <summary>La pastille d'un caméléon resté derrière (bas de l'image) ne recouvre pas les portraits de l'équipe.</summary>
        [UnityTest]
        public IEnumerator Pastille_d_un_retardataire_au_dessus_des_portraits()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(3, true);
            var team = ChameleonCharacter.All.ToArray();
            foreach (var c in team) c.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));
            var late = team[3];
            yield return TestKit.Wait(1f);
            Vector3 mid = (team[0].Feet + team[1].Feet + team[2].Feet) / 3f;
            float worst = 0f, shown = 0f;
            var corners = new Vector3[4];
            for (float x = -8f; x <= 8f; x += 4f)
            {
                for (float t = 0f; t < 1.5f; t += Time.deltaTime)
                {
                    late.Teleport(mid + new Vector3(x, 1f, -45f), Quaternion.identity);        // loin derrière, sous le bas de l'image
                    yield return null;
                    var tag = UnityEngine.Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == "Vers_" + late.DisplayName);
                    if (!tag || HUD.TeamArea.width <= 0f) continue;
                    shown += Time.deltaTime;
                    tag.GetWorldCorners(corners);
                    var box = Rect.MinMaxRect(corners[0].x / Screen.width, corners[0].y / Screen.height, corners[2].x / Screen.width, corners[2].y / Screen.height);
                    if (!box.Overlaps(HUD.TeamArea)) continue;
                    worst = Mathf.Max(worst, Mathf.Min(box.yMax, HUD.TeamArea.yMax) - Mathf.Max(box.yMin, HUD.TeamArea.yMin));
                }
            }
            Debug.Log($"M2_PASTILLE retardataires [{string.Join(",", GroupCamera.Main.Stragglers.Select(c => c.DisplayName))}], {late.DisplayName} {late.Feet:F1} {late.State}, groupe {mid:F1}, montrée {shown:0.0} s, recouvre au pire {worst:0.000} de l'écran, portraits {HUD.TeamArea}");
            Assert.Greater(shown, 2f, "la pastille du retardataire est montrée");
            Assert.AreEqual(0f, worst, 0.001f, "la pastille ne recouvre jamais les portraits");
        }

        [UnityTest] public IEnumerator Palier1_bots_passent_par_le_pont() { yield return PlayZone(0, 90f); }
        [UnityTest] public IEnumerator Palier2_Caleo_bot_pousse_les_rondins() { yield return PlayZone(1, 120f); }
        [UnityTest] public IEnumerator Palier3_bots_traversent_avec_les_langues() { yield return PlayZone(2, 240f); }
        [UnityTest] public IEnumerator Palier4_bots_se_camouflent_devant_les_serpents() { yield return PlayZone(3, 150f); }
        /// <summary>
        /// Des paliers 1 à 4, aucun bot ne reste planté loin de son but : Caléa attendait 8 m derrière les autres (Chrome, 24/12), ce
        /// qui reculait l'image et collait les accroches dorées au bord haut. Un arrêt compte s'il dure et si le but est à plus de 3 m.
        /// </summary>
        [UnityTest]
        public IEnumerator Paliers_1_a_4_aucun_bot_plante_loin_de_son_but([Values(1, 2, 3)] int essai)
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            Time.timeScale = essai;
            const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            object Read(BotBrain b, string field) => typeof(BotBrain).GetField(field, Hidden)?.GetValue(b);
            var last = new Dictionary<ChameleonCharacter, Vector3>();
            var since = new Dictionary<ChameleonCharacter, float>();
            var worst = new Dictionary<ChameleonCharacter, float>();
            float start = Time.time;
            while (!dir.zones[3].IsComplete && Time.time - start < 300f)
            {
                foreach (var c in ChameleonCharacter.All)
                {
                    float gap = Vector3.ProjectOnPlane(c.Bot.CurrentOrder.point - c.Feet, Vector3.up).magnitude;
                    bool moved = !last.TryGetValue(c, out var from) || Vector3.Distance(from, c.Feet) > 0.6f;
                    if (moved || gap < 3f || c.IsRespawning) { last[c] = c.Feet; since[c] = Time.time; continue; }
                    float still = Time.time - since[c];
                    worst.TryGetValue(c, out float w);
                    if (still > 2f && w <= 2f || still > w + 4f)
                        Debug.Log($"M2_PLANTE {c.DisplayName} {c.Feet:F1} depuis {still:0.0} s, but {c.Bot.CurrentOrder.point:F1} « {c.Bot.Status} », chemin complet {Read(c.Bot, "pathComplete")}, "
                                  + $"coin {Read(c.Bot, "corner")} de {string.Join(" ", ((Vector3[])Read(c.Bot, "corners")).Select(v => v.ToString("F1")))}, refus {Read(c.Bot, "refusedSince")}, bord {CameraFrameLimit.Held(c):0.00}");
                    if (still > w) worst[c] = still;
                }
                yield return null;
            }
            Time.timeScale = 1f;
            string all = string.Join(", ", worst.Select(kv => $"{kv.Key.DisplayName} {kv.Value:0.0} s"));
            Debug.Log($"M2_PLANTE bilan en {Time.time - start:0} s : {all}");
            Assert.IsTrue(dir.zones[3].IsComplete, "paliers 3 et 4 terminés");
            Assert.IsTrue(worst.Values.All(v => v < 3f), "aucun bot planté plus de 3 s loin de son but : " + all);
        }

        /// <summary>
        /// Règle demandée après l'essai avec des débutants : sur le lotus on ne peut ni sauter ni tomber, l'appui sur Saut fait seulement
        /// frémir la fleur ; une chute ailleurs ne renvoie que celui qui tombe ; l'épreuve finie, le saut revient et la sortie s'ouvre.
        /// </summary>
        [UnityTest]
        public IEnumerator Lotus_ni_saut_ni_chute_pendant_l_epreuve_puis_on_repart()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(5, true);
            var zone = (Palier6NenupharCirculaire)dir.zones[5];
            var team = ChameleonCharacter.All.ToArray();
            var inputs = team.Select(c => { var i = new ProgrammableInputSource(ControllerKind.Phone); c.SetHumanInput(i); return i; }).ToArray();
            Vector3 lotus = zone.center.position;
            // trois joueurs sur le lotus : ils sautent sans arrêt en poussant vers le bord, dans toutes les directions
            for (int i = 0; i < 3; i++) team[i].Teleport(lotus + Palier6NenupharCirculaire.SlotOffset((int)team[i].Id) * 0.6f + Vector3.up * 0.3f, Quaternion.identity);
            yield return TestKit.Wait(0.6f);
            float highest = 0f;
            for (float t = 0f; t < 12f; t += Time.deltaTime)
            {
                float a = t * Mathf.PI * 2f / 6f;
                for (int i = 0; i < 3; i++)
                {
                    inputs[i].Move = new Vector2(Mathf.Cos(a + i * 2.1f), Mathf.Sin(a + i * 2.1f));
                    inputs[i].Jump = Mathf.Repeat(t, 0.4f) < 0.2f;
                    if (!Palier6NenupharCirculaire.On(team[i], zone.center, zone.centerRadius)) continue;
                    highest = Mathf.Max(highest, team[i].Feet.y - lotus.y);
                }
                Assert.IsFalse(team.Any(c => c.IsRespawning || c.State == CharacterState.InWater), "personne ne tombe à l'eau");
                yield return null;
            }
            foreach (var i in inputs) { i.Move = Vector2.zero; i.Jump = false; }
            Assert.Less(highest, 0.3f, "aucun saut sur le lotus");
            Assert.Greater(zone.Ripples, 0, "le lotus répond à l'appui");
            Assert.IsFalse(zone.ExitOpen, "la sortie attend le quatrième");
            Assert.IsFalse(team.Any(c => zone.IsPastExit(c)), "personne n'a quitté le lotus par la sortie");
            // quelqu'un tombe ailleurs : lui seul revient, sur la terre ferme
            team[3].FallAndRespawn("essai");
            yield return null;
            Assert.AreEqual(1, team.Count(c => c.IsRespawning), "une chute ne punit pas le groupe");
            yield return TestKit.WaitUntil(() => !team[3].IsRespawning, 4f);
            // réunis, chacun donne son pouvoir dans l'ordre du cœur
            foreach (var c in team) c.Teleport(lotus + Palier6NenupharCirculaire.SlotOffset((int)c.Id) + Vector3.up * 0.3f, Quaternion.identity);
            yield return TestKit.Wait(0.6f);
            foreach (var id in zone.powerSteps)
            {
                int who = System.Array.FindIndex(team, c => c.Id == id);
                yield return TestKit.WaitUntil(() => team[who].Power.IsReady, 20f);
                yield return TestKit.Press(b => inputs[who].Power = b);
                yield return TestKit.Wait(0.2f);
            }
            yield return TestKit.WaitUntil(() => zone.ExitOpen, 2f);
            Assert.IsTrue(zone.ExitOpen, "la sortie est ouverte");
            yield return TestKit.Wait(1.2f);
            Assert.IsFalse(team.Any(c => c.JumpHeld), "le saut est rendu à tous");
            float y0 = team[0].Feet.y, up = 0f;
            inputs[0].Jump = true;
            for (float t = 0f; t < 0.6f; t += Time.deltaTime) { up = Mathf.Max(up, team[0].Feet.y - y0); yield return null; }
            inputs[0].Jump = false;
            Assert.Greater(up, 0.5f, "on saute de nouveau");
            // on repart à pied, sans sauter
            for (float t = 0f; t < 12f && !zone.IsComplete; t += Time.deltaTime)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 to = (Mathf.Abs(team[i].Feet.z - lotus.z) > 0.5f && team[i].Feet.x < lotus.x + 1.4f ? new Vector3(lotus.x, 0f, lotus.z) : zone.farStand.position + Vector3.right * 3f) - team[i].Feet;
                    inputs[i].Move = new Vector2(to.x, to.z).normalized;
                }
                yield return null;
            }
            Assert.IsTrue(zone.IsComplete, "les quatre ont quitté le lotus à pied");
        }

        [UnityTest] public IEnumerator Palier5_Caleon_bot_tient_la_tyrolienne() { yield return PlayZone(4, 180f); }
        [UnityTest] public IEnumerator Palier6_bots_reussissent_le_nenuphar_collectif() { yield return PlayZone(5, 240f); }
        [UnityTest] public IEnumerator Palier7_bots_traversent_le_fleuve_aux_poissons() { yield return PlayZone(6, 240f); }

        /// <summary>Navigateur lent (vu dans Chrome le 22/12) : le lotus doit rester réussi par les bots, sans chute, quelle que soit la cadence.</summary>
        [UnityTest]
        public IEnumerator Palier6_lotus_reussi_a_faible_cadence([Values(8, 10, 14, 25, 60, 0)] int imagesParSeconde)
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            var hasard = new System.Random(6);
            int[] aCoups = { 60, 30, 20, 8, 4 };                       // 0 : cadence irrégulière, comme dans un navigateur chargé
            Time.captureFramerate = imagesParSeconde;
            dir.JumpToZone(5, true);
            var zone = (Palier6NenupharCirculaire)dir.zones[5];
            var steps = new System.Collections.Generic.Queue<string>();
            int falls = 0;
            float start = Time.time;
            while (!zone.IsComplete && Time.time - start < 90f)
            {
                steps.Enqueue(string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {(c.Motor.IsGrounded ? "sol" : "air")} {c.Feet:F2} v{c.Motor.Velocity:F1} « {c.Bot.Status} »")));
                if (steps.Count > 14) steps.Dequeue();
                if (imagesParSeconde == 0) Time.captureFramerate = aCoups[hasard.Next(aCoups.Length)];
                if (dir.Falls > falls)
                {
                    falls = dir.Falls;
                    Debug.Log($"LOTUS {imagesParSeconde} i/s, chute {falls} à {Time.time - start:0.0} s ; A {zone.padA.position:F2}, centre {zone.center.position:F2}, B {zone.padB.position:F2}\n{string.Join("\n", steps)}");
                }
                yield return null;
            }
            Debug.Log($"LOTUS {imagesParSeconde} i/s : {(zone.IsComplete ? "réussi" : "ÉCHEC")} en {Time.time - start:0} s, {falls} chute(s)");
            Assert.IsTrue(zone.IsComplete, $"lotus non terminé à {imagesParSeconde} i/s ({falls} chutes)");
            Assert.AreEqual(0, falls, $"chutes à {imagesParSeconde} i/s");
        }

        /// <summary>Caléo est déjà sur l'autre rive quand le groupe tombe : le lotus ne doit pas attendre son pouvoir pour toujours.</summary>
        [UnityTest]
        public IEnumerator Palier6_lotus_repart_apres_une_chute_si_Caleo_est_deja_passe()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            Time.captureFramerate = 30;
            dir.JumpToZone(5, true);
            var zone = (Palier6NenupharCirculaire)dir.zones[5];
            var caleo = ChameleonCharacter.All.First(c => c.Id == CharacterId.Caleo);
            float start = Time.time;
            while (!zone.IsPastExit(caleo) && Time.time - start < 60f) yield return null;
            Assert.IsTrue(zone.IsPastExit(caleo), "Caléo n'est pas passé");
            Assert.IsFalse(zone.IsComplete);
            foreach (var c in ChameleonCharacter.All) if (!zone.IsPastExit(c)) c.FallAndRespawn("essai");
            start = Time.time;
            while (!zone.IsComplete && Time.time - start < 60f) yield return null;
            Assert.IsTrue(zone.IsComplete, "le lotus attend encore un caméléon déjà passé");
        }

        /// <summary>De la cascade (palier 2) à la rivière des langues (palier 3) d'une traite : personne ne reste coincé au bord du ravin.</summary>
        [UnityTest]
        public IEnumerator Palier2_puis_3_personne_ne_reste_coince_au_bord_du_ravin([Values(1, 2, 3)] int essai)
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            Time.captureFramerate = 20 + essai * 10;
            dir.JumpToZone(1, true);
            float start = Time.time, reached = -1f, nextLog = 0f;
            var trace = new System.Text.StringBuilder();
            var replaced = new System.Collections.Generic.HashSet<string>();
            while (!dir.zones[2].IsComplete && Time.time - start < 120f)
            {
                if (reached < 0f && dir.zones[1].IsComplete) reached = Time.time;
                foreach (var c in ChameleonCharacter.All)
                    if (reached > 0f && c.IsRespawning) replaced.Add($"{c.DisplayName} {c.Bot.Status}");
                if (reached > 0f && Time.time >= nextLog)
                {
                    nextLog = Time.time + 1f;
                    trace.AppendLine($"{Time.time - reached:00} s : " + string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.Feet:F1} {c.State} « {c.Bot.Status} »")));
                }
                yield return null;
            }
            Debug.Log($"RAVIN essai {essai} : palier 3 en {Time.time - reached:0} s, replacés : {string.Join(", ", replaced)}\n{trace}");
            Assert.IsTrue(dir.zones[2].IsComplete, "rivière des langues non terminée");
            Assert.IsEmpty(replaced, "caméléon replacé au point de contrôle");
            Assert.Less(Time.time - reached, 40f, "palier 3 trop long");
        }

        [UnityTest]
        public IEnumerator Finale_arc_en_ciel_puis_transition_vers_la_map3()
        {
            yield return LoadLevel();
            var dir = LevelDirector.Current;
            dir.victoryDuration = 1f;
            dir.JumpToZone(7, true);
            Time.timeScale = 3f;
            var finale = (RainbowFinale)dir.zones[7];
            yield return TestKit.WaitUntil(() => finale.FinaleStarted, 90f);
            Assert.IsTrue(finale.FinaleStarted, "le groupe (bots compris) se rassemble à la Source");
            yield return TestKit.WaitUntil(() => finale.RainbowProgress >= 1f, 30f);
            Assert.That(finale.RainbowProgress, Is.EqualTo(1f), "l'arc-en-ciel apparaît et monte");
            yield return TestKit.WaitUntil(() => dir.LevelFinished, 2f);      // l'arrondi peut donner 100 % une image avant la fin de la montée
            Assert.IsTrue(dir.LevelFinished, "fin de la map 2");
            yield return TestKit.WaitUntil(() => SceneManager.GetActiveScene().name == "Niveau03_GrottesLumiere", 20f);
            Time.timeScale = 1f;
            Assert.AreEqual("Niveau03_GrottesLumiere", SceneManager.GetActiveScene().name, "transition vers la map 3 (grottes de cristal, reprise Blender)");
        }
    }

    /// <summary>Connexion des manettes : serveur HTTP + WebSocket du jeu, testé avec un vrai client sur la même machine (pas sur un téléphone).</summary>
    public class ManettesTelephoneTests
    {
        GameSession session;
        readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();

        [SetUp]
        public void SetUp()
        {
            TestKit.Setup();
            while (inbox.TryDequeue(out _)) { }   // NUnit garde la même instance entre les tests : on repart d'une file vide
            GameSession.NetworkEnabled = true;
            GameSession.Port = 0;
            if (GameSession.Instance) UnityEngine.Object.DestroyImmediate(GameSession.Instance.gameObject);
            session = GameSession.Ensure();
        }

        [TearDown]
        public void TearDown()
        {
            if (session) UnityEngine.Object.Destroy(session.gameObject);
            GameSession.NetworkEnabled = false;
            GameSession.Port = 8765;
            TestKit.Teardown();
        }

        static IEnumerator Await(Task t, float timeout = 5f)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!t.IsCompleted && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(t.IsCompleted, "délai dépassé");
            if (t.IsFaulted) throw t.Exception;
        }

        void Listen(ClientWebSocket ws)
        {
            Task.Run(async () =>
            {
                var buffer = new byte[16384];
                try
                {
                    while (ws.State == WebSocketState.Open)
                    {
                        var sb = new StringBuilder();
                        WebSocketReceiveResult r;
                        do
                        {
                            r = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                            sb.Append(Encoding.UTF8.GetString(buffer, 0, r.Count));
                        } while (!r.EndOfMessage);
                        if (r.MessageType == WebSocketMessageType.Close) break;
                        inbox.Enqueue(sb.ToString());
                    }
                }
                catch (Exception) { /* fermeture de la connexion */ }
            });
        }

        static Task Send(ClientWebSocket ws, string json) =>
            ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, CancellationToken.None);

        IEnumerator Expect(string fragment, Action<string> found, float timeout = 3f)
        {
            float end = Time.realtimeSinceStartup + timeout;
            string last = "";
            while (Time.realtimeSinceStartup < end)
            {
                while (inbox.TryDequeue(out var m))
                {
                    if (m.Contains(fragment)) { found(m); yield break; }
                    last = m;
                }
                yield return null;
            }
            Assert.Fail($"message attendu : {fragment} — dernier reçu : {(last.Length > 300 ? last.Substring(0, 300) : last)}");
        }

        [UnityTest]
        public IEnumerator Le_jeu_sert_la_manette_web_et_associe_un_telephone_a_un_personnage()
        {
            Assert.IsTrue(session.Phones.IsRunning, "serveur démarré");
            int port = session.Phones.Port;
            var http = new HttpClient();
            var page = http.GetStringAsync($"http://127.0.0.1:{port}/");
            yield return Await(page);
            StringAssert.Contains("Chaméléo", page.Result, "page de la manette servie");

            var ws = new ClientWebSocket();
            yield return Await(ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/ws"), CancellationToken.None));
            Listen(ws);
            yield return Await(Send(ws, "{\"t\":\"hello\",\"token\":\"\",\"name\":\"Testeur\"}"));
            string lobby = null;
            yield return Expect("\"t\":\"lobby\"", m => lobby = m);
            var msg = JsonUtility.FromJson<LobbyMessage>(lobby);
            Assert.AreEqual(4, msg.slots.Length, "quatre caméléons proposés");
            Assert.IsFalse(string.IsNullOrEmpty(msg.token), "jeton de reconnexion");

            yield return Await(Send(ws, "{\"t\":\"pick\",\"c\":\"caleon\"}"));
            yield return TestKit.WaitUntil(() => session.Slot(CharacterId.Caleon).IsHuman, 3f);
            Assert.IsTrue(session.Slot(CharacterId.Caleon).IsHuman, "choix du personnage reçu par le jeu");
            var source = session.SourceFor(CharacterId.Caleon) as PhoneInputSource;
            Assert.IsNotNull(source, "Caléon contrôlé par le téléphone");
            yield return Await(Send(ws, "{\"t\":\"in\",\"x\":0.5,\"y\":-1,\"b\":5}"));
            yield return TestKit.WaitUntil(() => source.buttons == 5, 2f);
            var frame = source.Read();
            Assert.That(frame.move.x, Is.EqualTo(0.5f / Mathf.Sqrt(1.25f)).Within(0.02f), "joystick reçu");
            Assert.IsTrue(frame.jumpPressed && frame.powerPressed && !frame.tonguePressed, "boutons reçus");

            yield return Await(ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "fin", CancellationToken.None));
            yield return TestKit.WaitUntil(() => !source.IsActive, 3f);
            Assert.IsFalse(session.Slot(CharacterId.Caleon).IsHuman, "déconnexion : un bot reprend Caléon");

            var ws2 = new ClientWebSocket();
            yield return Await(ws2.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/ws"), CancellationToken.None));
            Listen(ws2);
            yield return Await(Send(ws2, $"{{\"t\":\"hello\",\"token\":\"{msg.token}\",\"name\":\"Testeur\"}}"));
            yield return TestKit.WaitUntil(() => session.Slot(CharacterId.Caleon).IsHuman, 3f);
            Assert.IsTrue(session.Slot(CharacterId.Caleon).IsHuman, "reconnexion : le joueur retrouve Caléon");
            yield return Await(ws2.CloseAsync(WebSocketCloseStatus.NormalClosure, "fin", CancellationToken.None));
        }

        /// <summary>Faux relais : un salon avec son code, des téléphones simulés par des messages.</summary>
        internal class FakeRelay : IPhoneTransport
        {
            public string room;
            public readonly Queue<NetEvent> inbox = new Queue<NetEvent>();
            public readonly Dictionary<int, string> lastLobby = new Dictionary<int, string>();
            public bool IsRunning => true;
            public int Port => 0;
            public int ConnectionCount => lastLobby.Count;
            public string JoinUrl => "";
            public string RoomCode => room;
            public bool TryDequeue(out NetEvent e) { e = inbox.Count > 0 ? inbox.Dequeue() : default; return e.kind != default || e.text != null || e.connection != 0; }
            public bool Send(int connection, string text) { if (text.Contains("\"slots\"")) lastLobby[connection] = text; return true; }
            public void Broadcast(string text) { }
            public void Disconnect(int connection) { }
            public void Dispose() { }
            public void Say(int connection, string json) => inbox.Enqueue(new NetEvent { kind = NetEvent.Kind.Message, connection = connection, text = json });
            public LobbyMessage Lobby(int connection) => JsonUtility.FromJson<LobbyMessage>(lastLobby[connection]);
        }

        /// <summary>La télé (re)charge sa page : partie neuve, branchée sur le salon donné.</summary>
        IEnumerator Television(FakeRelay relay)
        {
            if (session) UnityEngine.Object.DestroyImmediate(session.gameObject);
            session = GameSession.Ensure();
            var field = typeof(PhoneLobby).GetField("server", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            (field.GetValue(session.Phones) as IDisposable)?.Dispose();
            field.SetValue(session.Phones, relay);
            yield return null;
        }

        /// <summary>
        /// La télé recharge sa page dans le même salon : chaque téléphone retrouve seul son caméléon. Un autre salon, un téléphone
        /// inconnu ou un joueur parti exprès repassent par le choix.
        /// </summary>
        [UnityTest]
        public IEnumerator Tele_rechargee_chaque_telephone_retrouve_son_cameleon()
        {
            string before = PlayerPrefs.GetString("chameleo.places", "");
            try
            {
                var relay = new FakeRelay { room = "ABCD" };
                yield return Television(relay);
                string[] wanted = { "calea", "caleane", "caleon" };
                for (int i = 0; i < 3; i++) relay.Say(i + 1, $"{{\"t\":\"hello\",\"token\":\"\",\"name\":\"Joueur{i + 1}\"}}");
                for (int i = 0; i < 3; i++) relay.Say(i + 1, $"{{\"t\":\"pick\",\"c\":\"{wanted[i]}\"}}");
                yield return null;
                yield return null;
                var tokens = Enumerable.Range(1, 3).Select(i => relay.Lobby(i).token).ToArray();
                Assert.AreEqual(wanted, Enumerable.Range(1, 3).Select(i => relay.Lobby(i).assigned).ToArray(), "chacun a choisi son caméléon");
                relay.Say(3, "{\"t\":\"leave\"}");                                     // le troisième quitte exprès sa place
                yield return null;
                yield return null;

                var again = new FakeRelay { room = "ABCD" };
                yield return Television(again);
                Assert.IsFalse(session.Slot(CharacterId.Calea).IsHuman, "télé rechargée : partie neuve");
                for (int i = 0; i < 3; i++) again.Say(i + 11, $"{{\"t\":\"hello\",\"token\":\"{tokens[i]}\",\"name\":\"Joueur{i + 1}\"}}");
                again.Say(14, "{\"t\":\"hello\",\"token\":\"inconnu1\",\"name\":\"Nouveau\"}");
                yield return null;
                yield return null;
                Assert.AreEqual("calea", again.Lobby(11).assigned, "le premier téléphone retrouve Caléa");
                Assert.AreEqual("caleane", again.Lobby(12).assigned, "le deuxième retrouve Caléane");
                Assert.AreEqual(tokens[0], again.Lobby(11).token, "même jeton");
                Assert.IsTrue(session.Slot(CharacterId.Calea).IsHuman && session.Slot(CharacterId.Caleane).IsHuman, "les deux tiennent leur caméléon");
                Assert.IsTrue(string.IsNullOrEmpty(again.Lobby(13).assigned), "parti exprès : il choisit");
                Assert.IsTrue(string.IsNullOrEmpty(again.Lobby(14).assigned), "téléphone inconnu : il choisit");
                Assert.AreNotEqual("inconnu1", again.Lobby(14).token, "un jeton inconnu n'est pas repris");
                again.Say(11, "{\"t\":\"in\",\"x\":1,\"y\":0,\"b\":1}");
                yield return null;
                yield return null;
                Assert.AreEqual(1, ((PhoneInputSource)session.SourceFor(CharacterId.Calea)).buttons, "ses boutons commandent de nouveau Caléa");

                var other = new FakeRelay { room = "WXYZ" };
                yield return Television(other);
                other.Say(21, $"{{\"t\":\"hello\",\"token\":\"{tokens[0]}\",\"name\":\"Joueur1\"}}");
                yield return null;
                yield return null;
                Assert.IsTrue(string.IsNullOrEmpty(other.Lobby(21).assigned), "autre salon : il choisit");
            }
            finally
            {
                PlayerPrefs.SetString("chameleo.places", before);
                PlayerPrefs.Save();
            }
        }

        /// <summary>
        /// Plus de carte QR « Rejoindre » en jeu (18/12/2026 : grosse bulle sur la droite de la télé, inutile pendant la partie) :
        /// téléphones actifs, aucune carte QR visible pendant les 25 premières secondes de la map 1 (elle restait 22 s).
        /// </summary>
        [UnityTest]
        public IEnumerator Aucune_carte_QR_en_jeu()
        {
            Assert.IsTrue(session.Phones && session.Phones.IsRunning, "serveur des téléphones actif");
            yield return TestKit.TvScreen();
            UnityEngine.SceneManagement.SceneManager.LoadScene("Niveau01_GrandeForet");
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            float end = Time.realtimeSinceStartup + 25f;
            int seen = 0;
            while (Time.realtimeSinceStartup < end)
            {
                foreach (var q in UnityEngine.Object.FindObjectsByType<JoinQrPanel>(FindObjectsSortMode.None))
                    if (q.isActiveAndEnabled && q.Group && q.Group.alpha > 0.02f) seen++;
                yield return new WaitForSecondsRealtime(0.5f);
            }
            TestKit.RestoreScreen();
            Assert.AreEqual(0, seen, "aucune carte QR « Rejoindre » pendant la partie");
            Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<HUD>(), "le reste du HUD est bien là");
        }

        /// <summary>
        /// « Passer l'histoire » sur le téléphone (18/12/2026) : le salon du téléphone apprend que l'intro est à l'écran (story),
        /// l'appui (même double) la termine une seule fois, puis le bouton disparaît (story repasse à faux). Client WebSocket local,
        /// pas un vrai téléphone.
        /// </summary>
        [UnityTest]
        public IEnumerator Le_telephone_passe_l_histoire_une_seule_fois()
        {
            bool seenBefore = PlayerPrefs.HasKey(IntroVideo.SeenKey);
            int port = session.Phones.Port;
            var ws = new ClientWebSocket();
            yield return Await(ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/ws"), CancellationToken.None));
            Listen(ws);
            yield return Await(Send(ws, "{\"t\":\"hello\",\"token\":\"\",\"name\":\"Histoire\"}"));
            string lobby = null;
            yield return Expect("\"t\":\"lobby\"", m => lobby = m);
            Assert.IsFalse(JsonUtility.FromJson<LobbyMessage>(lobby).story, "hors de l'histoire : pas de bouton");
            var intro = IntroVideo.Open();
            try
            {
                lobby = null;
                yield return Expect("\"story\":true", m => lobby = m);
                Assert.IsNotNull(lobby, "l'intro s'ouvre : le téléphone affiche « Passer l'histoire »");
                Assert.IsTrue(IntroVideo.IsPlaying);
                yield return Await(Send(ws, "{\"t\":\"skip\"}"));
                yield return Await(Send(ws, "{\"t\":\"skip\"}"));         // double appui
                yield return TestKit.WaitUntil(() => intro.Finished, 5f);
                Assert.IsTrue(intro.Finished, "l'histoire se termine depuis le téléphone");
                Assert.IsTrue(intro.Skipped || intro.Failed, "passée (ou vidéo absente en mode test)");
                lobby = null;
                yield return Expect("\"story\":false", m => lobby = m);
                Assert.IsNotNull(lobby, "fin de l'histoire : le bouton disparaît du téléphone");
                yield return Await(Send(ws, "{\"t\":\"skip\"}"));         // appui tardif : sans effet, sans erreur
                yield return TestKit.Wait(0.3f);
            }
            finally
            {
                if (intro) UnityEngine.Object.Destroy(intro.gameObject);
                if (!seenBefore) PlayerPrefs.DeleteKey(IntroVideo.SeenKey);
            }
            yield return Await(ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "fin", CancellationToken.None));
        }

        /// <summary>
        /// Boutons simultanés, maintenus puis relâchés ; puis coupure en plein appui : à la reconnexion, rien ne reste enfoncé
        /// (ni saut ni pouvoir déclenché tout seul, ni caméléon qui continue de marcher) tant que le téléphone n'a rien envoyé.
        /// </summary>
        [UnityTest]
        public IEnumerator Aucun_bouton_ne_reste_enfonce_apres_une_coupure()
        {
            int port = session.Phones.Port;
            var ws = new ClientWebSocket();
            yield return Await(ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/ws"), CancellationToken.None));
            Listen(ws);
            yield return Await(Send(ws, "{\"t\":\"hello\",\"token\":\"\",\"name\":\"Coupure\"}"));
            string lobby = null;
            yield return Expect("\"t\":\"lobby\"", m => lobby = m);
            string token = JsonUtility.FromJson<LobbyMessage>(lobby).token;
            yield return Await(Send(ws, "{\"t\":\"pick\",\"c\":\"caleane\"}"));
            yield return TestKit.WaitUntil(() => session.Slot(CharacterId.Caleane).IsHuman, 3f);
            var source = session.SourceFor(CharacterId.Caleane) as PhoneInputSource;
            Assert.IsNotNull(source);

            yield return Await(Send(ws, "{\"t\":\"in\",\"x\":1,\"y\":0,\"b\":15}"));
            yield return TestKit.WaitUntil(() => source.buttons == 15, 2f);
            var all = source.Read();
            Assert.IsTrue(all.jumpPressed && all.tonguePressed && all.powerPressed && all.camouflageHeld && all.jumpHeld,
                "quatre boutons appuyés en même temps");
            yield return null;                                              // les appuis sont lus une fois par image
            var held = source.Read();
            Assert.IsTrue(held.jumpHeld && held.camouflageHeld && !held.jumpPressed && !held.powerPressed,
                "maintenus : pas de nouvel appui à chaque image");
            yield return Await(Send(ws, "{\"t\":\"in\",\"x\":1,\"y\":0,\"b\":8}"));
            yield return TestKit.WaitUntil(() => source.buttons == 8, 2f);
            var partial = source.Read();
            Assert.IsTrue(partial.camouflageHeld && !partial.jumpHeld, "relâcher le saut garde le camouflage");

            yield return Await(Send(ws, "{\"t\":\"in\",\"x\":0.8,\"y\":0.6,\"b\":5}"));
            yield return TestKit.WaitUntil(() => source.buttons == 5, 2f);
            source.Read();                                                  // l'appui est vu une fois avant la coupure
            ws.Abort();                                                     // coupure brutale, doigts encore posés
            ws.Dispose();
            yield return TestKit.WaitUntil(() => !source.IsActive, PhoneLobby.SilenceTimeout + 2f);   // coupure ou silence
            Assert.IsFalse(source.IsActive, "coupure détectée : un bot reprend Caléane");
            Assert.AreEqual(0, source.buttons, "coupure : les boutons sont relâchés");
            Assert.AreEqual(Vector2.zero, source.move, "coupure : le joystick revient au centre");

            var ws2 = new ClientWebSocket();
            yield return Await(ws2.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/ws"), CancellationToken.None));
            Listen(ws2);
            yield return Await(Send(ws2, $"{{\"t\":\"hello\",\"token\":\"{token}\",\"name\":\"Coupure\"}}"));
            yield return TestKit.WaitUntil(() => source.IsActive, 3f);
            Assert.IsTrue(source.IsActive, "reconnexion : le joueur retrouve Caléane");
            var back = source.Read();
            Assert.IsFalse(back.jumpPressed || back.powerPressed || back.tonguePressed || back.jumpHeld || back.camouflageHeld,
                "reconnexion : aucun saut ni pouvoir ne part tout seul");
            Assert.AreEqual(Vector2.zero, back.move, "reconnexion : le caméléon ne repart pas tout seul");
            yield return Await(Send(ws2, "{\"t\":\"in\",\"x\":0,\"y\":0,\"b\":1}"));
            yield return TestKit.WaitUntil(() => source.buttons == 1, 2f);
            Assert.IsTrue(source.Read().jumpPressed, "reconnexion : le premier saut n'est pas perdu");
            yield return Await(ws2.CloseAsync(WebSocketCloseStatus.NormalClosure, "fin", CancellationToken.None));
        }

        [UnityTest]
        public IEnumerator Deux_telephones_ne_peuvent_pas_prendre_le_meme_personnage()
        {
            int port = session.Phones.Port;
            var a = new ClientWebSocket();
            var b = new ClientWebSocket();
            yield return Await(a.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/ws"), CancellationToken.None));
            yield return Await(b.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/ws"), CancellationToken.None));
            Listen(a);
            Listen(b);
            yield return Await(Send(a, "{\"t\":\"hello\",\"name\":\"A\"}"));
            yield return Await(Send(b, "{\"t\":\"hello\",\"name\":\"B\"}"));
            yield return TestKit.Wait(0.3f);
            yield return Await(Send(a, "{\"t\":\"pick\",\"c\":\"caleo\"}"));
            yield return TestKit.Wait(0.3f);
            yield return Await(Send(b, "{\"t\":\"pick\",\"c\":\"caleo\"}"));
            yield return TestKit.Wait(0.5f);
            Assert.AreEqual("A", session.Slot(CharacterId.Caleo).owner, "Caléo reste au premier téléphone");
            yield return Await(Send(b, "{\"t\":\"pick\",\"c\":\"caleane\"}"));
            yield return TestKit.WaitUntil(() => session.Slot(CharacterId.Caleane).IsHuman, 2f);
            Assert.AreEqual(2, session.HumanCount, "2 humains + 2 bots");
            yield return Await(a.CloseAsync(WebSocketCloseStatus.NormalClosure, "fin", CancellationToken.None));
            yield return Await(b.CloseAsync(WebSocketCloseStatus.NormalClosure, "fin", CancellationToken.None));
        }
    }
}
