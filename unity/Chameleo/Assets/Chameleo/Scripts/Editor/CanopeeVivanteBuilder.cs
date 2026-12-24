using System.Collections.Generic;
using System.Linq;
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
    /// Construit la map 4 « La canopée vivante » (refonte de décembre 2026) sur l'export de blender/scripts/niveau_04_vivante : le ruisseau
    /// tari, le jardin de lune, le défilé des épines, l'ascension dans l'Arbre-Mère, puis la Couronne (fusion, combat contre Venon, paix).
    /// Matériaux et ambiances : CanopeeVivanteBuilder.Matieres.cs. L'ancienne map 4 reste constructible (Niveau04Builder.BuildAncienne).
    /// </summary>
    public static partial class CanopeeVivanteBuilder
    {
        const string ArtDir = ChameleoSetup.Root + "/Art/Niveau04_Canopee", GenDir = ArtDir + "/Genere", Prefix = "niveau_04_vivante", Look = "canopee_vivante";
        const float PlateauY = 9f, HeartY = 14f, CrownY = 44f, VenonScale = 1.28f;
        static readonly Vector3 Lotus = new Vector3(0f, 14.05f, 120.6f), Arena = new Vector3(0f, CrownY, 148f);
        static Transform inter;
        static readonly Dictionary<string, Transform> units = new Dictionary<string, Transform>();

        [MenuItem("Chaméléo/3 ter. Construire la map 4")]
        public static void Build()
        {
            ground = LayerMask.NameToLayer(Layers.GroundName);
            gameplayLayer = LayerMask.NameToLayer(Layers.GameplayName);
            water = LayerMask.NameToLayer(Layers.WaterName);
            genDir = GenDir;
            units.Clear();
            ChameleoSetup.EnsureFolder(GenDir);
            PrepareImportersAt(ArtDir, Prefix);
            PrepareVenon();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            level = new GameObject("Niveau04_Canopee").transform;
            var env = PlaceAt($"{ArtDir}/{Prefix}_environment.fbx");
            var col = PlaceAt($"{ArtDir}/{Prefix}_collisions.fbx");
            var interGo = PlaceAt($"{ArtDir}/{Prefix}_interactive.fbx");
            inter = interGo.transform;
            SetupCollisions(col, false);
            CollectMaterials(env, interGo);
            Materials();
            Shadows(env);
            WidenGorge(env);
            Shadows(interGo);
            foreach (var t in interGo.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameplayLayer;     // jamais estompé par la caméra
            SolidDecor(env, col.transform);
            Physics.SyncTransforms();
            var ambience = Atmosphere();
            var rig = SetupCamera(env.transform);
            KeepGrounds(env);
            rig.offset = new Vector3(0f, 11f, -10f);
            AddAmbience(rig, AmbientParticles.Preset.Leaves);
            gameplay = new GameObject("Gameplay").transform;
            gameplay.SetParent(level);
            var finale = Couronne();
            var ascent = Ascension();
            ambience.lift = ascent;
            var zones = new List<PuzzleZone> { Ruisseau(), Lune(), Epines(), ascent, finale };
            Edges();
            var director = new GameObject("LevelDirector").AddComponent<LevelDirector>();
            director.levelTitle = "Map 4 — La canopée";
            director.nextScene = "Accueil";
            director.zones = zones.ToArray();
            director.coopSpread = 9f;
            director.startSpawn = zones[0].checkpoint;
            director.ambience = Ambience.Canopy;
            new GameObject("HUD").AddComponent<HUD>();
            Physics.SyncTransforms();
            BakeNavMesh();
            SecretsBuilder.Place(director.zones);
            Niveau04Builder.SnapPointsToNavMesh();
            Niveau04Builder.EnsureReachable(finale);
            Report(zones);
            EditorSceneManager.SaveScene(scene, Niveau04Builder.ScenePath);
            SaveNavMesh("NavMesh_Canopee_Vivante");
            Views(rig, ambience, zones);
            ambience.Preview(0);
            EditorSceneManager.SaveScene(scene, Niveau04Builder.ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("CANOPEE_BUILD_DONE");
        }

        // ------------------------------------------------------------------ outils

        /// <summary>
        /// Objet interactif : pivot d'orientation neutre à l'origine de l'objet Blender, qui porte tous ses morceaux (un par matériau).
        /// </summary>
        static Transform U(string name, Transform parent = null)
        {
            if (units.TryGetValue(name, out var known)) return known;
            var parts = inter.Cast<Transform>().Where(t => t.name == name || t.name.StartsWith(name + "__")).ToArray();
            if (parts.Length == 0) { Debug.LogError("CANOPEE objet introuvable : " + name); return units[name] = Empty(name, parent ? parent : gameplay, Vector3.zero).transform; }
            var pivot = Empty(name, parent ? parent : gameplay, parts[0].position).transform;
            pivot.gameObject.layer = gameplayLayer;
            foreach (var p in parts) p.SetParent(pivot, true);
            return units[name] = pivot;
        }

        static Renderer[] R(Transform t) => t.GetComponentsInChildren<Renderer>(true);
        static Renderer[] Glowing(Transform t) => R(t).Where(r => r.sharedMaterials.Any(m => m && m.name == "M_Canopee_Lueur")).ToArray();
        static Vector3 V(float x, float z, float y) => Niveau04Builder.G(x, z, y);

        /// <summary>La rivière au fond de la gorge (palier 3) s'arrêtait net au-dessus du vide : élargie autour de son centre, son bord sort du cadre.</summary>
        static void WidenGorge(GameObject env)
        {
            const float Wide = 3f;
            var river = env.GetComponentsInChildren<Transform>(true).First(t => t.name.StartsWith("Z3_Riviere_Gorge"));
            river.localScale = new Vector3(Wide, 1f, Wide);
            Vector3 middle = river.GetComponent<MeshFilter>().sharedMesh.bounds.center;                       // le décor est tourné : on part du maillage lui-même
            river.localPosition = new Vector3(middle.x, 0f, middle.z) * (1f - Wide);
        }

        static Transform At(string name, Transform parent, Vector3 p) => Empty(name, parent, p).transform;
        static Vector3[] Marks(string prefix) => inter.Cast<Transform>().Where(t => t.name.StartsWith(prefix)).OrderBy(t => t.name).Select(t => t.position).ToArray();

        static T Zone<T>(string name, int index, Vector3 focus, float exitZ, Vector3 gather) where T : PuzzleZone
        {
            var step = GameText.For("Niveau04_Canopee", index, name, name);
            var z = Niveau02Builder.Zone<T>(name, index, step.title, step.instruction);
            z.transform.position = focus;
            z.checkpoint = Spawns("Palier" + index, gameplay, Marks($"PT_Depart_{index}_"));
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

        static RevealPoint Reveal(string name, Transform parent, Vector3 p, int priority = 0)
        {
            var r = Empty(name, parent, p).AddComponent<RevealPoint>();
            r.priority = priority;
            return r;
        }

        static HiddenDanger Danger(string name, Transform parent, Vector3 p, string label)
        {
            var d = Empty(name, parent, p).AddComponent<HiddenDanger>();
            d.label = label;
            return d;
        }

        static Collider Wall(string name, Transform parent, Vector3 center, Vector3 size, float turn = 0f)
        {
            var b = Box(name, parent, center, size, null, gameplayLayer, true, Quaternion.Euler(0f, turn, 0f));
            Object.DestroyImmediate(b.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(b.GetComponent<MeshFilter>());
            return b.GetComponent<Collider>();
        }

        static void Shadows(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                bool light = r.sharedMaterials.Any(m => m && (m.renderQueue >= 2900 || m.name.StartsWith("M_Nappe") || m.name == "M_Canopee_Lueur"));
                r.shadowCastingMode = light || r.name.StartsWith("Loin_") ? ShadowCastingMode.Off : ShadowCastingMode.On;
                if (light) r.receiveShadows = false;
            }
        }

        static readonly string[] Soft = { "Vegetal", "Feuillage", "Fougere", "Touffe" };
        static readonly string[] Solids = { "_Geant_", "_Arbre_", "_Rochers", "Z2_Geants_", "Z4_Levres", "Z4_Tronc_Interieur" };

        /// <summary>Troncs, rochers, champignons géants : on s'y cogne, et les bots les contournent (collision exacte, sans rendu).</summary>
        static void SolidDecor(GameObject env, Transform col)
        {
            foreach (var mf in env.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.name.StartsWith("Loin_") || mf.name.StartsWith("Z3_Arbre") || !Solids.Any(s => mf.name.Contains(s)) || Soft.Any(s => mf.name.Contains(s)) && !mf.name.Contains("Geants")) continue;
                var go = new GameObject("COL_Decor_" + mf.name);
                go.transform.SetParent(col, false);
                go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                go.layer = ground;
                go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }
        }

        static readonly string[] Grounds = { "Z1_Sol", "Z1_Bassin", "Z1_Retenue", "Z1_Falaise", "Z1_Butte", "Z2_Sol", "Z2_Haut__", "Z3_Branche", "Z4_Sol", "Z5_Arene" };

        /// <summary>Les sols ne s'effacent jamais devant la caméra.</summary>
        static void KeepGrounds(GameObject env)
        {
            foreach (var r in env.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!Grounds.Any(g => r.name.StartsWith(g))) continue;
                var c = r.GetComponent<MeshCollider>();
                if (c) Object.DestroyImmediate(c);
                r.gameObject.layer = ground;
            }
        }

        // ------------------------------------------------------------------ palier 1 : le ruisseau tari

        static PuzzleZone Ruisseau()
        {
            var z = Zone<Palier1Ruisseau>("Ruisseau", 1, new Vector3(0f, 0f, 13f), 27.8f, V(0.4f, 31f, 0.55f));
            var boulders = Enumerable.Range(1, 5).Select(i => U("INT_Bouchon_" + i, z.transform)).ToArray();
            z.boulders = boulders;
            z.dam = Force("Bouchon", z.transform, new Vector3(-9.4f, 0.9f, 14.4f), 1.4f, Glowing(boulders[0]));
            z.caleoStand = At("Place_Caleo", z.transform, V(-7.3f, 13.9f, 0f));
            z.buds = Reveal("Nenuphars_Endormis", z.transform, new Vector3(-0.6f, -0.6f, 19.6f));
            z.revealStand = At("Place_Caleane", z.transform, V(-1.4f, 11.8f, 0f));
            z.corollas = new[] { Tread("INT_Corolle_1", z.transform, new Color(1f, 0.7f, 0.25f)), Tread("INT_Corolle_2", z.transform, new Color(1f, 0.7f, 0.25f)) };
            z.gate = U("INT_Vanne", z.transform);
            z.pool = U("INT_Eau_Bassin", z.transform);
            z.pads = Enumerable.Range(1, 4).Select(i => U("INT_Nenuphar_" + i, z.transform)).ToArray();
            z.budModels = Enumerable.Range(1, 4).Select(i => U("INT_Bouton_" + i, z.transform)).ToArray();
            z.padColliders = Enumerable.Range(1, 4).Select(i => Floor("INT_COL_Nenuphar_" + i, z.pads[i - 1])).ToArray();
            z.budGlow = z.budModels.SelectMany(R).ToArray();
            z.jet = R(U("INT_Eau_Gerbe", z.transform));
            z.stream = R(U("INT_Eau_Ruisseau_A", z.transform));
            z.water = Water("Bassin", z.transform, new Vector3(0f, -1.6f, 20.4f), new Vector3(24f, 2.6f, 14f), z.fullY, Vector3.zero, WaterVolume.Mode.Still, 2.5f);
            return z;
        }

        static TreadFlower Tread(string name, Transform parent, Color color)
        {
            var t = U(name, parent);
            var f = t.gameObject.AddComponent<TreadFlower>();
            f.color = color;
            f.glow = R(t);
            return f;
        }

        /// <summary>Collision exportée avec l'objet : invisible, praticable, solidaire de son modèle.</summary>
        static Collider Floor(string name, Transform parent)
        {
            var t = inter.Find(name);
            t.SetParent(parent, true);
            t.gameObject.layer = ground;
            Object.DestroyImmediate(t.GetComponent<MeshRenderer>());
            var c = t.gameObject.AddComponent<MeshCollider>();
            c.sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
            c.convex = true;
            return c;
        }

        // ------------------------------------------------------------------ palier 2 : le jardin de lune

        static PuzzleZone Lune()
        {
            var z = Zone<Palier2Lune>("Lune", 2, new Vector3(0f, 2f, 39f), 54.5f, V(0f, 57f, PlateauY));
            z.plateauY = PlateauY;
            z.chains = new[] { Chain("G", z.transform, new[] { new Vector3(-5.6f, 1.55f, 40.6f), new Vector3(-3.6f, 4.1f, 42.6f), new Vector3(-5.2f, 6.9f, 43.6f) }),
                               Chain("D", z.transform, new[] { new Vector3(5f, 1.55f, 40.6f), new Vector3(3.2f, 4.1f, 42.6f), new Vector3(5f, 6.9f, 43.6f) }) };
            z.garden = At("Jardin", z.transform, V(0f, 36.2f, 0.55f));
            z.veil = Reveal("Champignons_Caches", z.transform, new Vector3(0f, 2.2f, 41f));
            z.leaf = Tread("INT_Feuille_Lune", z.transform, new Color(0.45f, 0.7f, 1f));
            z.leaf.transform.position = new Vector3(3f, PlateauY + 0.04f, 46.2f);   // au bord de la falaise : l'équipe séparée tient dans un cadre plus serré
            z.flower = U("INT_Fleur_Lune", z.transform);
            z.flowerGlow = Glowing(z.flower);
            z.bell = Force("Tige_De_Lune", z.transform, new Vector3(0f, PlateauY + 0.9f, 48f), 1.3f, z.flowerGlow);
            z.caleoStand = At("Place_Caleo", z.transform, V(-0.3f, 46f, PlateauY));
            z.moonLight = Niveau03Builder.PointLight("Clair_De_Lune", z.transform, new Vector3(0f, 12.6f, 44.6f), new Color(0.7f, 0.84f, 1f), 0.6f, 24f);
            z.underCliff = At("Sous_Falaise", z.transform, V(0f, 40.2f, 0.55f));
            z.cameraOffset = new Vector3(0f, 10.5f, -12f);         // la falaise vue de face : ceux du haut et Caléane, restée en bas, dans la même image, plus grands que vus de dessus
            z.cameraFramesHeights = true;
            z.coopSpreadBonus = 10f;         // recul maximal 2,1 : 9 m de falaise plus la distance à la feuille
            return z;
        }

        static Chaine Chain(string side, Transform zone, Vector3[] tops)
        {
            float x = tops[0].x;
            var stem = Empty("Pied_Champignon_" + side, zone, new Vector3(x, 0.7f, tops[0].z)).AddComponent<CapsuleCollider>();
            stem.gameObject.layer = gameplayLayer;
            stem.radius = 0.6f;
            stem.height = 1.7f;
            return new Chaine
            {
                caps = tops.Select((top, i) =>
                {
                    var m = U($"INT_Champi_{side}{i + 1}", zone);
                    return new Tremplin { model = m, renderers = R(m), top = top };
                }).ToArray(),
                foot = At("Pied_" + side, zone, V(x * 0.92f, 38.7f, 0.55f)),
                landing = At("Arrivee_" + side, zone, V(x * 0.85f, 46.4f, PlateauY)),
                poison = Danger("Poison_" + side, zone, new Vector3(x, 1.6f, 40.6f), "champignon vénéneux"),
                stem = stem,
            };
        }

        // ------------------------------------------------------------------ palier 3 : le défilé des épines

        static PuzzleZone Epines()
        {
            var z = Zone<Palier3Epines>("Epines", 3, new Vector3(0f, 11f, 82f), 104.3f, V(0f, 107.4f, HeartY));
            z.shelters = Marks("PT_Abri_").Select((p, i) => At("Abri_" + (i + 1), z.transform, p)).ToArray();
            for (int i = 0; i < 3; i++)
            {
                var shell = U("INT_Coquille_" + (i + 1), z.transform);
                Wall("Coquille_" + (i + 1), shell, shell.position + new Vector3(2.35f, 1.1f, 0f), new Vector3(0.4f, 2.6f, 3.4f));
            }
            var bough = Marks("PT_Branche_").Select((p, i) => At($"Branche_{i:00}", z.transform, p)).ToArray();
            var thorn = U("INT_Epine", z.transform);
            thorn.gameObject.SetActive(false);
            z.thistles = Enumerable.Range(0, 3).Select(i => Thistle(i, z, bough, thorn)).ToArray();
            z.blossoms = Enumerable.Range(1, 3).Select(i => U("INT_ChardonFleur_" + i, z.transform).gameObject).ToArray();
            z.traps = Enumerable.Range(1, 3).Select(i => Trap(i, z.transform)).ToArray();
            z.log = U("INT_Tronc", z.transform);
            Vector3 log = z.log.position;
            z.logPush = Force("Tronc_A_Pousser", z.transform, log, 1f, Glowing(z.log));
            z.logStand = At("Place_Tronc", z.transform, V(log.x, log.z - 1.95f, log.y - 0.7f));
            z.logBlock = Wall("Tronc_Barrage", z.transform, log + Vector3.up * 1.2f, new Vector3(9f, 4.4f, 1.5f));
            var heart = U("INT_Coeur_Epines", z.transform);
            z.heartRenderers = R(heart);
            z.heart = heart.gameObject.AddComponent<ForcePoint>();
            z.heart.radius = 1.3f;
            z.heart.glow = Glowing(heart);
            z.heartVeil = Reveal("Coeur_Cache", z.transform, heart.position + Vector3.up * 0.8f);
            z.heartStand = At("Place_Coeur", z.transform, V(heart.position.x + 0.5f, heart.position.z - 1.9f, heart.position.y));
            z.thornGate = U("INT_Porte_Epines", z.transform);
            z.flowerGate = U("INT_Porte_Fleurs", z.transform);
            z.gateBlock = Wall("Ronces", z.transform, z.thornGate.position + Vector3.up * 2f, new Vector3(10f, 6f, 0.9f));
            var gulf = Empty("Vide_Gorge", z.transform, new Vector3(0f, -9f, 83f)).AddComponent<VoidVolume>();
            gulf.size = new Vector3(120f, 26f, 40f);
            return z;
        }

        static Chardon Thistle(int i, Palier3Epines z, Transform[] bough, Transform thorn)
        {
            float[] from = { 64f, 77.5f, 88.5f }, to = { 77.5f, 88.5f, 100f };
            var t = U("INT_Chardon_" + (i + 1), z.transform);
            var c = t.gameObject.AddComponent<Chardon>();
            c.thorn = thorn;
            c.muzzle = At("Gueule", t, t.position + new Vector3(-2.4f, 2.5f, -0.4f));
            c.shelters = z.shelters;
            c.glow = R(t);
            c.bough = bough;
            c.fromZ = from[i];
            c.toZ = to[i];
            c.delay = 1f + 0.6f * i;
            return c;
        }

        static Dionee Trap(int i, Transform zone)
        {
            string name = "INT_Dionee_" + i;
            var root = At("Dionee_" + i, zone, inter.Find(name + "_G").position);
            var d = root.gameObject.AddComponent<Dionee>();
            d.left = U(name + "_G", root);
            d.right = U(name + "_D", root);
            d.renderers = R(root);
            d.danger = root.gameObject.AddComponent<HiddenDanger>();
            d.danger.label = "dionée";
            var o = root.gameObject.AddComponent<NavMeshObstacle>();       // les bots la contournent
            o.shape = NavMeshObstacleShape.Capsule;
            o.radius = 0.8f;
            o.height = 1.2f;
            o.carving = true;
            return d;
        }

        // ------------------------------------------------------------------ palier 4 : l'ascension

        static Palier4Ascension Ascension()
        {
            var z = Zone<Palier4Ascension>("Ascension", 4, Lotus, 126.8f, V(0f, 129f, CrownY));
            z.lotus = U("INT_Lotus", z.transform);
            var deck = Floor("INT_COL_Lotus", z.lotus);
            deck.gameObject.AddComponent<PlatformCarrier>();
            z.riders = Spawns("Lotus", z.lotus, Enumerable.Range(0, 4).Select(i => Lotus + Quaternion.Euler(0f, 45f + 90f * i, 0f) * Vector3.forward * 1.8f + Vector3.up * 0.05f).ToArray());
            z.baseY = HeartY;
            z.topY = CrownY;
            z.knotHeart = U("INT_Noeud_Coeur", z.transform);
            z.knot = z.knotHeart.gameObject.AddComponent<ForcePoint>();
            z.knot.radius = 1.7f;
            z.knot.glow = Glowing(z.knotHeart);
            z.knotRoots = Enumerable.Range(1, 6).Select(i => U("INT_Noeud_Racine_" + i, z.transform)).ToArray();
            z.sap = SapRain(z.transform);
            z.moorVeil = Reveal("Amarres_Cachees", z.transform, Lotus);
            z.moors = new[] { U("INT_Amarre_Ouest", z.transform), U("INT_Amarre_Est", z.transform) };
            z.bulbs = z.moors.Select((m, i) =>
            {
                var b = Empty("Bulbe", m, m.position + new Vector3(0f, 1.15f, 0f)).AddComponent<PullBulb>();
                b.glow = Glowing(m);
                return b;
            }).ToArray();
            z.branches = Enumerable.Range(1, 3).Select(i =>
            {
                float a = 0.5f + (i - 1) * 1.1f;
                var m = U("INT_Branche_" + i, z.transform);
                return new BrancheTombante { model = m, renderers = R(m), danger = Danger("Chute_" + i, z.transform, Lotus, "branche"), axis = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) };
            }).ToArray();
            var sill = Box("Seuil_Couronne", z.transform, new Vector3(0f, CrownY - 0.17f, 126f), new Vector3(3.6f, 0.3f, 2.4f), null, ground);
            Object.DestroyImmediate(sill.GetComponent<MeshRenderer>());
            var petals = Box("Petales_Couches", z.transform, new Vector3(0f, HeartY - 0.13f, 115.5f), new Vector3(3.4f, 0.2f, 2.6f), null, ground);     // les pétales de devant font marche
            Object.DestroyImmediate(petals.GetComponent<MeshRenderer>());
            z.cameraOffset = new Vector3(0f, 12.5f, -10f);
            z.cameraMinZoom = 1.25f;
            return z;
        }

        /// <summary>Rideau de sève : gouttes lentes et lumineuses, sur toute la largeur du puits.</summary>
        static ParticleSystem SapRain(Transform zone)
        {
            var ps = Empty("Pluie_De_Seve", zone, Lotus + Vector3.up * 18.5f).AddComponent<ParticleSystem>();
            ps.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var main = ps.main;
            main.playOnAwake = false;
            main.startLifetime = 1.15f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = new Color(0.72f, 1f, 0.25f, 0.95f);
            main.maxParticles = 260;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 95f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 5f;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = -7f;
            velocity.x = velocity.z = 0f;
            main.startSpeed = 0.01f;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.09f;
            r.lengthScale = 1.5f;
            r.sharedMaterial = Asset("M_Canopee_Seve", new Material(MaterialLibrary.Particle(true)));
            return ps;
        }

        // ------------------------------------------------------------------ palier 5 : la Couronne

        static FinaleCouronne Couronne()
        {
            var z = Zone<FinaleCouronne>("Couronne", 5, Arena, 400f, V(0f, 144f, CrownY));
            z.staging = Level02.RainbowFinale.Staging.Canopy;
            z.exitLine = z.exitPoint = null;
            z.arena = At("Centre_Arene", z.transform, Arena);
            z.seed = U("INT_Graine", z.transform);
            U("INT_Graine_Coeur", z.seed);
            z.source = At("Source", z.transform, Arena);
            z.sourceRenderers = R(z.seed);
            z.gatherRadius = 8.5f;
            z.socles = Enumerable.Range(0, 4).Select(i => At("Place_" + i, z.transform, V(-3.6f + 2.4f * i, 143.4f, CrownY))).ToArray();
            z.buds = Enumerable.Range(1, 6).Select(i => U("INT_Couronne_Bouton_" + i, z.transform)).ToArray();
            z.blooms = Enumerable.Range(1, 6).Select(i => U("INT_Couronne_Fleur_" + i, z.transform)).ToArray();
            z.waters = level.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Z5_Eau_") || r.name.StartsWith("Z5_Chute_Source") && r.name.EndsWith("Chute")).ToArray();
            z.venomMaterial = Pool();
            z.venon = Serpent("Venon", z);
            z.shadows = new[] { Serpent("Ombre_1", z), Serpent("Ombre_2", z) };
            z.lastRainbow = Rainbow(z.transform);
            z.fusion = ArcEnCielBuilder.Build(z.transform, Arena);
            z.fusion.bossTime = 0f;                                    // le combat suit : plus d'annonce
            z.fusion.meetForward = 4.5f;
            z.fusion.creature.height = HeroHeight;
            z.fusion.veils = new Renderer[0];
            var fall = Empty("Vide_Sous_La_Couronne", z.transform, new Vector3(0f, 27f, 158f)).AddComponent<VoidVolume>();
            fall.size = new Vector3(90f, 22f, 40f);
            for (int i = 0; i < 22; i++)
            {
                float a = -90f + 360f * i / 22f;
                if (Mathf.Abs(Mathf.DeltaAngle(a, -90f)) < 24f) continue;                   // l'arrivée du lotus
                Wall("Rebord_" + i, z.transform, Arena + Venon.Dir(a) * 16.6f + Vector3.up * 1.6f, new Vector3(0.4f, 4f, 5f), -a);
            }
            return z;
        }

        const float HeroHeight = 4.6f;

        static Venon Serpent(string name, FinaleCouronne z)
        {
            var root = At(name, z.transform, Arena);
            root.localScale = Vector3.one * VenonScale;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(VenonFbx), root);
            go.name = "Modele";
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => m && m.name.Contains("Lueur") ? venomGlow : venomSkin).ToArray();
                r.gameObject.layer = gameplayLayer;
                r.enabled = false;
            }
            var v = root.gameObject.AddComponent<Venon>();
            v.arena = z.arena;
            return v;
        }

        static Transform Rainbow(Transform parent)
        {
            var go = new GameObject("Dernier_Arc_En_Ciel", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent);
            go.transform.position = Arena + new Vector3(0f, -4f, 26f);
            go.GetComponent<MeshFilter>().sharedMesh = SaveMesh(ProceduralMeshes.Rainbow(27f, 5f, 72), "Dernier_Arc");
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = Asset("M_Canopee_Iris", new Material(MaterialLibrary.VertexColor(false)));
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        // ------------------------------------------------------------------ bords et contrôle

        /// <summary>Haies infranchissables : on ne quitte pas la clairière à travers les fourrés ; seuls la branche et la gorge sont ouverts.</summary>
        static void Edges()
        {
            var root = At("Lisieres", gameplay, Vector3.zero);
            foreach (float s in new[] { -1f, 1f })
            {
                Wall("Z1", root, new Vector3(s * 12.9f, 2f, 7f), new Vector3(0.5f, 9f, 43f));
                Wall("Z2", root, new Vector3(s * 13.2f, 4f, 36f), new Vector3(0.5f, 9f, 19f));
                Wall("Z2_Haut", root, new Vector3(s * 11.9f, 11f, 53.4f), new Vector3(0.5f, 6f, 17f));
                Wall("Z4", root, new Vector3(s * 10f, 16f, 109f), new Vector3(0.5f, 6f, 9f));
                Wall("Z2_Bout", root, new Vector3(s * 7.6f, 11f, 61.2f), new Vector3(9f, 6f, 0.5f));
                Wall("Z4_Bout", root, new Vector3(s * 6.9f, 16f, 104.2f), new Vector3(7f, 6f, 0.5f));
            }
            Wall("Z1_Fond", root, new Vector3(0f, 2f, -13.6f), new Vector3(27f, 7f, 0.5f));
            var under = Empty("Vide_Sous_La_Foret", gameplay, new Vector3(0f, -20f, 60f)).AddComponent<VoidVolume>();
            under.size = new Vector3(320f, 20f, 420f);
        }

        /// <summary>Contrôle à la construction : chaque palier se parcourt à pied (hors tremplins et lotus), et l'on ressort du bassin à sec.</summary>
        static void Report(List<PuzzleZone> zones)
        {
            var path = new NavMeshPath();
            string Try(Vector3 a, Vector3 b)
            {
                if (!NavMesh.SamplePosition(a, out var from, 2f, NavMesh.AllAreas)) return "départ hors navigation";
                if (!NavMesh.SamplePosition(b, out var to, 2f, NavMesh.AllAreas)) return "arrivée hors navigation";
                NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path);
                return path.status == NavMeshPathStatus.PathComplete ? "relié" : $"COUPÉ en {path.corners.LastOrDefault()}";
            }
            foreach (var z in zones)
                if (z.exitPoint) Debug.Log($"CANOPEE_CHEMIN palier {z.index} : {Try(z.checkpoint.points[0].position, z.exitPoint.position)}");
            var gaps = new List<string>();
            Vector3 before = new Vector3(0f, PlateauY, 57f);
            foreach (var p in zones[2].GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Branche_")).OrderBy(t => t.name).Select(t => t.position))
            {
                string step = Try(before, p);
                if (step != "relié") gaps.Add($"{before} → {p} : {step}");
                before = p;
            }
            Debug.Log($"CANOPEE_BRANCHE {(gaps.Count == 0 ? "continue" : string.Join(" ; ", gaps))}");
            Debug.Log($"CANOPEE_CHEMIN départ 4 → lotus : {Try(zones[3].checkpoint.points[0].position, Lotus)} ; haut du jardin : {Try(new Vector3(-4f, PlateauY, 47.2f), zones[1].exitPoint.position)}");
            Debug.Log($"CANOPEE_CHEMIN fond du bassin → départ 1 : {Try(new Vector3(0f, -2f, 19f), zones[0].checkpoint.points[0].position)}");
        }
    }
}
