using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Chameleo.Level02;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Map 2, palier 4, après l'essai du 24/12/2026 : des serpents seulement en bas, qui préviennent avant d'attaquer, et une image
    /// qui s'élargit en douceur quand un joueur est renvoyé au départ pendant que les trois autres sont en haut.
    /// </summary>
    public class SerpentsTests
    {
        const string Dossier = "Logs/Serpents";
        static readonly Dictionary<string, Vector2Int> Formats = new Dictionary<string, Vector2Int>
        {
            ["16:9"] = new Vector2Int(1280, 720), ["21:9"] = new Vector2Int(1680, 720), ["4:3"] = new Vector2Int(1024, 768),
        };

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TestKit.RestoreScreen();
            Time.timeScale = 1f;
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
            TestKit.Teardown();
        }

        static IEnumerator Load(string format = "16:9")
        {
            TestKit.Setup();
            yield return TestKit.TvScreen(Formats[format].x, Formats[format].y);
            SceneManager.LoadScene("Niveau02_ChutesEmeraude");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && HUD.Current, 30f);
            LevelDirector.Current.autoTransition = false;
            LevelDirector.Current.JumpToZone(3, true);
            yield return null;
        }

        static Palier4Serpents Zone => (Palier4Serpents)LevelDirector.Current.zones[3];

        static ProgrammableInputSource Play(CharacterId id)
        {
            var input = new ProgrammableInputSource(ControllerKind.Phone);
            ChameleonCharacter.Find(id).SetHumanInput(input);
            return input;
        }

        static IEnumerator Shot(string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            Directory.CreateDirectory(Dossier);
            File.WriteAllBytes($"{Dossier}/{name}.jpg", tex.EncodeToJPG(88));
            Object.Destroy(tex);
        }

        /// <summary>Relevé du passage : où l'on marche, tous les 50 cm (sert à dimensionner les serpents).</summary>
        [UnityTest, Explicit]
        public IEnumerator Releve_du_passage()
        {
            yield return Load();
            var z = Zone;
            var sb = new StringBuilder();
            for (float v = 128f; v >= 98f; v -= 0.5f)
            {
                sb.Append($"{v,6:0.0} ");
                for (float x = -22f; x <= 14f; x += 0.5f)
                {
                    char ch = NavMesh.SamplePosition(new Vector3(x, 7f, v), out var hit, 1.2f, NavMesh.AllAreas) && TestKit.Horizontal(hit.position - new Vector3(x, 7f, v)) < 0.2f ? '.' : '#';
                    for (int i = 0; i < z.path.Length; i++) if (TestKit.Horizontal(z.path[i].position - new Vector3(x, 0f, v)) < 0.36f) ch = (char)('0' + i);
                    foreach (var s in z.snakes) if (s && TestKit.Horizontal(s.transform.position - new Vector3(x, 0f, v)) < 0.36f) ch = 'S';
                    foreach (var p in z.checkpoint.points) if (TestKit.Horizontal(p.position - new Vector3(x, 0f, v)) < 0.36f) ch = 'D';
                    if (TestKit.Horizontal(z.exitPoint.position - new Vector3(x, 0f, v)) < 0.36f) ch = 'X';
                    sb.Append(ch);
                }
                sb.AppendLine();
            }
            Directory.CreateDirectory(Dossier);
            File.WriteAllText($"{Dossier}/passage.txt", sb.ToString());
            Debug.Log($"SERPENTS départ {string.Join(" ", z.checkpoint.points.Select(p => p.position.ToString("F1")))} sortie {z.exitLine.position:F1} {z.exitPoint.position:F1} chemin {string.Join(" ", z.path.Select(p => p.position.ToString("F1")))}");
            foreach (var s in z.snakes)
            {
                var b = s.body[0].bounds;
                foreach (var r in s.body) b.Encapsulate(r.bounds);
                Debug.Log($"SERPENTS corps {s.name} {s.transform.position:F1} taille {b.size:F2}");
            }
        }

        class Mesure
        {
            public float zoomRate, shift, zoomMin = 9f, zoomMax, smallest = 9f, covered, offscreen, seconds, veil = 1f;
            public override string ToString() => $"dézoom au plus {zoomRate:0.00}/s, image déplacée au plus à {shift:0.0} m/s, recul {zoomMin:0.00} → {zoomMax:0.00}, "
                + $"caméléon revenu : {smallest * 100f:0.0} % de la hauteur au plus petit, caché par les portraits {covered:0.0} s, hors de l'image {offscreen:0.0} s sur {seconds:0.0} s, portrait le plus transparent {veil:0.00}";
        }

        /// <summary>Hauteur du caméléon à l'écran (part de l'image).</summary>
        static float Height(Camera cam, ChameleonCharacter c) =>
            cam.WorldToViewportPoint(c.Feet + cam.transform.up * 1.4f).y - cam.WorldToViewportPoint(c.Feet).y;

        static IEnumerator Follow(Mesure m, ChameleonCharacter back, float seconds, System.Func<bool> until = null)
        {
            var rig = GroupCamera.Main;
            var cam = rig.View;
            var past = new Queue<(float t, float zoom, Vector3 focus)>();
            for (float t = 0f; t < seconds && (until == null || !until()); t += Time.deltaTime)
            {
                past.Enqueue((Time.time, rig.ShownZoom, rig.ShownFocus));
                while (past.Count > 1 && Time.time - past.Peek().t > 0.3f) past.Dequeue();
                var old = past.Peek();
                float dt = Time.time - old.t;
                if (!back.IsRespawning && dt > 0.2f)
                {
                    m.zoomRate = Mathf.Max(m.zoomRate, (rig.ShownZoom - old.zoom) / dt);
                    m.shift = Mathf.Max(m.shift, TestKit.Horizontal(rig.ShownFocus - old.focus) / dt);
                }
                m.zoomMin = Mathf.Min(m.zoomMin, rig.ShownZoom);
                m.zoomMax = Mathf.Max(m.zoomMax, rig.ShownZoom);
                m.seconds += Time.deltaTime;
                m.veil = Mathf.Min(m.veil, Veils().Min());
                if (!back.IsRespawning)
                {
                    var v = cam.WorldToViewportPoint(back.Feet + Vector3.up * 0.4f);
                    if (v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) m.offscreen += Time.deltaTime;
                    else
                    {
                        m.smallest = Mathf.Min(m.smallest, Height(cam, back));
                        if (HUD.TeamArea.Contains(new Vector2(v.x, v.y))) m.covered += Time.deltaTime;
                    }
                }
                yield return null;
            }
        }

        /// <summary>Le cas vécu : trois joueurs en haut, le quatrième est renvoyé au départ puis remonte.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator Trois_en_haut_un_renvoye_en_bas([Values("16:9", "21:9", "4:3")] string format)
        {
            yield return Load(format);
            var zone = Zone;
            foreach (var s in zone.snakes) if (s) s.enabled = false;                       // le sujet est l'image, pas la discrétion
            var inputs = Enumerable.Range(0, 4).ToDictionary(i => (CharacterId)i, i => Play((CharacterId)i));
            var back = ChameleonCharacter.Find(CharacterId.Caleane);
            var top = new Vector3(-12.6f, 0f, 118.6f);
            foreach (var c in ChameleonCharacter.All)
            {
                var p = top + Quaternion.Euler(0f, 90f * (int)c.Id, 0f) * Vector3.forward * 0.9f;
                p.y = zone.exitPoint.position.y + 0.3f;
                c.Teleport(p, Quaternion.identity);
                c.Trail.Clear();
            }
            GroupCamera.Main.Snap();
            yield return TestKit.Wait(2.5f);
            string f = format.Replace(":", "x"), etat = System.Environment.GetEnvironmentVariable("CHAMELEO_ETAT") ?? "apres";
            yield return Shot($"{etat}_{f}_0_en_haut");
            float before = Height(GroupCamera.Main.View, back);
            foreach (var c in ChameleonCharacter.All) c.Trail.Clear();
            back.FallAndRespawn("serpent");
            var m = new Mesure();
            yield return Follow(m, back, 1.6f);
            yield return Shot($"{etat}_{f}_1_revenu");
            yield return Follow(m, back, 3f);
            yield return Shot($"{etat}_{f}_2_trois_secondes");
            Debug.Log($"SERPENTS_CAMERA {etat} {format} immobile : avant {before * 100f:0.0} % ; {m}");
            // puis il remonte vers les autres
            int next = 1;
            var walk = new Mesure();
            var points = zone.path.Select(p => p.position).Where(p => p.z < 119f).ToArray();
            float from = Time.time;
            bool Arrived() => TestKit.Horizontal(back.Feet - top) < 3f;
            var routine = Follow(walk, back, 30f, () =>
            {
                if (TestKit.Horizontal(points[next] - back.Feet) < 0.9f && next < points.Length - 1) next++;
                Vector3 d = points[next] - back.Feet;
                d.y = 0f;
                inputs[back.Id].Move = CharacterMotor.WorldToInput(d.normalized);
                return Arrived();
            });
            bool shot = false;
            while (routine.MoveNext())
            {
                if (!shot && Time.time - from > 2f) { shot = true; yield return Shot($"{etat}_{f}_3_il_remonte"); }
                yield return routine.Current;
            }
            inputs[back.Id].Move = Vector2.zero;
            Debug.Log($"SERPENTS_CAMERA {etat} {format} remontée en {Time.time - from:0.0} s ({(Arrived() ? "arrivé" : "BLOQUÉ en " + back.Feet)}) ; {walk}");
            Assert.IsTrue(Arrived(), $"il rejoint les autres (arrêté en {back.Feet})");
            if (etat == "avant") yield break;
            Assert.Less(Mathf.Max(m.zoomRate, walk.zoomRate), 0.5f, "l'image s'élargit en douceur (avant : près de 1 par seconde)");
            Assert.Less(Mathf.Max(m.shift, walk.shift), 4.6f, "elle glisse, sans chute");
            Assert.Less(m.offscreen, 2.7f, "le joueur revenu est vite à l'image");
            Assert.Less(walk.offscreen, 0.1f, "et il y reste pendant qu'il remonte");
            Assert.Greater(Mathf.Min(m.smallest, walk.smallest), 0.05f, "assez grand pour se suivre");
        }

        static float[] Veils()
        {
            var root = HUD.Current ? HUD.Current.Root : null;
            var all = root ? root.GetComponentsInChildren<CanvasGroup>(true).Where(g => g.name.StartsWith("Joueur_")).Select(g => g.alpha).ToArray() : new float[0];
            return all.Length > 0 ? all : new[] { 1f };
        }

        // ------------------------------------------------------------------ les serpents

        const float Haut = 113.4f;                                 // au-dessus du goulot : la partie haute

        /// <summary>Tout le sol où l'on peut aller à pied depuis le départ du palier.</summary>
        static IEnumerable<Vector3> Walkable()
        {
            NavMesh.SamplePosition(Zone.checkpoint.points[0].position, out var from, 2f, NavMesh.AllAreas);
            var way = new NavMeshPath();
            bool Joined(Vector3 p) => NavMesh.CalculatePath(from.position, p, NavMesh.AllAreas, way) && way.status == NavMeshPathStatus.PathComplete;
            for (float v = 98f; v <= 128f; v += 0.5f)
                for (float x = -22f; x <= 14f; x += 0.5f)
                    if (NavMesh.SamplePosition(new Vector3(x, 7f, v), out var hit, 1.2f, NavMesh.AllAreas) && TestKit.Horizontal(hit.position - new Vector3(x, 7f, v)) < 0.2f && Joined(hit.position))
                        yield return hit.position;
        }

        [UnityTest]
        public IEnumerator Deux_serpents_visibles_en_bas_le_haut_la_sortie_et_le_depart_sont_surs()
        {
            yield return Load();
            var z = Zone;
            Assert.AreEqual(2, Object.FindObjectsByType<SnakeSentinel>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, "deux serpents dans toute la map");
            Assert.IsFalse(z.snakes.Any(s => s.hidden), "aucun serpent caché");
            Assert.IsNull((object)z as IPowerRelay, "plus de Caléa puis Caléo sur ce palier");
            Assert.AreEqual(0f, z.CoopSpreadBonus, "plus de recul de caméra propre au gardien");
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;
            yield return TestKit.Wait(0.5f);
            foreach (var s in z.snakes)
            {
                Assert.Less(s.transform.position.z, 112f, "en bas");
                foreach (var p in Walkable().Where(p => p.z > Haut)) Assert.IsFalse(s.CouldReach(p, 0.1f), $"{p} : la partie haute est hors d'atteinte");
                foreach (var p in z.checkpoint.points.Select(p => p.position).Append(z.exitPoint.position)) Assert.IsFalse(s.CouldReach(p, 0.5f), $"{p} : départ et sortie hors d'atteinte");
            }
            int all = 0, watched = 0;
            foreach (var p in Walkable().Where(p => p.z < Haut && p.x < -1f)) { all++; if (z.snakes.Any(s => s.CouldReach(p, 0f))) watched++; }
            Debug.Log($"SERPENTS terrain du bas surveillé à {100f * watched / all:0} % ({watched}/{all} points)");
            Assert.IsTrue(z.path.Any(p => p.position.z < 108f && p.position.x < -8f && z.Sheltered(p.position)), "un recoin sûr entre les deux");
            // une demi-minute de regards : jamais au-dessus du goulot
            Time.timeScale = 4f;
            var top = Walkable().Where(p => p.z > Haut).ToArray();
            for (float t = 0f; t < 12f; t += Time.deltaTime)
            {
                foreach (var s in z.snakes) Assert.IsFalse(top.Any(s.InGaze), "le regard ne monte jamais");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Le_regard_dessine_est_exactement_la_zone_dangereuse()
        {
            yield return Load();
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;
            yield return TestKit.Wait(1f);
            int checkedPoints = 0, wrong = 0;
            var random = new System.Random(4);
            for (int turn = 0; turn < 12; turn++)
            {
                yield return TestKit.Wait(0.35f);
                foreach (var s in Zone.snakes)
                {
                    Assert.IsTrue(s.cone.enabled, "regard toujours lisible au sol");
                    var mesh = s.cone.GetComponent<MeshFilter>().sharedMesh;
                    var v = mesh.vertices.Select(p => s.cone.transform.TransformPoint(p)).ToArray();
                    for (int k = 0; k < 200; k++)
                    {
                        var p = s.transform.position + new Vector3((float)random.NextDouble() * 13f - 6.5f, 0f, (float)random.NextDouble() * 13f - 6.5f);
                        bool drawn = false;
                        for (int i = 1; i < v.Length - 1 && !drawn; i++) drawn = Inside(p, v[0], v[i], v[i + 1]);
                        checkedPoints++;
                        if (drawn != s.InGaze(p) && Mathf.Abs(Edge(p, v)) > 0.05f) wrong++;
                    }
                }
            }
            Debug.Log($"SERPENTS regard : {checkedPoints} points comparés, {wrong} différents (tolérance 5 cm)");
            Assert.AreEqual(0, wrong, "ce qui est dessiné est ce qui est dangereux");
        }

        static float Cross(Vector3 a, Vector3 b, Vector3 p) => (b.x - a.x) * (p.z - a.z) - (b.z - a.z) * (p.x - a.x);
        static bool Inside(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            float d1 = Cross(a, b, p), d2 = Cross(b, c, p), d3 = Cross(c, a, p);
            return !((d1 < 0f || d2 < 0f || d3 < 0f) && (d1 > 0f || d2 > 0f || d3 > 0f));
        }
        static float Edge(Vector3 p, Vector3[] v)
        {
            float best = float.MaxValue;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 a = v[i], d = v[(i + 1) % v.Length] - a, q = p - a;
                d.y = q.y = 0f;
                float t = d.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(q, d) / d.sqrMagnitude) : 0f;
                best = Mathf.Min(best, (q - d * t).magnitude);
            }
            return best;
        }

        /// <summary>Pose un caméléon dans le regard du premier serpent, les autres loin.</summary>
        static IEnumerator Exposed(SnakeSentinel s, ChameleonCharacter c, float at)
        {
            Vector3 p = s.transform.position + s.transform.forward * at + Vector3.up * 0.1f;
            c.Teleport(p, Quaternion.identity);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Le_serpent_previent_et_se_camoufler_ou_sortir_du_regard_sauve([Values("rien", "camouflage", "sortie")] string geste)
        {
            yield return Load();
            var s = Zone.snakes[0];
            foreach (var o in ChameleonCharacter.All) o.Bot.Enabled = false;
            var input = Play(CharacterId.Caleane);
            var c = ChameleonCharacter.Find(CharacterId.Caleane);
            yield return TestKit.Wait(1f);
            yield return Exposed(s, c, 3.6f);
            float start = Time.time, warned = -1f, spotted = -1f, hit = -1f;
            while (Time.time - start < 4f)
            {
                float t = Time.time - start;
                if (warned < 0f && s.Warnings > 0) { warned = t; yield return Shot("alerte_regard"); }
                if (spotted < 0f && s.Detections > 0) spotted = t;
                if (hit < 0f && c.IsRespawning) { hit = t; break; }
                if (geste == "camouflage" && t > 0.8f) input.Camouflage = true;
                if (geste == "sortie" && t > 0.4f && Zone.snakes.All(o => !o.InGaze(c.Feet)) && s.Suspicion <= 0f && t > 0.5f) input.Move = Vector2.zero;
                else if (geste == "sortie" && t > 0.4f) input.Move = CharacterMotor.WorldToInput(Vector3.forward);
                yield return null;
            }
            Debug.Log($"SERPENTS alerte ({geste}) : prévient à {warned:0.00} s, repéré à {spotted:0.00} s, touché à {hit:0.00} s");
            Assert.That(warned, Is.InRange(0f, 0.3f), "il prévient tout de suite");
            if (geste != "rien") { Assert.Less(hit, 0f, "sauvé"); yield break; }
            Assert.GreaterOrEqual(spotted, 0.95f, "au moins une seconde pour réagir");
            Assert.GreaterOrEqual(hit, 1.15f, "puis il se dresse avant de bondir");
            // renvoyé au départ : pas de nouvelle attaque immédiate, même remis sous son nez
            yield return TestKit.WaitUntil(() => !c.IsRespawning, 4f);
            Assert.IsTrue(Zone.Sheltered(c.Feet), $"il reprend hors d'atteinte ({c.Feet})");
            int before = s.Detections;
            yield return Exposed(s, c, 3f);
            yield return TestKit.Wait(1.5f);
            Assert.AreEqual(before, s.Detections, "tranquille un moment après son retour");
        }

        // ------------------------------------------------------------------ le palier entier

        [UnityTest, Timeout(400000)]
        public IEnumerator Quatre_bots_passent_et_la_sortie_s_ouvre([Values(1, 2, 3)] int essai)
        {
            yield return Load();
            var z = Zone;
            int falls = 0;
            System.Action<ChameleonCharacter> fell = c => falls++;
            GameEvents.CharacterFell += fell;
            float start = Time.time;
            Time.timeScale = 3f;
            yield return TestKit.WaitUntil(() => z.IsComplete, 150f);
            Time.timeScale = 1f;
            GameEvents.CharacterFell -= fell;
            Debug.Log($"SERPENTS bots essai {essai} : {(z.IsComplete ? "réussi" : "BLOQUÉ")} en {Time.time - start:0} s, renvois {falls}, repérages {z.snakes.Sum(s => s.Detections)}, alertes {z.snakes.Sum(s => s.Warnings)}"
                      + $", {string.Join(" ; ", ChameleonCharacter.All.Select(c => $"{c.Feet:F1} {c.Bot.Status}"))}");
            Assert.IsTrue(z.IsComplete, "la sortie s'ouvre");
            Assert.LessOrEqual(falls, 2, "les bots savent se camoufler");
        }

        /// <summary>
        /// Quatre joueurs simulés, manette en main. « lent » : marche à 60 %, se camoufle 0,7 s après l'alerte et attend que le regard
        /// parte ; « prudent » : camouflé dès qu'un serpent peut le voir ; « fonceur » : court sans jamais se camoufler.
        /// </summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator Joueurs_simules([Values("lent", "prudent", "fonceur")] string style)
        {
            yield return Load();
            var z = Zone;
            int falls = 0;
            System.Action<ChameleonCharacter> fell = c => falls++;
            GameEvents.CharacterFell += fell;
            var team = ChameleonCharacter.All.ToArray();
            var pads = team.Select(c => Play(c.Id)).ToArray();
            var next = new int[4];
            var alarmed = new float[4];
            var calm = new float[4];
            float start = Time.time, limit = style == "fonceur" ? 60f : 150f;
            Time.timeScale = 2f;
            while (!z.IsComplete && Time.time - start < limit)
            {
                for (int i = 0; i < 4; i++)
                {
                    var c = team[i];
                    if (c.IsRespawning) { next[i] = 0; pads[i].Move = Vector2.zero; pads[i].Camouflage = false; continue; }
                    if (Time.time - start < i * 1.2f || z.IsPastExit(c)) { pads[i].Move = Vector2.zero; pads[i].Camouflage = false; continue; }
                    while (next[i] < z.path.Length - 1 && (TestKit.Horizontal(z.path[next[i]].position - c.Feet) < 1f
                           || next[i] + 1 < z.path.Length && TestKit.Horizontal(z.path[next[i] + 1].position - c.Feet) < TestKit.Horizontal(z.path[next[i] + 1].position - z.path[next[i]].position) - 0.5f)) next[i]++;
                    bool inGaze = z.snakes.Any(s => s.InGaze(c.Feet)), reach = z.snakes.Any(s => s.CouldReach(c.Feet, 0.6f));
                    alarmed[i] = inGaze ? alarmed[i] + Time.deltaTime : 0f;
                    calm[i] = inGaze ? 0f : calm[i] + Time.deltaTime;
                    bool hide = style == "prudent" ? reach : style == "lent" && (pads[i].Camouflage ? calm[i] < 0.5f : alarmed[i] > 0.7f);
                    if (c.Camouflage.Locked) hide = false;
                    bool rest = style != "fonceur" && z.Sheltered(c.Feet) && c.Camouflage.Energy < 0.95f && z.path.Skip(next[i]).Any(p => !z.Sheltered(p.position));
                    pads[i].Camouflage = hide;
                    Vector3 d = z.path[next[i]].position + Quaternion.Euler(0f, 90f * i, 0f) * Vector3.forward * 0.35f - c.Feet;
                    d.y = 0f;
                    pads[i].Move = rest ? Vector2.zero : CharacterMotor.WorldToInput(d.normalized) * (style == "lent" ? 0.6f : 1f);
                }
                yield return null;
            }
            Time.timeScale = 1f;
            GameEvents.CharacterFell -= fell;
            Debug.Log($"SERPENTS joueurs « {style} » : {(z.IsComplete ? "réussi" : "pas fini")} en {Time.time - start:0} s, renvois {falls}, alertes {z.snakes.Sum(s => s.Warnings)}, "
                      + $"repérages {z.snakes.Sum(s => s.Detections)}, places {string.Join(" ", team.Select(c => c.Feet.ToString("F0")))}");
            if (style == "fonceur") { Assert.Greater(falls, 1, "courir sans se camoufler ne suffit pas"); yield break; }
            Assert.IsTrue(z.IsComplete, "le palier se termine");
            Assert.LessOrEqual(falls, style == "lent" ? 6 : 1, "le jeu laisse le temps de réagir");
        }

        // ------------------------------------------------------------------ portraits

        [UnityTest, Timeout(120000)]
        public IEnumerator Un_portrait_s_efface_devant_un_cameleon_puis_revient(
            [Values("Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere", "Niveau04_Canopee")] string map, [Values("16:9", "21:9", "4:3")] string format)
        {
            TestKit.Setup();
            yield return TestKit.TvScreen(Formats[format].x, Formats[format].y);
            SceneManager.LoadScene(map);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && HUD.Current && Veils().Length == 4, 30f);
            LevelDirector.Current.autoTransition = false;
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;
            yield return TestKit.Wait(5f);
            var rig = GroupCamera.Main;
            rig.enabled = false;                                                    // image fixe : on déplace seulement le caméléon
            var hero = ChameleonCharacter.Find(CharacterId.Caleon);
            Vector3 home = hero.Feet;
            void Put(Vector3 p) => hero.Teleport(p, hero.transform.rotation);
            var chip = HUD.Current.Root.GetComponentsInChildren<CanvasGroup>(true).First(g => g.name == "Joueur_Caléo");
            var others = HUD.Current.Root.GetComponentsInChildren<CanvasGroup>(true).Where(g => g.name.StartsWith("Joueur_") && g != chip).ToArray();
            Assert.AreEqual(1f, chip.alpha, 0.01f, "plein quand la place est libre");
            var corners = new Vector3[4];
            ((RectTransform)chip.transform).GetWorldCorners(corners);
            Vector3 Under(float k)                                                  // point du sol vu à cette hauteur du bloc (0 : prénom, 1 : haut du portrait)
            {
                var ray = rig.View.ScreenPointToRay(new Vector3((corners[0].x + corners[2].x) * 0.5f, Mathf.Lerp(corners[0].y, corners[1].y, k), 0f));
                return ray.GetPoint((home.y - ray.origin.y) / ray.direction.y);
            }
            foreach (float k in new[] { 0.06f, 0.6f })
            {
                float last = chip.alpha, jump = 0f;
                int turns = 0, sense = -1;
                for (float t = 0f; t < 1f; t += Time.deltaTime)
                {
                    Put(Under(k));
                    yield return null;
                    jump = Mathf.Max(jump, Mathf.Abs(chip.alpha - last) - Time.unscaledDeltaTime * 4f);
                    if (chip.alpha > last + 1e-4f && sense < 0) { turns++; sense = 1; }
                    if (chip.alpha < last - 1e-4f && sense > 0) { turns++; sense = -1; }
                    last = chip.alpha;
                }
                Assert.AreEqual(HUD.VeiledChip, chip.alpha, 0.01f, $"{map} : transparent devant un caméléon ({(k < 0.5f ? "prénom" : "portrait")})");
                var backs = chip.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).Where(g => g.name == "Creme" || g.name == "Coeur" || g.name == "Masque").ToArray();
                Assert.IsTrue(backs.Length > 0 && backs.All(g => g.canvasRenderer.GetAlpha() < 0.05f), "les fonds empilés s'effacent : 25 % à l'œil, pas 70 %");
                Assert.AreEqual(0, turns, "sans clignotement");
                Assert.Less(jump, 0.05f, "en douceur");
                Assert.IsTrue(others.Any(o => o.alpha > 0.99f), "les autres portraits restent pleins");
                if (k > 0.5f) yield return Shot($"portrait_{map}_{format.Replace(":", "x")}");
                // pendant une réapparition aussi, et l'alerte reste pleine
                if (k > 0.5f)
                {
                    var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
                    caleo.FallAndRespawn("essai", 0.8f);
                    for (float t = 0f; t < 0.4f; t += Time.deltaTime) { Put(Under(k)); yield return null; }
                    var alert = chip.GetComponentsInChildren<CanvasGroup>(true).First(g => g.name == "Etat");
                    Assert.IsTrue(alert.gameObject.activeInHierarchy && alert.ignoreParentGroups && alert.alpha > 0.99f, "l'alerte reste lisible");
                    Assert.AreEqual(HUD.VeiledChip, chip.alpha, 0.01f);
                }
                for (float t = 0f; t < 1.4f; t += Time.deltaTime) { Put(home); yield return null; }
                Assert.AreEqual(1f, chip.alpha, 0.01f, $"{map} : revient quand la place est libre");
            }
        }
    }
}
