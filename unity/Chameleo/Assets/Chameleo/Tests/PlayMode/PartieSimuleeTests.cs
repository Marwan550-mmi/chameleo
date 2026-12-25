using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Maps 1 à 3 jouées en entier par des joueurs simulés, comptés comme humains par le jeu (caméra, attente des bots, indices).
    /// Ils savent où aller, mais s'arrêtent pour regarder à chaque nouveau palier. Cela relève où l'on est retenu au bord de l'image,
    /// hors de l'écran ou sans avancer ; cela ne dit pas si de vraies personnes comprennent ou s'amusent.
    /// </summary>
    public class PartieSimuleeTests
    {
        /// <summary>
        /// Mêmes gestes qu'un bot, mais compté comme un joueur. Pendant qu'il choisit son geste, les joueurs simulés passent pour des bots :
        /// sinon personne ne tiendrait les fleurs ni les dalles (le jeu laisse ces rôles aux vraies personnes, qui comprennent l'épreuve).
        /// </summary>
        class SimulatedPlayer : ICharacterInputSource
        {
            readonly ChameleonCharacter self;
            public float lookUntil;
            public SimulatedPlayer(ChameleonCharacter c) { self = c; }
            static bool choosing;
            public bool IsActive => !choosing;
            public ControllerKind Kind => ControllerKind.Scripted;
            public string Label => "Joueur simulé";
            public CharacterInputFrame Read()
            {
                choosing = true;
                try { self.Bot.Think(Time.deltaTime); } finally { choosing = false; }
                if (ChameleonCharacter.All.Count(c => c.IsHuman) == 1) PlayTheGuardianAlone();
                if (Time.time < lookUntil && self.State == CharacterState.Normal && self.Motor.IsGrounded) self.BotInput.Clear();
                return self.BotInput.Read();
            }

            /// <summary>
            /// Gardien de la map 1 : un joueur seul marche sur les quatre pierres, pas seulement sur celle de sa couleur (les bots le laissent
            /// jouer). Il longe la rangée côté caméra, puis monte sur la pierre du signe attendu.
            /// </summary>
            void PlayTheGuardianAlone()
            {
                var memory = LevelDirector.Current && LevelDirector.Current.CurrentZone ? LevelDirector.Current.CurrentZone.GetComponentInChildren<Level01.GuardianMemory>() : null;
                if (!memory || memory.IsSolved || memory.stones.Length == 0 || !self.Motor.IsGrounded) return;
                var next = memory.NextStone;
                float lane = memory.stones[0].transform.position.x + 1.6f;
                var on = memory.stones.FirstOrDefault(s => s != next && s.Contains(self, 0.3f));
                Vector3 to = self.Feet;
                if (on) to.x = lane;
                else if (next && Mathf.Abs(self.Feet.z - next.transform.position.z) < 0.25f) to = next.transform.position;
                else if (next) to = new Vector3(lane, self.Feet.y, next.transform.position.z);
                Vector3 d = to - self.Feet;
                d.y = 0f;
                self.BotInput.Clear();
                if (d.magnitude > 0.12f) self.BotInput.Move = CharacterMotor.WorldToInput(d.normalized);
            }
        }

        class Track { public float held, heldMax, outside, outsideMax, still, stillMax; public string heldAt = "", outsideAt = "", stillAt = ""; }

        const float HeldMax = 4f, OutsideMax = 4f, Speed = 2f;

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
        }

        static void Count(bool on, ref float run, ref float max, ref string at, System.Func<string> where)
        {
            run = on ? run + Time.deltaTime : 0f;
            if (run <= max) return;
            max = run;
            if (run > 1.5f) at = where();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Partie_entiere([Values("Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere")] string scene, [Values(1, 4)] int joueurs)
        {
            yield return TestKit.TvScreen();
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 30f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            var players = new Dictionary<ChameleonCharacter, SimulatedPlayer>();
            var tracks = new Dictionary<ChameleonCharacter, Track>();
            foreach (var c in ChameleonCharacter.All.OrderBy(c => c.Id).Take(joueurs))
            {
                c.SetHumanInput(players[c] = new SimulatedPlayer(c));
                tracks[c] = new Track();
            }
            var log = new StringBuilder();
            var falls = new StringBuilder();
            void Fell(ChameleonCharacter c) => falls.Append($"\nPARTIE   chute : {c.Id} {(c.IsHuman ? "joueur" : "bot")} palier {dir.CurrentIndex + 1} en {c.Feet:0.0} « {c.Bot.Status} »");
            GameEvents.CharacterFell += Fell;
            int zone = -1;
            float zoneStart = Time.time, start = Time.time;
            Time.timeScale = Speed;
            while (!dir.LevelFinished && Time.time - start < 600f && Time.time - zoneStart < 150f)
            {
                if (dir.CurrentIndex != zone)
                {
                    if (zone >= 0) log.Append($" p{zone + 1}:{Time.time - zoneStart:0}s");
                    zone = dir.CurrentIndex;
                    zoneStart = Time.time;
                    int k = 0;
                    foreach (var p in players.Values) p.lookUntil = Time.time + 1.5f + 1.2f * k++;      // chacun regarde un peu, pas aussi longtemps
                }
                yield return null;
                var cam = GroupCamera.Main ? GroupCamera.Main.View : null;
                foreach (var kv in tracks)
                {
                    var c = kv.Key; var t = kv.Value;
                    bool free = c.State == CharacterState.Normal && !c.IsRespawning && !c.InputLocked;
                    string Where() => $"palier {dir.CurrentIndex + 1} en {c.Feet:0} « {c.Bot.Status} » ; " + string.Join(", ", ChameleonCharacter.All.Where(o => o != c)
                        .Select(o => $"{o.Id} {o.Feet:0} v{o.Motor.HorizontalVelocity.magnitude:0.0}{(GroupCamera.Main.IsReleased(o) ? " libéré" : "")}{(o.IsHuman ? " joueur" : "")} « {o.Bot.Status} »"));
                    Count(free && CameraFrameLimit.IsHeld(c), ref t.held, ref t.heldMax, ref t.heldAt, Where);
                    var v = cam ? cam.WorldToViewportPoint(c.Feet + Vector3.up * 0.4f) : new Vector3(0.5f, 0.5f, 1f);
                    Count(free && (v.z < 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f), ref t.outside, ref t.outsideMax, ref t.outsideAt, Where);
                    Count(free && c.Bot.CurrentOrder.action == BotAction.MoveTo && c.Motor.HorizontalVelocity.magnitude < 0.2f && Time.time > players[c].lookUntil,
                          ref t.still, ref t.stillMax, ref t.stillAt, Where);
                }
            }
            Time.timeScale = 1f;
            GameEvents.CharacterFell -= Fell;
            log.Append(falls);
            log.Insert(0, $"PARTIE {scene} {joueurs} joueur(s) : {(dir.LevelFinished ? "terminée" : $"ARRÊTÉE au palier {dir.CurrentIndex + 1}")} en {Time.time - start:0} s, {dir.Falls} chutes ;");
            foreach (var kv in tracks)
            {
                var t = kv.Value;
                log.Append($"\nPARTIE   {kv.Key.Id} retenu {t.heldMax:0.0} s [{t.heldAt}]\nPARTIE   {kv.Key.Id} hors image {t.outsideMax:0.0} s [{t.outsideAt}]\nPARTIE   {kv.Key.Id} immobile {t.stillMax:0.0} s [{t.stillAt}]");
            }
            if (!dir.LevelFinished) foreach (var c in ChameleonCharacter.All) log.Append($"\nPARTIE   fin : {c.Id} {(c.IsHuman ? "joueur" : "bot")} en {c.Feet:0.0} {c.State} « {c.Bot.Status} »");
            Debug.Log(log);
            Assert.IsTrue(dir.LevelFinished, $"la map se termine (palier {dir.CurrentIndex + 1})");
            foreach (var kv in tracks)
            {
                Assert.Less(kv.Value.heldMax, HeldMax, $"{kv.Key.Id} retenu au bord de l'image : {kv.Value.heldAt}");
                Assert.Less(kv.Value.outsideMax, OutsideMax, $"{kv.Key.Id} hors de l'image : {kv.Value.outsideAt}");
            }
        }
    }
}
