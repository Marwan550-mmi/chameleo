#if UNITY_EDITOR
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
    /// Rien d'important n'est caché (maps 2 et 3) : rayons tirés depuis la caméra de jeu contre les vrais triangles du décor visible,
    /// même sans collision (végétation, rochers décoratifs).
    /// </summary>
    public class VisibiliteTests
    {
        const float SignHiddenMax = 0.12f, TeamHiddenMax = 0.05f;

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

        // ------------------------------------------------------------------ rayon contre triangles visibles

        class Shape { public Vector3[] v; public int[] t; }
        static readonly Dictionary<(Mesh, int, int), Shape> shapes = new Dictionary<(Mesh, int, int), Shape>();

        /// <summary>Triangles réellement dessinés par ce modèle : fusionné en lot statique, son maillage contient aussi tout le reste du lot.</summary>
        static Shape ShapeOf(Mesh mesh, Renderer r)
        {
            int first = r is MeshRenderer mr && r.isPartOfStaticBatch ? mr.subMeshStartIndex : 0;
            var key = (mesh, first, r.isPartOfStaticBatch ? r.sharedMaterials.Length : mesh.subMeshCount);
            if (shapes.TryGetValue(key, out var s)) return s;
            using (var data = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                var d = data[0];
                var verts = new Unity.Collections.NativeArray<Vector3>(d.vertexCount, Unity.Collections.Allocator.Temp);
                d.GetVertices(verts);
                var tris = new List<int>();
                for (int i = first; i < Mathf.Min(d.subMeshCount, first + key.Item3); i++)
                {
                    var sub = d.GetSubMesh(i);
                    if (sub.topology != MeshTopology.Triangles) continue;
                    var idx = new Unity.Collections.NativeArray<int>(sub.indexCount, Unity.Collections.Allocator.Temp);
                    d.GetIndices(idx, i);
                    tris.AddRange(idx.ToArray());
                }
                return shapes[key] = new Shape { v = verts.ToArray(), t = tris.ToArray() };
            }
        }

        static bool Opaque(Renderer r) => r && r.enabled && r.gameObject.activeInHierarchy && r.gameObject.layer != Layers.Character
            && r.sharedMaterials.All(m => m && m.renderQueue < 2900 && !m.name.EndsWith("(estompé)"));

        /// <summary>Premier décor opaque entre l'œil et ce point (null si la vue est libre).</summary>
        static Renderer Blocker(Vector3 eye, Vector3 point, List<MeshFilter> decor, Transform ignore, float shorten = 0.12f)
        {
            Vector3 to = point - eye;
            float length = to.magnitude - shorten, best = length;
            var ray = new Ray(eye, to.normalized);
            Renderer found = null;
            foreach (var f in decor)
            {
                if (!f || !f.sharedMesh || ignore && f.transform.IsChildOf(ignore)) continue;
                var r = f.GetComponent<Renderer>();
                if (!r || !r.bounds.IntersectRay(ray, out float near) || near > best || !Opaque(r)) continue;
                var s = ShapeOf(f.sharedMesh, r);
                bool batched = r.isPartOfStaticBatch;                                   // sommets déjà dans le monde
                Vector3 o = batched ? eye : f.transform.InverseTransformPoint(eye), d = (batched ? point : f.transform.InverseTransformPoint(point)) - o;   // paramètre 0..1 conservé
                float limit = best / to.magnitude;
                for (int i = 0; i < s.t.Length; i += 3)
                {
                    Vector3 a = s.v[s.t[i]], e1 = s.v[s.t[i + 1]] - a, e2 = s.v[s.t[i + 2]] - a, p = Vector3.Cross(d, e2);
                    float det = Vector3.Dot(e1, p);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    Vector3 q0 = o - a;
                    float u = Vector3.Dot(q0, p) / det;
                    if (u < 0f || u > 1f) continue;
                    Vector3 q = Vector3.Cross(q0, e1);
                    float w = Vector3.Dot(d, q) / det;
                    if (w < 0f || u + w > 1f) continue;
                    float k = Vector3.Dot(e2, q) / det;
                    if (k <= 0.001f || k >= limit) continue;
                    limit = k;
                    best = k * to.magnitude;
                    found = r;
                }
            }
            return found;
        }

        static string Name(Renderer r) => $"{r.name} [{LayerMask.LayerToName(r.gameObject.layer)}] {r.bounds.center:0.0} taille {r.bounds.size:0.0}";

        static List<MeshFilter> Decor() => Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).ToList();

        static IEnumerator Load(string scene)
        {
            shapes.Clear();
            yield return TestKit.TvScreen();
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            LevelDirector.Current.autoTransition = false;
        }

        /// <summary>Repères des pouvoirs, dalles et fleurs : vus depuis la caméra de jeu, aucun décor ne les couvre.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Reperes_au_sol_jamais_caches([Values("Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere")] string scene)
        {
            yield return Load(scene);
            yield return TestKit.Wait(0.5f);
            Vector3 offset = GroupCamera.Main.offset;
            Vector3 View(PuzzleZone z) => z && z.cameraOffset != Vector3.zero ? z.cameraOffset : offset;      // la caméra propre au palier
            var spots = new List<(string name, Vector3 at, float radius, Transform self, Vector3 eye)>();
            foreach (var s in Object.FindObjectsByType<PowerFloorSign>(FindObjectsSortMode.None))
                foreach (Transform pip in s.transform)
                    if (pip.name.StartsWith("Pastille_")) spots.Add(($"palier {s.zone.index} {pip.name}", pip.position, PowerFloorSign.Pip, s.transform, View(s.zone)));
            foreach (var p in Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None)) spots.Add((p.name, p.transform.position, 0.6f, p.transform, View(p.GetComponentInParent<PuzzleZone>())));
            foreach (var p in Object.FindObjectsByType<PressureFlower>(FindObjectsSortMode.None)) spots.Add((p.name, p.transform.position, 0.7f, p.transform, View(p.GetComponentInParent<PuzzleZone>())));
            var decor = Decor();
            var bad = new List<string>();
            foreach (var spot in spots)
            {
                var by = new Dictionary<string, int>();
                int hidden = 0, total = 0;
                for (int ring = 0; ring < 3; ring++)
                    for (int k = 0; k < (ring == 0 ? 1 : 8); k++)
                    {
                        Vector3 p = spot.at + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * (spot.radius * ring * 0.45f) + Vector3.up * 0.12f;
                        total++;
                        var r = Blocker(p + spot.eye, p, decor, spot.self);
                        if (!r) continue;
                        hidden++;
                        by[Name(r)] = by.TryGetValue(Name(r), out int n) ? n + 1 : 1;
                    }
                if (hidden == 0) continue;
                string line = $"{spot.name} {spot.at:0.0} caché {hidden}/{total} : {string.Join(" ; ", by.OrderByDescending(x => x.Value).Select(x => x.Key + " ×" + x.Value))}";
                Debug.Log("VUE_REPERE " + scene + " " + line);
                if (hidden > total * SignHiddenMax) bad.Add(line);
            }
            Debug.Log($"VUE_REPERE {scene} : {spots.Count} repères contrôlés, {bad.Count} trop cachés");
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>
        /// Map 1, les trois leviers (retour du 31/12/2026 : le symbole du troisième ne se voyait pas). Caléane se sert vraiment de son prisme
        /// depuis son côté du ravin : les quatre symboles, posés au sol, sont ensemble dans l'image de la caméra de jeu, entiers, assez
        /// grands, hors des portraits et du titre, jamais cachés par le décor ni par un caméléon — Caléo encore avec l'équipe ou déjà passé.
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator M1_symboles_des_leviers_au_sol_tous_visibles([Values(0, 1, 2)] int lever, [Values(false, true)] bool caleoPasse, [Values(1728, 1920, 2520)] int largeur)
        {
            shapes.Clear();
            yield return TestKit.TvScreen(largeur, 1080);
            SceneManager.LoadScene("Niveau01_GrandeForet");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && HUD.Current, 30f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(5, true);
            var zone = (Palier4Leviers)dir.zones[5];
            zone.ChooseGood(zone.Levers[lever]);
            var caleane = ChameleonCharacter.Find(CharacterId.Caleane);
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            caleane.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));       // elle attend notre signal
            caleane.Teleport(zone.waitPoint.position, caleane.transform.rotation);
            if (caleoPasse) yield return TestKit.WaitUntil(() => caleo.Bot.Status.StartsWith("attend les signes"), 40f);
            else { caleo.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone)); yield return null; }
            yield return TestKit.Wait(2.5f);
            Assert.AreEqual(4, zone.Signs.Count, "trois leviers et le pont");
            Assert.IsTrue(caleane.Power.TryActivate(), "le prisme agit depuis le bord du ravin");
            yield return TestKit.Wait(0.1f);
            Assert.IsTrue(zone.Signs.All(s => s.IsRevealed), "les quatre symboles apparaissent d'un seul coup");
            Assert.AreEqual(zone.good, zone.Levers[lever]);
            caleo.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));         // il regarde avant d'agir
            var cam = Camera.main;
            var decor = Decor();
            var problems = new Dictionary<string, int>();
            int samples = 0, clear = 0;
            float smallest = 999f, start = Time.time;
            bool photo = false;
            while (Time.time - start < 7f)
            {
                yield return TestKit.Wait(0.2f);
                if (Time.time - start < 2f) continue;                                    // apparition et mouvement de caméra
                samples++;
                bool all = true;
                Vector3 eye = cam.transform.position;
                foreach (var s in zone.Signs)
                {
                    string why = null;
                    int hidden = 0;
                    float left = 9f, right = -9f;
                    for (int k = 0; k < 25; k++)                                              // centre, pictogramme, bord
                    {
                        Vector3 p = s.transform.position + Vector3.up * 0.12f + (k == 0 ? Vector3.zero : Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward * (PrismClue.Radius * (k > 12 ? 0.5f : 1f)));
                        Vector3 v = cam.WorldToViewportPoint(p);
                        left = Mathf.Min(left, v.x);
                        right = Mathf.Max(right, v.x);
                        if (v.z < 0f || v.x < 0.01f || v.x > 0.99f || v.y < 0.01f || v.y > 0.99f) why = "hors de l'image";
                        else if (HUD.TeamArea.Contains(v)) why = "sous les portraits";
                        else if (HUD.AnnounceArea.Contains(v)) why = "sous le titre";
                        if (Blocker(eye, p, decor, s.transform)) hidden++;
                    }
                    foreach (var c in ChameleonCharacter.All)
                        if (Vector3.Distance(eye, c.Center) < Vector3.Distance(eye, s.transform.position) && Flat(eye, c.Center, s.transform.position) < 0.55f) why ??= "derrière " + c.DisplayName;
                    if (hidden > 2) why ??= "caché par le décor";
                    smallest = Mathf.Min(smallest, (right - left) * Screen.width);
                    if (why == null) continue;
                    all = false;
                    Count(problems, s.name + " " + why);
                }
                if (all) clear++;
                if (!photo && Time.time - start > 3f) { photo = true; TestKit.Photo($"m1_symboles_levier{lever + 1}_{(caleoPasse ? "caleo_passe" : "equipe")}_{largeur}"); }
            }
            string text = string.Join(" ; ", problems.Select(x => x.Key + " ×" + x.Value));
            Debug.Log($"SYMBOLES levier {lever + 1} passé {caleoPasse} {largeur} : {clear}/{samples} relevés nets, plus petit {smallest:0} px. {text}");
            Assert.GreaterOrEqual(clear, samples * 0.9f, "les quatre symboles se voient ensemble : " + text);
            Assert.Greater(smallest, 90f, "assez grands depuis le canapé (px)");
        }

        /// <summary>Distance (m) entre un corps et la ligne qui va de l'œil au symbole.</summary>
        static float Flat(Vector3 eye, Vector3 body, Vector3 sign)
        {
            Vector3 d = (sign - eye).normalized;
            return Vector3.Cross(d, body - eye).magnitude;
        }

        /// <summary>Partie jouée par les bots : à chaque seconde, ce qui cache un caméléon ou encombre le premier plan sans être estompé.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Equipe_visible_tout_le_parcours([Values("Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere")] string scene)
        {
            yield return Load(scene);
            bool done = false;
            void OnDone() => done = true;
            GameEvents.LevelCompleted += OnDone;
            var team = new Dictionary<string, int>();
            var front = new Dictionary<string, int>();
            int samples = 0, hidden = 0;
            var dir = LevelDirector.Current;
            var cam = Camera.main;
            float start = Time.time;
            while (!done && Time.time - start < 280f)
            {
                yield return TestKit.Wait(1f);
                if (TrailerCamera.Active) continue;
                var decor = Decor();
                Vector3 eye = cam.transform.position;
                foreach (var c in ChameleonCharacter.All)
                {
                    if (!c || c.IsRespawning) continue;
                    samples++;
                    var r = Blocker(eye, c.Center, decor, c.transform, 0.5f);
                    if (!r) continue;
                    hidden++;
                    Count(team, $"p{dir.CurrentIndex + 1} {Name(r)}");
                }
                float focus = Vector3.Distance(eye, GroupCamera.Main.Focus);
                for (int x = 0; x < 9; x++)
                    for (int y = 0; y < 5; y++)
                    {
                        var ray = cam.ViewportPointToRay(new Vector3((x + 0.5f) / 9f, (y + 0.5f) / 5f));
                        var r = Blocker(eye, ray.origin + ray.direction * (focus * 0.72f), decor, null, 0f);
                        if (r) Count(front, $"p{dir.CurrentIndex + 1} {Name(r)}");
                    }
            }
            GameEvents.LevelCompleted -= OnDone;
            foreach (var kv in team.OrderByDescending(k => k.Value).Take(25)) Debug.Log($"VUE_EQUIPE {scene} ×{kv.Value} {kv.Key}");
            foreach (var kv in front.OrderByDescending(k => k.Value).Take(25)) Debug.Log($"VUE_PREMIER_PLAN {scene} ×{kv.Value} {kv.Key}");
            Debug.Log($"VUE_EQUIPE {scene} : caché {hidden}/{samples}, terminé {done}");
            Assert.IsTrue(done, "partie terminée");
            Assert.Less(hidden / (float)Mathf.Max(1, samples), TeamHiddenMax, "l'équipe reste visible");
        }

        /// <summary>Le pont suspendu du fond est hors de l'image, mais son ombre tombait en pointillés sur l'eau du gué : il n'en projette plus.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Map2_pas_d_ombre_en_pointilles_sur_le_gue()
        {
            yield return Load("Niveau02_ChutesEmeraude");
            yield return TestKit.TvScreen(1920, 1080);
            var bridge = GameObject.Find("Z4_Pont_Suspendu_Fond").GetComponent<Renderer>();
            LevelDirector.Current.JumpToZone(6, true);
            yield return null;
            var stone = GameObject.Find("Rocher_5").transform.position;
            foreach (var ch in ChameleonCharacter.All) ch.Teleport(stone + Vector3.up * 0.3f, Quaternion.identity);
            GroupCamera.Main.Snap();
            yield return null;
            TestKit.Photo("m2_gue_sans_ombre_du_pont");
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, bridge.shadowCastingMode, "ombre du pont suspendu");
            bridge.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            TestKit.Photo("m2_gue_avec_ombre_du_pont");
        }

        /// <summary>Tout ce qui peut apparaître en cours de partie a déjà été dessiné une fois au chargement (sinon Chrome se fige 0,1 s).</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Effets_prepares_au_chargement([Values("Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere")] string scene)
        {
            ShaderWarmup.Ready.Clear();
            yield return Load(scene);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.IsNull(GameObject.Find("Preparation_Shaders"), "la préparation s'efface seule");
            var late = new HashSet<string>();
            int zones = LevelDirector.Current.zones.Count();
            for (int z = 0; z < zones; z++)
            {
                LevelDirector.Current.JumpToZone(z, true);
                for (float t = Time.time + 1.5f; Time.time < t;)
                {
                    foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                        if (r.enabled) foreach (var m in r.sharedMaterials) if (m && !ShaderWarmup.Ready.Contains(ShaderWarmup.Key(m))) late.Add(m.name + " = " + ShaderWarmup.Key(m));
                    yield return new WaitForSeconds(0.25f);
                }
            }
            Debug.Log($"EFFETS {scene} : {ShaderWarmup.Ready.Count} préparés, {late.Count} tardifs\n  " + string.Join("\n  ", late));
            Assert.Greater(ShaderWarmup.Ready.Count, 5);
            Assert.IsEmpty(late, "rien n'arrive sans avoir été préparé");
        }

        /// <summary>
        /// Vu le 24/12 dans Chrome : la grande arche de racine de la map 2, rangée avec les mécanismes et non avec le décor, cachait toute
        /// l'équipe après la cascade.
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Map2_l_arche_de_racine_s_efface_devant_l_equipe()
        {
            yield return Load("Niveau02_ChutesEmeraude");
            LevelDirector.Current.JumpToZone(3, true);
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            var arch = GameObject.Find("Modele_Arche_Racine").GetComponentInChildren<MeshRenderer>();
            var hidden = new List<string>();
            int behind = 0;
            for (float x = 5f; x <= 11f; x += 1f)
                for (float z = 68f; z <= 76f; z += 1f)
                {
                    if (!Physics.Raycast(new Vector3(x, 12f, z), Vector3.down, out var ground, 12f, Layers.SolidMask, QueryTriggerInteraction.Ignore) || ground.normal.y < 0.8f) continue;
                    int k = 0;
                    foreach (var c in ChameleonCharacter.All) c.Teleport(ground.point + new Vector3(0.7f * k++, 0.1f, 0f), Quaternion.identity);
                    GroupCamera.Main.Snap();
                    yield return null;
                    Vector3 eye = Camera.main.transform.position;
                    if (!Behind(eye, caleo.Center, arch)) continue;
                    behind++;
                    yield return TestKit.Wait(0.7f);
                    if (behind == 3) TestKit.Photo("map2_arche_" + (Opaque(arch) ? "avant" : "apres"));
                    if (Behind(Camera.main.transform.position, caleo.Center, arch) && Opaque(arch)) hidden.Add($"({x};{z})");
                }
            Debug.Log($"ARCHE : {behind} places derrière l'arche, {hidden.Count} où elle reste opaque {string.Join(" ", hidden)}");
            Assert.Greater(behind, 2, "des places sont bien derrière l'arche");
            Assert.IsEmpty(hidden, "l'arche s'efface devant Caléo");

            bool Behind(Vector3 eye, Vector3 point, MeshRenderer r)
            {
                var s = ShapeOf(r.GetComponent<MeshFilter>().sharedMesh, r);
                bool batched = r.isPartOfStaticBatch;
                Vector3 o = batched ? eye : r.transform.InverseTransformPoint(eye), p = batched ? point : r.transform.InverseTransformPoint(point);
                for (int i = 0; i < s.t.Length; i += 3)
                    if (Crosses(o, p - o, s.v[s.t[i]], s.v[s.t[i + 1]], s.v[s.t[i + 2]])) return true;
                return false;
            }
        }

        static bool Crosses(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-9f) return false;
            Vector3 t = o - a;
            float u = Vector3.Dot(t, p) / det;
            if (u < 0f || u > 1f) return false;
            Vector3 q = Vector3.Cross(t, e1);
            float w = Vector3.Dot(d, q) / det, k = Vector3.Dot(e2, q) / det;
            return w >= 0f && u + w <= 1f && k > 0f && k < 0.97f;
        }

        static void Count(Dictionary<string, int> d, string key) => d[key] = d.TryGetValue(key, out int n) ? n + 1 : 1;
    }
}
#endif
