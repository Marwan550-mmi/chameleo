using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Chameleo.Archipel;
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
    /// L'archipel joué avec des commandes humaines simulées (direction, saut, langue, pouvoir, exactement comme au clavier), les autres
    /// étant des bots : chaque caméléon à chaque étape, un joueur qui s'en va au milieu, un joueur qui ne touche à rien.
    /// </summary>
    public class ArchipelJoueurTests
    {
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
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
        }

        /// <summary>Un enfant simulé : il va là où le jeu l'appelle et n'a que les boutons du clavier.</summary>
        class Enfant
        {
            readonly ChameleonCharacter self;
            public readonly ProgrammableInputSource keys = new ProgrammableInputSource(ControllerKind.Keyboard);
            readonly NavMeshPath path = new NavMeshPath();
            float nextPress, still;
            int held;

            public Enfant(ChameleonCharacter c) { self = c; c.SetHumanInput(keys); }

            bool Press()
            {
                if (held > 0) { held--; return true; }
                if (Time.time < nextPress) return false;
                nextPress = Time.time + 0.55f;                                       // un enfant n'appuie pas vingt fois par seconde
                held = 2;
                return true;
            }

            bool Walk(Vector3 to, float near)
            {
                Vector3 d = Vector3.ProjectOnPlane(to - self.Feet, Vector3.up);
                if (d.magnitude <= near) return true;
                Vector3 aim = to;
                if (NavMesh.SamplePosition(self.Feet, out var a, 2f, NavMesh.AllAreas) && NavMesh.SamplePosition(to, out var b, 2f, NavMesh.AllAreas)
                    && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path))
                    for (int i = 1; i < path.corners.Length; i++)
                        if (Vector3.ProjectOnPlane(path.corners[i] - self.Feet, Vector3.up).magnitude > 0.4f) { aim = path.corners[i]; break; }
                Vector3 dir = Vector3.ProjectOnPlane(aim - self.Feet, Vector3.up).normalized * Mathf.Clamp(d.magnitude, 0.35f, 1f);
                keys.Move = CharacterMotor.WorldToInput(dir);
                return false;
            }

            /// <summary>Il joue ; quand il n'a rien à faire, il gigote un peu toutes les cinq secondes, comme tout enfant qui attend.</summary>
            public void Play(PuzzleZone zone)
            {
                Act(zone);
                bool busy = keys.Move.sqrMagnitude > 0.01f || keys.Jump || keys.Power || keys.Tongue;
                still = busy ? 0f : still + Time.deltaTime;
                if (still > 5f) { keys.Move = (Mathf.FloorToInt(Time.time) % 2 == 0 ? Vector2.right : Vector2.left) * 0.3f; if (still > 5.3f) still = 0.01f; }
            }

            void Act(PuzzleZone zone)
            {
                keys.Clear();
                if (self.IsRespawning) return;
                if (zone is Etape6Vol vol && vol.Flying) { Steer(vol); return; }
                var o = zone.GetOrder(self);
                switch (o.action)
                {
                    case BotAction.MoveTo: Walk(o.point, o.tolerance); break;
                    case BotAction.Stay: Walk(o.point, o.tolerance + 0.3f); break;
                    case BotAction.Board: if (Walk(o.point, 0.5f)) keys.Jump = Press(); break;
                    case BotAction.Power:
                        if (Walk(o.point, o.tolerance)) { Face(o.lookAt); keys.Power = self.Power.IsReady && Press(); }
                        break;
                    case BotAction.Tongue:
                    case BotAction.HoldTongue:
                        if (self.Tongue.IsBusy) break;
                        if (Walk(o.point, o.tolerance)) { Face(o.tongueTarget.AttachPoint); keys.Tongue = Press(); }
                        break;
                }
            }

            void Face(Vector3 at)
            {
                Vector3 d = Vector3.ProjectOnPlane(at - self.Feet, Vector3.up).normalized;
                if (Vector3.Angle(self.transform.forward, d) > 12f) keys.Move = CharacterMotor.WorldToInput(d * 0.3f);
            }

            /// <summary>En vol : vers le prochain anneau de sa couleur ; Caléon appuie sur son pouvoir devant le mur.</summary>
            void Steer(Etape6Vol vol)
            {
                Transform ring = null;
                foreach (Transform t in vol.transform)
                    if (t.gameObject.activeSelf && t.name == "Anneau_" + self.Id && t.position.z > self.Feet.z + 0.5f && (!ring || t.position.z < ring.position.z)) ring = t;
                if (ring)
                {
                    Vector3 d = ring.position - self.Feet - Vector3.up * 0.9f;
                    keys.Move = Vector2.ClampMagnitude(new Vector2(d.x, d.y), 1f);
                }
                if (vol.WallUp) keys.Power = Press();
            }
        }

        static string Status => string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName}{(c.IsHuman ? " (joueur)" : "")} {c.State} {c.Feet:F1} « {c.Bot.Status} »"));

        static IEnumerator Stage(int index, int who, float timeout, System.Action<PuzzleZone, float, Enfant, ChameleonCharacter> each)
        {
            yield return TestKit.TvScreen();
            SceneManager.LoadScene("Niveau04_Archipel");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(index, true);
            yield return null;
            var hero = ChameleonCharacter.Find((CharacterId)who);
            var child = new Enfant(hero);
            var zone = dir.zones[index];
            Time.timeScale = 2f;
            float start = Time.time;
            int falls = 0;
            float nextLine = 0f;
            void Fell(ChameleonCharacter c) => falls++;
            GameEvents.CharacterFell += Fell;
            while (!zone.IsComplete && Time.time - start < timeout)
            {
                each(zone, Time.time - start, child, hero);
                if (zone is Etape4Moutons herd && Time.time > nextLine && Time.time - start < 90f) { nextLine = Time.time + 4f; var o = zone.GetOrder(hero); Debug.Log($"ARCHIPEL TROUPEAU {Time.time - start:0} s : rentrés {herd.Done}, cachés {herd.Hidden}, {hero.DisplayName} {hero.State} {hero.Feet:F1} va {o.action} {o.point:F1} « {o.note} », touche {child.keys.Move:F2}, moutons {string.Join(" ", herd.sheep.Select(s => $"{s.State}{s.transform.position:F1}"))}"); }
                if (zone is Etape3Contrepoids balance && Time.time > nextLine && Time.time - start < 60f) { nextLine = Time.time + 4f; Debug.Log($"ARCHIPEL BALANCE {Time.time - start:0} s : {balance.Report} — {Status}"); }
                yield return null;
            }
            Time.timeScale = 1f;
            GameEvents.CharacterFell -= Fell;
            string extra = zone is Etape6Vol v ? $", anneaux {v.Passed}" : "";
            Debug.Log($"ARCHIPEL JOUEUR {hero.DisplayName} étape {index + 1} : {(zone.IsComplete ? "réussie" : "ÉCHEC")} en {Time.time - start:0} s, chutes {falls}{extra} — {Status}");
            Assert.IsTrue(zone.IsComplete, $"étape {index + 1} avec {hero.DisplayName} au clavier : {Status}");
        }

        [UnityTest] public IEnumerator Un_joueur_et_trois_bots([Values(0, 1, 2, 3, 4, 5, 6)] int etape, [Values(0, 1, 2, 3)] int qui)
        {
            yield return Stage(etape, qui, 240f, (z, t, child, c) => child.Play(z));
        }

        /// <summary>Toute la map avec un vrai clavier branché au jeu : seules des touches sont enfoncées (ZQSD, Espace, E, F, Maj), huit directions, trois bots.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Partie_entiere_aux_touches([Values(0, 1, 2, 3)] int qui)
        {
            yield return TestKit.TvScreen();
            SceneManager.LoadScene("Niveau04_Archipel");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            var hero = ChameleonCharacter.Find((CharacterId)qui);
            var child = new Enfant(hero);
            var background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var board = InputSystem.AddDevice<Keyboard>();
            board.MakeCurrent();
            hero.SetHumanInput(new KeyboardInputSource(0));
            int falls = 0, presses = 0, at = -1;
            void Fell(ChameleonCharacter c) => falls++;
            GameEvents.CharacterFell += Fell;
            Time.timeScale = 2f;
            float start = Time.time, push = 0f;
            var before = new HashSet<Key>();
            try
            {
                while (!dir.LevelFinished && Time.time - start < 900f)
                {
                    if (dir.CurrentIndex != at) { at = dir.CurrentIndex; Debug.Log($"ARCHIPEL TOUCHES {hero.DisplayName} étape {at + 1} à {Time.time - start:0} s"); }
                    child.Play(dir.zones[dir.CurrentIndex]);
                    var down = new HashSet<Key>();
                    Vector2 m = child.keys.Move;
                    push = m.magnitude < 0.1f ? 0f : push + Mathf.Min(1f, m.magnitude);                // une touche est enfoncée ou non : un petit pas se fait par petits coups
                    if (push >= 1f)
                    {
                        push -= 1f;
                        m.Normalize();
                        if (m.x > 0.38f) down.Add(Key.D); else if (m.x < -0.38f) down.Add(Key.Q);
                        if (m.y > 0.38f) down.Add(Key.Z); else if (m.y < -0.38f) down.Add(Key.S);
                    }
                    if (child.keys.Jump) down.Add(Key.Space);
                    if (child.keys.Tongue) down.Add(Key.E);
                    if (child.keys.Power) down.Add(Key.F);
                    if (child.keys.Camouflage) down.Add(Key.LeftShift);
                    presses += down.Count(k => !before.Contains(k));
                    before = down;
                    InputSystem.QueueStateEvent(board, new KeyboardState(down.ToArray()));
                    yield return null;
                }
            }
            finally
            {
                Time.timeScale = 1f;
                GameEvents.CharacterFell -= Fell;
                InputSystem.RemoveDevice(board);
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = editor;
            }
            Debug.Log($"ARCHIPEL TOUCHES {hero.DisplayName} : {(dir.LevelFinished ? "finie" : "ÉCHEC")} en {Time.time - start:0} s, {presses} appuis, chutes {falls}");
            Assert.Greater(presses, 50, "les touches commandent vraiment le caméléon");
            Assert.IsTrue(dir.LevelFinished, $"arrêtée à l'étape {dir.CurrentIndex + 1} : {Status}");
        }

        /// <summary>Deux enfants : l'un joue, l'autre est distrait et ne touche à rien. Le pilote automatique du jeu prend le relais, l'étape se termine.</summary>
        [UnityTest] public IEnumerator Un_joueur_distrait([Values(0, 1, 2, 3, 4, 5, 6)] int etape, [Values(0, 2)] int distrait)
        {
            ProgrammableInputSource idle = null;
            yield return Stage(etape, (distrait + 1) % 4, 300f, (z, t, child, c) =>
            {
                if (idle == null) { idle = new ProgrammableInputSource(ControllerKind.Keyboard); ChameleonCharacter.Find((CharacterId)distrait).SetHumanInput(idle); }
                child.Play(z);
            });
        }

        /// <summary>Le joueur s'en va au bout de quelques secondes (téléphone éteint) : un bot reprend sa place, l'étape se termine.</summary>
        [UnityTest] public IEnumerator Un_joueur_s_en_va([Values(0, 1, 2, 3, 4, 5, 6)] int etape)
        {
            yield return Stage(etape, etape % 4, 260f, (z, t, child, c) =>
            {
                if (t < 6f) child.Play(z);
                else if (c.HumanInput != null) { child.keys.Clear(); c.SetHumanInput(null); }
            });
        }
    }
}
