using System.Collections.Generic;
using System.Linq;
using Chameleo.Archipel;
using Chameleo.Canopee;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Construit « L'archipel des vents » (janvier 2027, hors campagne) sur l'export de blender/scripts/niveau_04_nouvelle. Matières,
    /// ciel et vues de contrôle : ArchipelBuilder.Matieres.cs. La map 4 « La canopée » n'est pas touchée.
    /// </summary>
    public static partial class ArchipelBuilder
    {
        public const string ScenePath = ChameleoSetup.Root + "/Scenes/Niveau04_Archipel.unity";
        const string SceneName = "Niveau04_Archipel", ArtDir = ChameleoSetup.Root + "/Art/Niveau04_Archipel", GenDir = ArtDir + "/Genere", Prefix = "niveau_04_nouvelle";
        static Transform inter;
        static readonly Dictionary<string, Transform> units = new Dictionary<string, Transform>();

        [MenuItem("Chaméléo/3 quater. Construire L'archipel des vents")]
        public static void Build()
        {
            ground = LayerMask.NameToLayer(Layers.GroundName);
            gameplayLayer = LayerMask.NameToLayer(Layers.GameplayName);
            water = LayerMask.NameToLayer(Layers.WaterName);
            genDir = GenDir;
            units.Clear();
            ChameleoSetup.EnsureFolder(GenDir);
            PrepareImportersAt(ArtDir, Prefix);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            level = new GameObject(SceneName).transform;
            var env = PlaceAt($"{ArtDir}/{Prefix}_environment.fbx");
            var col = PlaceAt($"{ArtDir}/{Prefix}_collisions.fbx");
            var interGo = PlaceAt($"{ArtDir}/{Prefix}_interactive.fbx");
            inter = interGo.transform;
            SetupCollisions(col, false);
            CollectMaterials(env, interGo);
            Materials();
            Shadows(env);
            Shadows(interGo);
            foreach (var r in env.GetComponentsInChildren<MeshRenderer>(true)) GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
            foreach (var t in interGo.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameplayLayer;
            Physics.SyncTransforms();
            gameplay = new GameObject("Gameplay").transform;
            gameplay.SetParent(level);
            var ambience = Atmosphere();
            var rig = Camera();
            AddAmbience(rig, AmbientParticles.Preset.Pollen);
            var finale = Oeil();
            var zones = new List<PuzzleZone> { Souffle(), Penchee(), Contrepoids(), Moutons(), Phares(), Vol(), finale };
            foreach (var z in zones.OfType<EtapeCiel>()) z.round = Ribbon("Ronde_De_Fete", z.transform);
            Voids();
            Birds();
            HideLeftovers();
            SeeThrough("INT_Roue", "INT_Portique", "INT_Voute");
            var director = new GameObject("LevelDirector").AddComponent<LevelDirector>();
            director.levelTitle = "L'archipel des vents";
            director.nextScene = "Accueil";
            director.zones = zones.ToArray();
            director.coopSpread = 12f;
            director.startSpawn = zones[0].checkpoint;
            director.ambience = Ambience.Canopy;
            new GameObject("HUD").AddComponent<HUD>();
            Physics.SyncTransforms();
            ambience.rain = Rain(ambience.transform);
            BakeNavMesh();
            Niveau04Builder.SnapPointsToNavMesh();
            Niveau04Builder.EnsureReachable(finale);
            Report(zones);
            EditorSceneManager.SaveScene(scene, ScenePath);
            SaveNavMesh("NavMesh_Archipel");
            Views(rig, ambience, zones);
            ambience.Preview(1);
            EditorSceneManager.SaveScene(scene, ScenePath);
            ChameleoSetup.ConfigureBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("ARCHIPEL_BUILD_DONE");
        }

        // ------------------------------------------------------------------ outils

        /// <summary>Pièce animée : pivot neutre à l'origine de l'objet Blender, qui porte ses morceaux (un par matière).</summary>
        static Transform U(string name, Transform parent = null)
        {
            if (units.TryGetValue(name, out var known)) return known;
            var parts = inter.Cast<Transform>().Where(t => t.name == name || t.name.StartsWith(name + "__")).ToArray();
            if (parts.Length == 0) { Debug.LogError("ARCHIPEL pièce introuvable : " + name); return units[name] = At(name, parent ? parent : gameplay, Vector3.zero); }
            var pivot = At(name, parent ? parent : gameplay, parts[0].position);
            pivot.gameObject.layer = gameplayLayer;
            foreach (var p in parts) p.SetParent(pivot, true);
            return units[name] = pivot;
        }

        static Transform[] Many(string name, int count, Transform parent) => Enumerable.Range(1, count).Select(i => U(name + i, parent)).ToArray();
        static Renderer[] R(Transform t) => t.GetComponentsInChildren<Renderer>(true);
        static Renderer[] Glowing(Transform t) => R(t).Where(r => r.sharedMaterials.Any(m => m && m.name == "M_Archipel_Lueur")).ToArray();
        static Transform At(string name, Transform parent, Vector3 p) => Empty(name, parent, p).transform;
        static Vector3[] Marks(int stage) => inter.Cast<Transform>().Where(t => t.name.StartsWith($"PT_Depart_{stage}_")).OrderBy(t => t.name).Select(t => t.position).ToArray();

        static T Zone<T>(string name, int index, Vector3 focus, float exitZ, Vector3 gather) where T : PuzzleZone
        {
            var step = GameText.For(SceneName, index, name, name);
            var z = Niveau02Builder.Zone<T>(name, index, step.title, step.instruction);
            z.transform.position = focus;
            z.checkpoint = Spawns("Palier" + index, gameplay, Marks(index));
            z.exitLine = Line("Sortie", z.transform, new Vector3(0f, gather.y, exitZ), Vector3.forward);
            z.exitPoint = At("Rassemblement", z.transform, gather);
            return z;
        }

        static ForcePoint Force(string name, Transform parent, Vector3 p, float radius, Renderer[] glow)
        {
            var f = Empty(name, parent, p).AddComponent<ForcePoint>();
            f.radius = radius;
            f.glow = glow;
            return f;
        }

        static RevealPoint Reveal(string name, Transform parent, Vector3 p) => Empty(name, parent, p).AddComponent<RevealPoint>();

        /// <summary>Sol mobile : un prisme convexe qui suit son pivot et porte les caméléons.</summary>
        static Collider Deck(string name, Transform pivot, Vector3 top, float radius, float thickness)
        {
            pivot.gameObject.AddComponent<PlatformCarrier>();
            var go = Empty(name, pivot, top);
            go.layer = ground;
            var c = go.AddComponent<MeshCollider>();
            c.sharedMesh = SaveMesh(Prism(name, radius, thickness), name);
            c.convex = true;
            return c;
        }

        static Mesh Prism(string name, float r, float h)
        {
            const int N = 20;
            var v = new List<Vector3>();
            for (int i = 0; i < N * 2; i++)
            {
                float a = i % N * Mathf.PI * 2f / N;
                v.Add(new Vector3(Mathf.Cos(a) * r, i < N ? 0f : -h, Mathf.Sin(a) * r));
            }
            var t = new List<int>();
            for (int i = 0; i < N; i++)
            {
                int j = (i + 1) % N;
                t.AddRange(new[] { i, j, N + i, j, N + j, N + i });
                if (i > 0 && i < N - 1) t.AddRange(new[] { 0, i + 1, i, N, N + i, N + i + 1 });
            }
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            return m;
        }

        /// <summary>Sol du pont de toile : il suit son creux.</summary>
        static Mesh Sagging(string name, float width, float length, float sag)
        {
            const int N = 12;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                float k = i / (float)N, y = -sag * Mathf.Sin(Mathf.PI * k);
                v.Add(new Vector3(-width / 2f, y, length * k));
                v.Add(new Vector3(width / 2f, y, length * k));
                if (i == N) break;
                int a = i * 2;
                t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3, a, a + 1, a + 2, a + 1, a + 3, a + 2 });      // deux faces : rien ne passe au travers
            }
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            return m;
        }

        static NavMeshObstacle Gap(Transform parent, Vector3 center, Vector3 size)
        {
            var o = Empty("Passage_Ferme", parent, center).AddComponent<NavMeshObstacle>();
            o.shape = NavMeshObstacleShape.Box;
            o.size = size;
            o.carving = true;
            o.carveOnlyStationary = false;
            return o;
        }

        static void Shadows(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                bool light = r.sharedMaterials.Any(m => m && (m.name.EndsWith("_Lueur") || m.name.EndsWith("_Nuage") || m.name.EndsWith("_Orage")));
                r.shadowCastingMode = light || r.name.StartsWith("Loin") ? ShadowCastingMode.Off : ShadowCastingMode.On;
                if (r.name.StartsWith("Loin")) r.receiveShadows = false;
            }
        }

        /// <summary>Le vide, trois hauteurs : on ne tombe jamais longtemps.</summary>
        static void Voids()
        {
            void At(string n, float z0, float z1, float top)
            {
                var v = Empty("Vide_" + n, gameplay, new Vector3(0f, top - 6f, (z0 + z1) / 2f)).AddComponent<VoidVolume>();
                v.size = new Vector3(220f, 12f, z1 - z0);
            }
            At("Bas", -60f, 80f, -4.5f);
            At("Haut", 80f, 185f, 2f);
            At("Finale", 185f, 290f, 10.5f);
        }

        static void Birds()
        {
            var v = new GameObject("Oiseaux").AddComponent<VolOiseaux>();
            v.transform.SetParent(level);
            v.model = U("INT_Oiseau", v.transform);
            foreach (var r in R(v.model)) r.shadowCastingMode = ShadowCastingMode.Off;
            v.centers = new[] { new Vector3(-15f, 3f, 34f), new Vector3(17f, 2f, 62f), new Vector3(-17f, 9f, 104f), new Vector3(19f, 10f, 128f), new Vector3(-20f, 14f, 176f), new Vector3(20f, 21f, 236f) };
        }

        /// <summary>Repères de Blender ôtés ; une pièce oubliée par les étapes est cachée et signalée.</summary>
        static void HideLeftovers()
        {
            foreach (var t in inter.Cast<Transform>().ToArray())
            {
                if (t.name.StartsWith("PT_")) { Object.DestroyImmediate(t.gameObject); continue; }
                Debug.LogWarning("ARCHIPEL pièce sans emploi : " + t.name);
                t.gameObject.SetActive(false);
            }
        }

        /// <summary>Contrôle à la construction : d'où à où l'on peut marcher, et où le chemin s'arrête.</summary>
        static void Report(List<PuzzleZone> zones)
        {
            var path = new NavMeshPath();
            void Try(string what, Vector3 a, Vector3 b)
            {
                string result;
                if (!NavMesh.SamplePosition(a, out var from, 1.5f, NavMesh.AllAreas)) result = "départ hors navigation";
                else if (!NavMesh.SamplePosition(b, out var to, 1.5f, NavMesh.AllAreas)) result = "arrivée hors navigation";
                else
                {
                    NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path);
                    result = path.status == NavMeshPathStatus.PathComplete ? "relié" : $"COUPÉ en {path.corners.LastOrDefault():F2}";
                }
                Debug.Log($"ARCHIPEL_CHEMIN {what} : {result}");
            }
            var closed = Object.FindObjectsByType<NavMeshObstacle>(FindObjectsSortMode.None);
            NavMesh.RemoveAllNavMeshData();                                                     // barrières ouvertes : on mesure le sol, pas les portes
            foreach (var o in closed) o.enabled = false;
            var bare = NavMesh.AddNavMeshData(surface.navMeshData);
            Try("palier du vent → île penchée", new Vector3(0f, 0f, 29f), new Vector3(0f, 0f, 39f));
            Try("île penchée → toile", new Vector3(0f, 0f, 43f), new Vector3(0f, -0.3f, 51.5f));
            Try("toile → île de la Poulie", new Vector3(0f, -0.3f, 51.5f), new Vector3(0f, 0f, 60f));
            Try("île de la Poulie → plateau", new Vector3(0f, 0f, 60f), new Vector3(-3.7f, 0f, 77.6f));
            Try("bord haut → arche", new Vector3(-3.7f, 7f, 80.8f), new Vector3(0f, 7f, 102f));
            Try("arche → marches", new Vector3(0f, 7f, 102f), new Vector3(0f, 7f, 108f));
            Try("marches → plateau des phares", new Vector3(0f, 7f, 108f), new Vector3(0f, 7f, 118f));
            Try("plateau des phares → ponton", new Vector3(0f, 7f, 118f), new Vector3(0f, 7f, 140f));
            NavMesh.RemoveNavMeshData(bare);
            foreach (var o in closed) o.enabled = true;
        }

        // ------------------------------------------------------------------ étape 1 : le souffle du moulin

        static PuzzleZone Souffle()
        {
            var z = Zone<Etape1Souffle>("Souffle", 1, new Vector3(0f, 0f, 2f), 22.5f, new Vector3(0f, 0f, 27f));
            z.sails = U("INT_Ailes", z.transform);
            z.stone = U("INT_Cale", z.transform);
            var body = z.stone.gameObject.AddComponent<SphereCollider>();
            body.radius = 1f;
            z.wedge = Force("Pierre", z.transform, z.stone.position, 1.7f, Glowing(z.stone));
            z.caleoStand = At("Place_Caleo", z.transform, new Vector3(-2.5f, 0f, 0.7f));
            z.caleaneStand = At("Place_Caleane", z.transform, new Vector3(2.4f, 0f, 3.6f));
            z.waitSpot = At("Attente", z.transform, new Vector3(1.4f, 0f, 1.2f));
            z.landing = At("Arrivee_Vent", z.transform, new Vector3(0f, 0f, 25f));
            z.veil = Reveal("Vent_Cache", z.transform, new Vector3(3.3f, 0.8f, 7f));
            z.pads = Many("INT_Depart_", 3, z.transform);
            z.ribbons = Enumerable.Range(1, 3).Select(i => Ribbon("Ruban_" + i, z.transform)).ToArray();
            return z;
        }

        static RubanDeVent Ribbon(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.position = Vector3.zero;
            go.GetComponent<MeshRenderer>().sharedMaterial = RibbonMaterial();
            return go.AddComponent<RubanDeVent>();
        }

        // ------------------------------------------------------------------ étape 2 : l'île penchée

        static PuzzleZone Penchee()
        {
            var z = Zone<Etape2Penchee>("Penchee", 2, new Vector3(0f, 0f, 40.6f), 57f, new Vector3(0f, 0f, 60f));
            z.cameraMinZoom = 1.5f;                                                           // les quatre fleurs toujours dans l'image
            z.disc = U("INT_Disque", z.transform);
            Deck("Sol_Disque", z.disc, z.disc.position + Vector3.up * 0.6f, 6.75f, 0.7f);
            z.petals = Many("INT_Petale_", 4, z.disc);
            z.vane = U("INT_Girouette", z.disc);
            z.waitSpot = At("Attente", z.transform, new Vector3(0f, 0f, 29.5f));
            z.gust = Empty("Rafale", z.transform, z.disc.position).AddComponent<HiddenDanger>();
            z.wind = Gale(z.transform);
            z.cloth = Many("INT_Toile_", 9, z.transform);
            const float From = 47.42f, To = 56.2f;
            var floor = Empty("Sol_Toile", z.transform, new Vector3(0f, 0f, From));
            floor.layer = ground;
            var c = floor.AddComponent<MeshCollider>();
            c.sharedMesh = SaveMesh(Sagging("Sol_Toile", 3f, To - From, 0.35f), "Sol_Toile");
            z.bridgeFloor = c;
            z.gap = Gap(z.transform, new Vector3(0f, 0f, (From + To) / 2f), new Vector3(3.4f, 2f, To - From - 1f));
            return z;
        }

        /// <summary>Rafale visible : longues traînées claires qui traversent l'île dans le sens du vent.</summary>
        static ParticleSystem Gale(Transform zone)
        {
            var ps = Empty("Rafale_Visible", zone, new Vector3(0f, 1.2f, 40.6f)).AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(17f, 24f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.97f, 0.88f, 0.6f), new Color(1f, 0.86f, 0.62f, 0.45f));
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 90f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(13f, 3.4f, 1f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.11f;
            r.lengthScale = 2f;
            string path = GenDir + "/M_Archipel_Rafale.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(new Material(MaterialLibrary.Particle(true)) { name = "M_Archipel_Rafale" }, path);
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(path);
            return ps;
        }

        /// <summary>Pluie de biais, fine et claire, qui suit l'équipe.</summary>
        static ParticleSystem Rain(Transform parent)
        {
            var ps = Empty("Pluie", parent, new Vector3(0f, 20f, 124f)).AddComponent<ParticleSystem>();
            ps.transform.rotation = Quaternion.LookRotation(new Vector3(0.34f, -1f, 0f));
            var main = ps.main;
            main.playOnAwake = false;
            main.startLifetime = 0.62f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(24f, 30f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.8f, 1f, 0.5f), new Color(1f, 0.86f, 0.84f, 0.35f));
            main.maxParticles = 260;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 380f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 24f, 1f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f;
            r.lengthScale = 1.5f;
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(GenDir + "/M_Archipel_Rafale.mat");
            return ps;
        }

        static void Rope(string name, Transform parent, Transform a, Vector3 ao, Transform b, Vector3 bo)
        {
            var go = Prim(PrimitiveType.Cylinder, name, parent, a.position, Vector3.one * 0.1f, RopeMaterial(), gameplayLayer, false);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var c = go.AddComponent<CordeTendue>();
            c.from = a;
            c.to = b;
            c.fromOffset = ao;
            c.toOffset = bo;
        }

        // ------------------------------------------------------------------ étape 3 : le contrepoids

        static PuzzleZone Contrepoids()
        {
            var z = Zone<Etape3Contrepoids>("Contrepoids", 3, new Vector3(0f, 2f, 69f), 82.6f, new Vector3(0f, 7f, 86f));
            z.cameraFramesHeights = true;                                                     // deux niveaux : l'image garde celui d'en bas et ceux d'en haut
            z.lift = U("INT_Plateau", z.transform);
            Deck("Sol_Plateau", z.lift, z.lift.position, 2.12f, 0.45f);
            z.basket = U("INT_Panier", z.transform);
            z.frame = U("INT_Portique", z.transform);
            z.wheel = U("INT_Roue", z.transform);
            Rope("Corde_Plateau", z.transform, z.lift, Vector3.up * 3.7f, z.wheel, Vector3.left * 3.66f);
            Rope("Corde_Panier", z.transform, z.basket, Vector3.up * 3.7f, z.wheel, Vector3.right * 3.66f);
            z.liftSpot = At("Plateau_Bas", z.transform, new Vector3(-3.7f, 0f, 74f));
            z.topSpot = At("Plateau_Haut", z.transform, new Vector3(-2.6f, 7f, 83.4f));
            z.waitSpot = At("Attente", z.transform, new Vector3(-0.6f, 0f, 69.5f));
            z.planks = Enumerable.Range(1, 3).Select(i =>
            {
                var plank = U("INT_Bascule_" + i, z.transform);
                var rock = U("INT_Rocher_" + i, z.transform);
                Vector3 back = Vector3.ProjectOnPlane(plank.position - rock.position, Vector3.up).normalized, end = plank.position + back * 1.2f;
                return new Bascule
                {
                    plank = plank, rock = rock,
                    end = Force("Frappe_" + i, z.transform, end + Vector3.up * 0.3f, 1.3f, Glowing(plank)),
                    stand = At("Place_Caleo_" + i, z.transform, new Vector3(end.x, 0f, end.z) + back * 0.85f),
                };
            }).ToArray();
            z.knots = Enumerable.Range(1, 3).Select(i =>
            {
                var k = U("INT_Noeud_" + i, z.transform).gameObject.AddComponent<Poignee>();
                k.glow = Glowing(k.transform);
                return k;
            }).ToArray();
            return z;
        }

        // ------------------------------------------------------------------ étape 4 : les moutons de nuage

        static PuzzleZone Moutons()
        {
            var z = Zone<Etape4Moutons>("Moutons", 4, new Vector3(0f, 7f, 93f), 113.4f, new Vector3(0f, 7f, 117f));
            z.gate = At("Arche", z.transform, new Vector3(0f, 7f, 101.9f));
            z.crown = U("INT_Voute", z.transform);
            z.waitSpot = At("Attente", z.transform, new Vector3(0f, 7f, 87f));
            var model = U("INT_Mouton", z.transform);
            var places = new[] { new Vector2(-6.5f, 90.5f), new Vector2(-2.5f, 95f), new Vector2(4.5f, 89f), new Vector2(8.2f, 94.6f), new Vector2(-9f, 96.4f) };
            var lambModel = Object.Instantiate(model.gameObject, z.transform);            // avant d'y poser le moindre script
            z.sheep = places.Select((p, i) =>
            {
                var t = i == 0 ? model : Object.Instantiate(model.gameObject, z.transform).transform;
                t.name = "Mouton_" + (i + 1);
                t.SetPositionAndRotation(new Vector3(p.x, 7f, p.y), Quaternion.Euler(0f, 70f * i, 0f));
                var s = t.gameObject.AddComponent<MoutonNuage>();
                s.lambs = Enumerable.Range(0, 2).Select(j =>
                {
                    var lamb = Object.Instantiate(lambModel, z.transform).transform;
                    lamb.name = $"Agneau_{i + 1}_{j + 1}";
                    lamb.localScale = Vector3.one * 0.62f;
                    return lamb;
                }).ToArray();
                if (i >= 3) s.veil = Reveal("Mouton_Endormi_" + (i + 1), z.transform, new Vector3(p.x, 7.6f, p.y));
                return s;
            }).ToArray();
            Object.DestroyImmediate(lambModel);
            z.steps = Many("INT_Marche_", 5, z.transform);
            z.stepFloors = z.steps.Select((s, i) =>
            {
                var b = Box("Sol_Marche_" + (i + 1), z.transform, new Vector3(s.position.x, 6.85f, s.position.z), new Vector3(2.5f, 0.3f, 1.92f), null, ground);
                Object.DestroyImmediate(b.GetComponent<MeshRenderer>());
                return b.GetComponent<Collider>();
            }).ToArray();
            z.gap = Gap(z.transform, new Vector3(0f, 7f, 108.2f), new Vector3(3f, 2f, 8.4f));
            return z;
        }
    }
}
