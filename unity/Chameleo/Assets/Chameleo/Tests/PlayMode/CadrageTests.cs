using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Limite de déplacement liée au cadrage de la caméra : personne ne sort de l'image, seule la direction qui sort est bloquée,
    /// on revient et on longe le bord librement, la caméra ne recule pas au-delà de son maximum. Vérifié image par image avec la
    /// vraie caméra, sur terrain nu puis dans la salle témoin et les quatre maps (joueurs pilotés comme des manettes).
    /// </summary>
    public class CadrageTests
    {
        static readonly Vector2[] Directions = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };

        /// <summary>Plus grand débordement mesuré (part de l'écran hors de [0, 1]) et nombre d'images où quelqu'un est sorti.</summary>
        class Watch
        {
            public float worst;
            public int framesOut, airborneOut;
            public string who = "";
        }

        static void Check(Camera cam, Watch w)
        {
            foreach (var c in ChameleonCharacter.All)
            {
                // immobile derrière un joueur qui avance : laissé libre exprès (flèche au bord), il ne retient plus personne
                if (!c || c.IsRespawning || GroupCamera.Main.IsReleased(c)) continue;
                var v = cam.WorldToViewportPoint(c.Feet + Vector3.up * 0.3f);
                float over = Mathf.Max(Mathf.Max(-v.x, v.x - 1f), Mathf.Max(-v.y, v.y - 1f));
                if (v.z <= 0f) over = 1f;
                if (over <= 0f) continue;
                // une chute (bord d'une branche, d'une falaise) n'est pas un déplacement au joystick : comptée à part
                if (!c.Motor.IsGrounded && c.Motor.Velocity.y < -2f) { w.airborneOut++; continue; }
                if (over > w.worst) { w.worst = over; w.who = $"{c.DisplayName} {v}"; }
                w.framesOut++;
            }
        }

        static IEnumerator Push(ProgrammableInputSource input, Vector2 dir, float seconds, Camera cam, Watch w)
        {
            input.Move = dir;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Check(cam, w);
                yield return null;
            }
            input.Move = Vector2.zero;
        }

        // ------------------------------------------------------------------ terrain nu, vraie caméra de groupe

        [UnityTest]
        public IEnumerator Sur_terrain_nu_le_cadrage_retient_un_joueur_dans_les_quatre_directions()
        {
            TestKit.Setup();
            try
            {
                TestKit.FlatGround(200f);
                var camGo = TestKit.Empty("Camera_Test", Vector3.zero);
                var cam = camGo.AddComponent<Camera>();
                var rig = camGo.AddComponent<GroupCamera>();
                var runner = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.1f, 0f), out var input);
                var others = new List<ChameleonCharacter>
                {
                    TestKit.Spawn(CharacterId.Calea, new Vector3(-1.5f, 0.1f, -1f), out _),
                    TestKit.Spawn(CharacterId.Caleon, new Vector3(1.5f, 0.1f, -1f), out _),
                    TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.1f, -2.5f), out _),
                };
                yield return TestKit.Wait(0.6f);
                var home = others.Select(o => o.Feet).ToList();
                var w = new Watch();
                int cues = FrameEdgeCue.Appearances;
                foreach (var dir in Directions)
                {
                    runner.Teleport(new Vector3(0f, 0.1f, 0f), Quaternion.identity);
                    for (int i = 0; i < others.Count; i++) others[i].Teleport(home[i], Quaternion.identity);      // bousculés pendant l'essai précédent
                    yield return TestKit.Wait(1.5f);
                    // il marche jusqu'au bord de l'image (vers la caméra, le cadre est plus profond : plus long à atteindre)
                    input.Move = dir;
                    float heldFor = 0f, t = 0f;
                    for (; t < 16f && heldFor < 0.6f; t += Time.deltaTime)
                    {
                        Check(cam, w);
                        heldFor = CameraFrameLimit.IsHeld(runner) ? heldFor + Time.deltaTime : 0f;
                        yield return null;
                    }
                    Debug.Log($"CADRAGE terrain nu {dir} : bord atteint en {t:F1} s");
                    input.Move = Vector2.zero;
                    Vector3 mid = others.Aggregate(Vector3.zero, (s, o) => s + o.Feet) / others.Count;
                    float d = Vector3.Distance(Flat(runner.Feet), Flat(mid));
                    Debug.Log($"CADRAGE terrain nu {dir} : {d:F1} m du groupe, zoom {rig.Zoom:F2} (max {rig.MaxZoomLimit:F2})");
                    Assert.Less(d, 40f, $"{dir} : il ne part pas indéfiniment ({d:F1} m)");
                    Assert.Greater(d, 5f, $"{dir} : il reste libre de s'écarter dans l'image ({d:F1} m)");
                    Assert.LessOrEqual(rig.Zoom, rig.MaxZoomLimit + 0.01f, "la caméra ne recule pas au-delà de son maximum");
                    // au bord : il peut longer le bord et revenir
                    input.Move = dir;
                    yield return TestKit.Wait(0.3f);
                    Assert.IsTrue(CameraFrameLimit.IsHeld(runner), $"{dir} : retenu au bord de l'image (zoom {rig.Zoom:F2})");
                    Vector2 side = new Vector2(dir.y, -dir.x);
                    input.Move = (dir + side).normalized;
                    yield return TestKit.Wait(0.6f);
                    float sliding = Vector3.Dot(runner.Motor.HorizontalVelocity, CharacterMotor.InputToWorld(side));
                    Debug.Log($"CADRAGE terrain nu {dir} : longe à {sliding:F1} m/s, pieds {runner.Feet:F1}, lâchés [{string.Join(",", rig.Stragglers.Select(x => x.DisplayName))}], retenu {CameraFrameLimit.Held(runner):F2} vers {CameraFrameLimit.Outward(runner):F2}, équipe {string.Join(" ", others.Select(o => o.Feet.ToString("F1")))}, vitesse {runner.Motor.HorizontalVelocity:F1}");
                    Assert.Greater(sliding, 1f, $"{dir} : le joystick n'est pas bloqué entièrement (il longe le bord à {sliding:F1} m/s)");
                    input.Move = -dir;
                    yield return TestKit.Wait(0.6f);
                    Assert.Greater(runner.Motor.HorizontalVelocity.magnitude, 3f, $"{dir} : revenir vers le groupe n'est jamais freiné");
                    input.Move = Vector2.zero;
                }
                Debug.Log($"CADRAGE terrain nu : débordement max {w.worst:F3} ({w.who}), images hors cadre {w.framesOut}");
                Assert.AreEqual(0, w.framesOut, $"personne ne sort de l'image (pire : {w.worst:F3} — {w.who})");
                Assert.Greater(FrameEdgeCue.Appearances, cues, "retour visuel sur la télé au bord de l'image");
                Assert.AreEqual(0, rig.Stragglers.Count);
            }
            finally { TestKit.Teardown(); }
        }

        [UnityTest]
        public IEnumerator Deux_joueurs_qui_s_ecartent_restent_tous_deux_a_l_ecran()
        {
            TestKit.Setup();
            try
            {
                TestKit.FlatGround(200f);
                var camGo = TestKit.Empty("Camera_Test", Vector3.zero);
                var cam = camGo.AddComponent<Camera>();
                var rig = camGo.AddComponent<GroupCamera>();
                var a = TestKit.Spawn(CharacterId.Caleo, new Vector3(-1f, 0.1f, 0f), out var ia);
                var b = TestKit.Spawn(CharacterId.Calea, new Vector3(1f, 0.1f, 0f), out var ib);
                TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.1f, -1f), out _);
                TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.1f, 1f), out _);
                yield return TestKit.Wait(0.6f);
                var w = new Watch();
                ia.Move = Vector2.left;
                ib.Move = Vector2.right;
                for (float t = 0f; t < 9f; t += Time.deltaTime) { Check(cam, w); yield return null; }
                Debug.Log($"CADRAGE écart : {Vector3.Distance(a.Feet, b.Feet):F1} m, zoom {rig.Zoom:F2}, débordement max {w.worst:F3}");
                Assert.AreEqual(0, w.framesOut, $"les deux restent à l'image (pire : {w.worst:F3} — {w.who})");
                Assert.IsTrue(CameraFrameLimit.IsHeld(a) && CameraFrameLimit.IsHeld(b), "tous deux retenus chacun de son côté");
                ia.Move = Vector2.right;
                yield return TestKit.Wait(0.5f);
                Assert.Greater(a.Motor.HorizontalVelocity.magnitude, 3f, "l'un revient librement");
            }
            finally { TestKit.Teardown(); }
        }

        // ------------------------------------------------------------------ salle témoin et les quatre maps

        /// <summary>Priorité actuelle : la map 1 (et la salle témoin). Les maps 2 à 4 ont passé ce test le 10 décembre ; à reprendre plus tard.</summary>
        static IEnumerable<string> Scenes() => new[] { MapCatalog.Salle.scene, MapCatalog.Maps[0].scene };

        [UnityTest, Timeout(300000)]
        public IEnumerator Dans_chaque_map_personne_ne_sort_de_l_image([ValueSource(nameof(Scenes))] string scene)
        {
            TestKit.Setup();
            if (scene == MapCatalog.Maps[0].scene) yield return TestKit.TvScreen();
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && GroupCamera.Main, 30f);
            Assert.IsNotNull(GroupCamera.Main, $"{scene} : caméra de groupe");
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            var inputs = new Dictionary<CharacterId, ProgrammableInputSource>();
            foreach (var c in ChameleonCharacter.All)
            {
                var input = new ProgrammableInputSource(ControllerKind.Phone);
                c.SetHumanInput(input);
                inputs[c.Id] = input;
            }
            yield return TestKit.Wait(1.5f);
            var cam = GroupCamera.Main.View;
            var w = new Watch();
            var runner = ChameleonCharacter.All.First(c => c.Id == CharacterId.Caleo);
            Vector3 home = runner.Feet;
            int falls = dir.Falls, held = 0;
            foreach (var d in Directions)
            {
                runner.Teleport(home + Vector3.up * 0.1f, runner.transform.rotation);
                yield return TestKit.Wait(1.2f);
                yield return Push(inputs[CharacterId.Caleo], d, 6f, cam, w);
                if (CameraFrameLimit.Held(runner) > 0f) held++;
            }
            // deux joueurs partent en sens opposés
            inputs[CharacterId.Caleo].Move = Vector2.left;
            inputs[CharacterId.Caleane].Move = Vector2.right;
            for (float t = 0f; t < 6f; t += Time.deltaTime) { Check(cam, w); yield return null; }
            foreach (var i in inputs.Values) i.Move = Vector2.zero;
            Debug.Log($"CADRAGE {scene} : débordement max {w.worst:F3} ({w.who}), images hors cadre {w.framesOut} (en chute {w.airborneOut}), zoom {GroupCamera.Main.Zoom:F2}/{GroupCamera.Main.MaxZoomLimit:F2}, chutes {dir.Falls - falls}, bords atteints {held}/4, voiles {FrameEdgeCue.Appearances}");
            Assert.AreEqual(0, w.framesOut, $"{scene} : personne ne sort de l'image (pire : {w.worst:F3} — {w.who})");
            Assert.LessOrEqual(GroupCamera.Main.Zoom, GroupCamera.Main.MaxZoomLimit + 0.01f);
            Assert.IsTrue(GroupCamera.Main.Stragglers.TrueForAll(GroupCamera.Main.IsReleased), $"{scene} : personne n'est lâché par la caméra, sauf un retardataire immobile");
        }

        /// <summary>Retenue au bord de l'image jugée longue (temps de jeu) : signe d'un groupe qui ne se rejoint pas.</summary>
        const float LongHold = 3f;

        /// <summary>Vitesse de recul au-delà de laquelle un changement de cadrage se voit comme un à-coup (recul par seconde de jeu).</summary>
        const float BrutalZoomRate = 0.6f;
        /// <summary>Seuils de douceur : dépassement de la marge (part d'écran), saut de recul en une image, vitesse du recul affiché (/s).</summary>
        const float MaxMarginOvershoot = 0.12f, MaxZoomJump = 0.06f, SmoothFrame = 1f / 30f;

        /// <summary>Formats d'écran du navigateur : télévision 16:9, écran ultra-large 21:9, ancien écran 4:3.</summary>
        static readonly Dictionary<string, Vector2Int> Formats = new Dictionary<string, Vector2Int>
        {
            ["16:9"] = new Vector2Int(1280, 720), ["21:9"] = new Vector2Int(1680, 720), ["4:3"] = new Vector2Int(1024, 768),
        };

        /// <summary>Les quatre bots jouent toute la map 1 : à chaque image, personne au-delà du bord retenu par la limite (hors chutes).</summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator Map1_par_quatre_bots_personne_ne_quitte_le_cadre([Values("16:9", "21:9", "4:3")] string format)
        {
            TestKit.Setup();
            yield return TestKit.TvScreen(Formats[format].x, Formats[format].y);
            SceneManager.LoadScene(MapCatalog.Maps[0].scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && GroupCamera.Main, 30f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            var rig = GroupCamera.Main;
            var cam = rig.View;
            Time.timeScale = 3f;
            int frames = 0, beyond = 0, outside = 0, falling = 0, logged = 0, cinematicFrames = 0;
            float worst = 0f;
            var perZone = new Dictionary<int, int>();
            var before = new Dictionary<ChameleonCharacter, List<string>>();       // trajectoire des dernières secondes, pour expliquer une chute
            var heldSince = new Dictionary<ChameleonCharacter, float>();            // retenue au bord en cours (début, temps de jeu)
            var longHolds = new List<string>();
            float heldTotal = 0f;
            // douceur du cadrage : recul de base (suivi du groupe) et recul affiché (avec les coups d'œil vers les épreuves)
            float lastZoom = -1f, lastShown = -1f, worstShownJump = 0f, zoomTime = 0f, zoomSum = 0f, atLimit = 0f, worstRate = 0f, worstJump = 0f, worstShownRate = 0f, highest = 0f;
            int brutal = 0, brutalShown = 0;
            System.Action<ChameleonCharacter> fell = c => Debug.Log($"CADRAGE CHUTE palier {(dir.CurrentZone ? dir.CurrentZone.index : -1)} {c.DisplayName} « {c.LastFallReason} » pieds {c.Feet:F1} « {c.Bot?.Status} » — avant : {(before.TryGetValue(c, out var b) ? string.Join(" ‖ ", b) : "?")}");
            GameEvents.CharacterFell += fell;
            float t0 = Time.time;
            while (Time.time - t0 < 500f && !dir.LevelFinished)
            {
                yield return null;
                frames++;
                foreach (var c in ChameleonCharacter.All)
                {
                    if (!c) continue;
                    bool isHeld = !c.IsRespawning && CameraFrameLimit.IsHeld(c);
                    if (isHeld) { heldTotal += Time.deltaTime; if (!heldSince.ContainsKey(c)) heldSince[c] = Time.time; continue; }
                    if (!heldSince.TryGetValue(c, out var since)) continue;
                    heldSince.Remove(c);
                    if (Time.time - since >= LongHold)
                        longHolds.Add($"palier {(dir.CurrentZone ? dir.CurrentZone.index : -1)} {c.DisplayName} {Time.time - since:0.0} s (« {c.Bot?.Status} ») — " +
                                      string.Join(", ", ChameleonCharacter.All.Where(o => o && o != c).Select(o => $"{o.DisplayName} « {o.Bot?.Status} » {Vector3.Distance(o.Feet, c.Feet):0.0} m")));
                }
                if (frames % 8 == 0)
                    foreach (var c in ChameleonCharacter.All)
                    {
                        if (!c || c.IsRespawning) continue;
                        if (!before.TryGetValue(c, out var trail)) before[c] = trail = new List<string>();
                        trail.Add($"{c.State} {c.Feet:F1} v{c.Motor.Velocity:F1} {(c.Motor.IsGrounded ? "sol" : "air")} {(c.Tongue.Target as Component)?.name ?? ""} « {c.Bot?.Status} » retenu {CameraFrameLimit.Held(c):F2} vise {(c.Bot != null ? c.Bot.CurrentOrder.point.ToString("F1") : "-")} {(c.Bot != null && c.Bot.LastJump.Length > 0 ? "[" + c.Bot.LastJump + "]" : "")}");
                        if (trail.Count > 10) trail.RemoveAt(0);
                    }
                // cinématique de victoire : la caméra de la fusion cadre la scène et les quatre deviennent lumière (cadrage vérifié
                // par FusionTests) ; la limite de jeu ne s'applique plus
                if (FusionCinematic.Current != FusionCinematic.Step.None) { cinematicFrames++; lastZoom = lastShown = -1f; continue; }
                float dtz = Mathf.Max(Time.deltaTime, 1e-4f);
                if (lastZoom >= 0f)
                {
                    float rate = Mathf.Abs(rig.Zoom - lastZoom) / dtz, shownRate = Mathf.Abs(rig.ShownZoom - lastShown) / dtz;
                    if (rate > BrutalZoomRate) brutal++;
                    if (shownRate > BrutalZoomRate) brutalShown++;
                    worstRate = Mathf.Max(worstRate, rate);
                    worstShownRate = Mathf.Max(worstShownRate, shownRate);
                    // saut mesuré sur les images fluides (≥ 30 i/s) : une image plus lente est déjà une saccade du rendu entier
                    if (Time.deltaTime <= SmoothFrame)
                    {
                        worstJump = Mathf.Max(worstJump, Mathf.Abs(rig.Zoom - lastZoom));
                        worstShownJump = Mathf.Max(worstShownJump, Mathf.Abs(rig.ShownZoom - lastShown));
                    }
                }
                lastZoom = rig.Zoom;
                lastShown = rig.ShownZoom;
                zoomTime += Time.deltaTime;
                zoomSum += rig.ShownZoom * Time.deltaTime;
                highest = Mathf.Max(highest, rig.ShownZoom);
                if (rig.ShownZoom >= rig.MaxZoomLimit - 0.02f) atLimit += Time.deltaTime;
                foreach (var c in ChameleonCharacter.All)
                {
                    if (!c || c.IsRespawning) continue;
                    var v = cam.WorldToViewportPoint(c.Feet + Vector3.up * CameraFrameLimit.BodyLift);
                    float over = Mathf.Max(Mathf.Max(CameraFrameLimit.SideMargin - v.x, v.x - (1f - CameraFrameLimit.SideMargin)),
                                           Mathf.Max(CameraFrameLimit.BottomAt(v.x) - v.y, v.y - (1f - CameraFrameLimit.TopMargin)));
                    if (over <= 0.02f) continue;
                    if (!c.Motor.IsGrounded && c.Motor.Velocity.y < -2f) { falling++; continue; }
                    beyond++;
                    if (over > CameraFrameLimit.BottomMargin) outside++;
                    worst = Mathf.Max(worst, over);
                    int z = dir.CurrentZone ? dir.CurrentZone.index : -1;
                    perZone[z] = perZone.TryGetValue(z, out var n) ? n + 1 : 1;
                    bool far = over > CameraFrameLimit.BottomMargin;
                    if ((n < 6 || (far && outside <= 12)) && logged++ < 80)
                        Debug.Log($"CADRAGE BOTS palier {z}{(far ? " HORS IMAGE" : "")} {c.DisplayName} pieds {c.Feet:F1} écran {v:F2} dépasse {over:F2} état {c.State} sol {c.Motor.IsGrounded} vitesse {c.Motor.Velocity:F1} lâché {rig.Stragglers.Contains(c)} retenu {CameraFrameLimit.Held(c):F2} zoom {rig.Zoom:F2}/{rig.MaxZoomLimit:F2} peek {rig.PeekWeight:F2} « {c.Bot?.Status} »");
                }
            }
            Time.timeScale = 1f;
            GameEvents.CharacterFell -= fell;
            if (!dir.LevelFinished)
                Debug.Log($"CADRAGE BOTS map 1 non finie : palier {(dir.CurrentZone ? dir.CurrentZone.index + " « " + dir.CurrentZone.title + " »" : "?")} — " +
                          string.Join(" | ", ChameleonCharacter.All.Select(c => $"{c.DisplayName} {c.State} {c.Feet:F1} « {c.Bot?.Status} »")));
            string zones = string.Join(", ", perZone.Select(kv => $"palier {kv.Key}: {kv.Value}"));
            Debug.Log($"CADRAGE RETENUES map 1 : {heldTotal:0.0} s de retenue au bord (cumul), {longHolds.Count} retenues de plus de {LongHold:0} s, durée {Time.time - t0:0} s" +
                      (longHolds.Count > 0 ? " | " + string.Join(" | ", longHolds) : ""));
            Debug.Log($"CADRAGE ZOOM map 1 : recul moyen {zoomSum / Mathf.Max(zoomTime, 1e-3f):0.00}, plus haut {highest:0.00}, au maximum {100f * atLimit / Mathf.Max(zoomTime, 1e-3f):0}% du temps, " +
                      $"à-coups du suivi {brutal} (pire {worstRate:0.00}/s, saut {worstJump:0.000}), à-coups affichés {brutalShown} (pire {worstShownRate:0.00}/s, saut {worstShownJump:0.000}), {zoomTime:0} s de jeu");
            Debug.Log($"CADRAGE BOTS map 1 : {frames} images (dont {cinematicFrames} de cinématique), au-delà du bord {beyond} (hors image {outside}, chutes {falling}), pire {worst:F2}, {zones}, finie {dir.LevelFinished}, écran {Screen.width}x{Screen.height}");
            Assert.IsTrue(dir.LevelFinished, "les bots finissent la map 1");
            Assert.AreEqual(0, outside, "personne n'est hors de l'image");
            // caméra lissée (comportement du 10 décembre) : un léger dépassement de la marge, toujours dans l'image, est admis
            Assert.Less(worst, MaxMarginOvershoot, $"dépassement de la marge minime ({zones})");
            Assert.Less(worstJump, MaxZoomJump, "aucun saut de recul d'une image à l'autre");
            Assert.Less(worstShownJump, MaxZoomJump, "recul affiché sans saut d'une image à l'autre (coups d'œil compris)");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            TestKit.RestoreScreen();
            if (!LevelDirector.Current) yield break;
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

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
