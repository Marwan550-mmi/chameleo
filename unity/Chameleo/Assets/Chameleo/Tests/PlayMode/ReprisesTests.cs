#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Maps 1 à 3, imprévus d'une vraie partie : chacun tombe une fois à chaque palier, un joueur pose sa manette, clavier et manette USB.
    /// Les épreuves sont jouées par des bots : cela prouve que rien ne se bloque, pas que des personnes comprennent.
    /// </summary>
    public class ReprisesTests
    {
        const string Map1 = "Niveau01_GrandeForet", Map2 = "Niveau02_ChutesEmeraude", Map3 = "Niveau03_GrottesLumiere";
        const float StageLimit = 150f;

        [SetUp] public void SetUp() => TestKit.Setup();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            TestKit.RestoreScreen();
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        static IEnumerator Load(string scene)
        {
            yield return TestKit.TvScreen();
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 30f);
            LevelDirector.Current.autoTransition = false;
        }

        static string Team() => string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.Id} {c.Feet:0.0} {c.State} « {(c.Bot ? c.Bot.Status : "")} »"));

        [UnityTest, Timeout(900000)]
        public IEnumerator Chacun_tombe_a_chaque_palier_et_la_map_se_termine([Values(Map1, Map2, Map3)] string scene)
        {
            yield return Load(scene);
            var dir = LevelDirector.Current;
            var log = new StringBuilder();
            var bad = new List<string>();
            var back = new List<(ChameleonCharacter c, float at, int stage)>();
            var again = new List<string>();
            void Returned(ChameleonCharacter c)
            {
                // preuve côté jeu : du sol sous le point de retour lui-même, à l'instant où il y est reposé (aucune tolérance, même s'il saute ensuite)
                if (!Physics.Raycast(c.Feet + Vector3.up * 0.5f, Vector3.down, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) bad.Add($"palier {dir.CurrentIndex + 1} : {c.Id} est reposé au-dessus du vide en {c.Feet:0.0}");
                back.Add((c, Time.time, dir.CurrentIndex));
            }
            // map 2, palier 7 : le jeu repose exprès sur un rocher du fleuve, solide mais absent du chemin des bots ; seuls ces rochers-là sont admis
            bool OnFishRock(int stage, ChameleonCharacter c) => dir.zones[stage] is Chameleo.Level02.Palier7Poissons p && p.rocks.Any(r => r.IsOn(c));
            GameEvents.CharacterRespawned += Returned;
            int zone = -1, asked = 0, returns = 0;
            float since = 0f;
            Time.timeScale = 2f;
            while (!dir.LevelFinished)
            {
                if (dir.CurrentIndex != zone) { if (zone >= 0) log.Append($" p{zone + 1}:{Time.time - since:0}s"); zone = dir.CurrentIndex; since = Time.time; asked = 0; }
                float t = Time.time - since;
                if (t > StageLimit) break;
                if (zone < dir.zones.Length - 1 && asked < 4 && t > 2f + 2.5f * asked)
                {
                    var c = ChameleonCharacter.Find((CharacterId)((zone + asked) % 4));
                    if (!c.IsRespawning) { c.FallAndRespawn("essai"); asked++; }
                }
                for (int i = back.Count - 1; i >= 0; i--)
                {
                    if (Time.time - back[i].at < 0.6f) continue;
                    var (c, at, stage) = back[i];
                    if (!c.IsRespawning && c.State == CharacterState.Normal && !c.Motor.IsGrounded && Time.time - at < 3f) continue;      // déjà reparti d'un saut vers le rocher suivant : on juge à l'atterrissage
                    back.RemoveAt(i);
                    returns++;
                    if (c.IsRespawning && c.LastFallReason != "essai") again.Add($"palier {stage + 1} : {c.Id} {c.LastFallReason} en {c.FallSpot:0.0}");
                    if (c.IsRespawning || c.State != CharacterState.Normal) continue;         // déjà reparti (langue, courant, nouvelle chute)
                    if (!Physics.Raycast(c.Feet + Vector3.up * 0.5f, Vector3.down, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) bad.Add($"palier {stage + 1} : {c.Id} revient au-dessus du vide en {c.Feet:0.0}");
                    else if (!OnFishRock(stage, c) && !NavMesh.SamplePosition(c.Feet, out _, 2f, NavMesh.AllAreas)) bad.Add($"palier {stage + 1} : {c.Id} revient hors du chemin en {c.Feet:0.0}");
                }
                yield return null;
            }
            Time.timeScale = 1f;
            GameEvents.CharacterRespawned -= Returned;
            Debug.Log($"REPRISE_CHUTES {scene} : {(dir.LevelFinished ? "terminée" : $"BLOQUÉE au palier {zone + 1}")}, {returns} retours, {dir.Falls} chutes ;{log}\nretombés aussitôt : {(again.Count == 0 ? "aucun" : string.Join(" ; ", again))}\n{string.Join("\n", bad)}");
            Assert.IsTrue(dir.LevelFinished, $"palier {zone + 1} : {Team()}");
            Assert.Greater(returns, dir.zones.Length);
            Assert.LessOrEqual(dir.Falls, 4 * (dir.zones.Length - 1) + 1, "chacun retombe rarement après être revenu");
            Assert.IsEmpty(bad);
        }

        /// <summary>Un joueur pose sa manette pendant qu'un autre joue : un bot le relaie, et toute la map se termine.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator Joueur_absent_la_map_se_termine([Values(Map1, Map2, Map3)] string scene, [Values] CharacterId idle)
        {
            yield return Load(scene);
            var dir = LevelDirector.Current;
            var absent = ChameleonCharacter.Find(idle);
            absent.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));
            var other = ChameleonCharacter.Find(idle == CharacterId.Calea ? CharacterId.Caleon : CharacterId.Calea);
            var active = new ProgrammableInputSource(ControllerKind.Phone);
            other.SetHumanInput(active);
            Time.timeScale = 4f;
            float start = Time.time;
            while (!absent.IsAutoPiloted && Time.time - start < GameplayTuning.AutoPilotAbsentDelay + 10f)
            {
                float k = Mathf.Repeat(Time.time - start, 6f);
                active.Move = k < 0.3f ? Vector2.right * 0.4f : k < 0.6f ? Vector2.left * 0.4f : Vector2.zero;
                yield return null;
            }
            bool relayed = absent.IsAutoPiloted;
            other.SetHumanInput(null);                                      // l'autre joueur joue désormais (confié à son bot)
            Time.timeScale = 2f;
            int zone = -1;
            float since = 0f;
            var log = new StringBuilder();
            while (!dir.LevelFinished)
            {
                if (dir.CurrentIndex != zone) { if (zone >= 0) log.Append($" p{zone + 1}:{Time.time - since:0}s"); zone = dir.CurrentIndex; since = Time.time; }
                if (Time.time - since > StageLimit) break;
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"REPRISE_ABSENT {scene} {idle} : relayé {relayed}, {(dir.LevelFinished ? "terminée" : $"BLOQUÉE au palier {zone + 1}")}, {dir.Falls} chutes ;{log}");
            Assert.IsTrue(relayed, "un bot relaie le joueur absent");
            Assert.IsTrue(dir.LevelFinished, $"palier {zone + 1} : {Team()}");
        }

        /// <summary>Vrais périphériques simulés (pas le pilotage de test) : marcher, sauter, se camoufler et utiliser son pouvoir.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator Clavier_et_manette_jouent([Values(Map1, Map2, Map3)] string scene, [Values(false, true)] bool gamepad)
        {
            yield return Load(scene);
            yield return TestKit.Wait(4f);
            var background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var pad = gamepad ? InputSystem.AddDevice<Gamepad>() : null;
            var keys = gamepad ? null : InputSystem.AddDevice<Keyboard>();
            if (keys != null) keys.MakeCurrent();
            var c = ChameleonCharacter.Find(CharacterId.Caleon);
            c.SetHumanInput(gamepad ? new GamepadInputSource(Gamepad.all.ToList().IndexOf(pad)) : (ICharacterInputSource)new KeyboardInputSource(0));
            void Send(Vector2 stick, GamepadButton? button, params Key[] pressed)
            {
                if (pad != null) { var s = new GamepadState { leftStick = stick }; if (button.HasValue) s = s.WithButton(button.Value); InputSystem.QueueStateEvent(pad, s); }
                else InputSystem.QueueStateEvent(keys, new KeyboardState(pressed));
            }
            try
            {
                yield return TestKit.Wait(0.3f);
                Assert.IsTrue(c.IsHuman, "le périphérique est reconnu");
                Vector3 from = c.Feet;
                Send(Vector2.down, null, Key.S);
                yield return TestKit.Wait(0.5f);
                float walked = TestKit.Horizontal(c.Feet - from);
                Send(Vector2.zero, null);
                yield return TestKit.Wait(0.5f);
                float ground = c.Feet.y, top = ground;
                Send(Vector2.zero, GamepadButton.South, Key.Space);
                for (float t = 0f; t < 0.7f; t += Time.deltaTime) { top = Mathf.Max(top, c.Feet.y); yield return null; }
                Send(Vector2.zero, null);
                yield return TestKit.Wait(0.6f);
                Send(Vector2.zero, GamepadButton.LeftShoulder, Key.LeftShift);
                bool hidden = false;
                for (float t = 0f; t < 1.5f; t += Time.deltaTime) { hidden |= c.IsCamouflaged; yield return null; }
                Send(Vector2.zero, null);
                yield return TestKit.Wait(0.6f);
                Send(Vector2.zero, GamepadButton.North, Key.F);
                bool shield = false;
                for (float t = 0f; t < 1.2f; t += Time.deltaTime) { shield |= c.IsShielded; yield return null; }
                Send(Vector2.zero, null);
                yield return null;
                Debug.Log($"REPRISE_COMMANDES {scene} {(gamepad ? "manette" : "clavier")} : marche {walked:0.0} m, saut {top - ground:0.0} m, camouflage {hidden}, bouclier {shield}");
                Assert.Greater(walked, 0.5f, "marche");
                Assert.Greater(top - ground, 0.4f, "saut");
                Assert.IsTrue(hidden, "camouflage");
                Assert.IsTrue(shield, "pouvoir");
            }
            finally
            {
                if (pad != null) InputSystem.RemoveDevice(pad);
                if (keys != null) InputSystem.RemoveDevice(keys);
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = editor;
            }
        }
    }
}
#endif
