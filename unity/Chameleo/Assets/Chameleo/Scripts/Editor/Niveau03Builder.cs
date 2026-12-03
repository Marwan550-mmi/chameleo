using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chameleo.Level02;
using Chameleo.Level03;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Construit la map 3 « Les grottes de cristal » sur le décor GLB de l'équipe (Cameleo_Export/glb map 3, converti en FBX par
    /// SourceArt/export_environment_fbx.py). Les énigmes suivent la fiche « Lumière · Prudence » (blender/levels/niveau_03_NOTES.md),
    /// adaptées à la géométrie de ce décor. Coordonnées Unity : x latéral, y hauteur, z progression (Blender x, z, y).
    /// </summary>
    public static class Niveau03Builder
    {
        public const string ScenePath = ChameleoSetup.Map3Scene;
        const string ArtDir = ChameleoSetup.Root + "/Art/Niveau03";
        const string GenDir = ArtDir + "/Genere";
        const string FbxPath = ArtDir + "/niveau_03_cristal.fbx";
        const float Ledge = 4f;                       // hauteur de la corniche haute de la salle 2
        const float AnchorAbove = 4.6f;               // accroches de balancement au-dessus du sol d'élan (comme la map 2)

        static readonly string[] Solid = { "_Ground", "_Platform", "_Bridge", "_Ledge", "_Ramp", "_Pillar", "_Wall", "_Deco_Rock", "_Deco_Stalagmite",
                                           "_Deco_CrystalWall", "_Deco_PillarCrystal", "_Deco_Barrels", "_Deco_PoolRim", "_Deco_Corniche", "_Deco_Scaffold" };
        static readonly Color Orange = new Color(1f, 0.55f, 0.15f), Bleu = new Color(0.25f, 0.55f, 1f), Vert = new Color(0.3f, 0.85f, 0.35f), Violet = new Color(0.7f, 0.42f, 1f);
        internal static Mesh crystalMesh, coneMesh, ringMesh;

        [MenuItem("Chaméléo/3 bis. Construire la map 3")]
        public static void Build()
        {
            ground = LayerMask.NameToLayer(Layers.GroundName);
            gameplayLayer = LayerMask.NameToLayer(Layers.GameplayName);
            water = LayerMask.NameToLayer(Layers.WaterName);
            genDir = GenDir;
            ChameleoSetup.EnsureFolder(GenDir);
            PrepareImporter();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            level = new GameObject("Niveau03_GrottesCristal").transform;
            var env = PlaceCave();
            SetupCollisions3(env);
            CollectMaterials(env);
            SetupMaterials3();
            Physics.SyncTransforms();
            SetupLighting3(env);
            var rig = SetupCamera(env.transform);
            AddAmbience(rig, AmbientParticles.Preset.CrystalDust);
            var cam = rig.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.07f);
            gameplay = new GameObject("Gameplay").transform;
            gameplay.SetParent(level);
            crystalMesh = SaveMesh(CrystalMesh(), "Cristal_Prisme");
            coneMesh = SaveMesh(ConeMesh(0.5f, 1f, 7), "Stalactite_Cone");
            ringMesh = SaveMesh(Torus(0.32f, 0.07f), "Anneau_Accroche_M3");

            var zones = new List<PuzzleZone> { Palier1(), Palier2(), Palier3(), Palier4(), Palier5(), Palier6(), Final() };
            var director = new GameObject("LevelDirector").AddComponent<LevelDirector>();
            director.levelTitle = "Map 3 — Les grottes de cristal";
            director.nextScene = "Niveau04_Canopee";
            director.zones = zones.ToArray();
            director.startSpawn = Spawns("Depart", gameplay, P(-3f, 6f), P(-1f, 6f), P(1f, 6f), P(3f, 6f));
            new GameObject("HUD").AddComponent<HUD>();
            BakeNavMesh();
            EditorSceneManager.SaveScene(scene, ScenePath);
            SaveNavMesh("NavMesh_Niveau03");
            Captures(rig, zones, "n3", new Vector3(70f, 150f, 120f), new Vector3(0f, 0f, 150f));
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("NIVEAU03_BUILD_DONE");
        }

        static Vector3 P(float x, float z, float y = 0f) => new Vector3(x, y, z);

        // ------------------------------------------------------------------ décor

        static void PrepareImporter()
        {
            string matDir = ArtDir + "/Materials";
            ChameleoSetup.EnsureFolder(matDir);
            var mi = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            bool dirty = mi.importLights || mi.importCameras || mi.importAnimation || !mi.isReadable;
            mi.importLights = false;
            mi.importCameras = false;
            mi.importAnimation = false;
            mi.isReadable = true;                     // MeshCollider sur les sols et parois du décor
            if (dirty) mi.SaveAndReimport();
            bool extracted = false;
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Material>().ToArray())
            {
                string target = $"{matDir}/{m.name}.mat";
                if (File.Exists(target)) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(m), AssetDatabase.LoadAssetAtPath<Material>(target));
                else AssetDatabase.ExtractAsset(m, target);
                extracted = true;
            }
            if (extracted) mi.SaveAndReimport();
        }

        static GameObject PlaceCave()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "Decor_Grottes_Cristal";
            go.transform.SetParent(level);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            // Vérification des axes : le pont de la salle 1 doit être à z ≈ 35, la plateforme latérale à x ≈ +10.
            var bridge = Find(go, "S1_Bridge_01");
            if (bridge && bridge.bounds.center.z < 0f) go.transform.rotation = Quaternion.identity;
            var side = Find(go, "S1_Platform_01");
            if (side && side.bounds.center.x < 0f) go.transform.localScale = new Vector3(-1f, 1f, 1f);
            Debug.Log($"NIVEAU03_AXES pont={(bridge ? bridge.bounds.center.ToString() : "?")} plateforme={(side ? side.bounds.center.ToString() : "?")}");
            return go;
        }

        static Renderer Find(GameObject root, string name) =>
            root.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == name || r.name.StartsWith(name + "."));

        static void SetupCollisions3(GameObject env)
        {
            int n = 0;
            foreach (var mf in env.GetComponentsInChildren<MeshFilter>(true))
            {
                var go = mf.gameObject;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                if (!Solid.Any(go.name.Contains)) continue;
                var mc = go.GetComponent<MeshCollider>();
                if (!mc) mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                go.layer = ground;
                n++;
            }
            Debug.Log($"NIVEAU03_COLLISIONS {n}");
            SealSeams(env);
        }

        /// <summary>Les sols du décor sont des blocs juxtaposés : une fente de quelques millimètres entre deux blocs coupe le NavMesh
        /// (érodé du rayon des bots de chaque côté) et fait douter BotBrain.SafeAhead. Des raccords invisibles comblent ces fentes.</summary>
        static void SealSeams(GameObject env)
        {
            string[] floors = { "_Ground_", "_Bridge_", "_Platform_", "_Ledge_", "_Ramp_" };
            var parts = env.GetComponentsInChildren<Renderer>(true).Where(r => floors.Any(r.name.Contains)).ToList();
            var root = new GameObject("Raccords_Sols").transform;
            root.SetParent(level);
            Physics.SyncTransforms();
            int n = 0;
            foreach (var a in parts)
                foreach (var b in parts)
                {
                    if (a == b || Mathf.Abs(a.bounds.max.z - b.bounds.min.z) > 0.35f) continue;
                    float x0 = Mathf.Max(a.bounds.min.x, b.bounds.min.x), x1 = Mathf.Min(a.bounds.max.x, b.bounds.max.x);
                    if (x1 - x0 < 0.5f) continue;
                    float edge = (a.bounds.max.z + b.bounds.min.z) * 0.5f, x = (x0 + x1) * 0.5f;
                    // hauteur réelle du sol de chaque côté de la jointure (une rampe n'a pas la hauteur de sa boîte englobante)
                    float? ha = SurfaceY(a, x, edge - 0.3f), hb = SurfaceY(b, x, edge + 0.3f);
                    if (ha == null || hb == null || Mathf.Abs(ha.Value - hb.Value) > 0.35f) continue;
                    float top = Mathf.Min(ha.Value, hb.Value) - 0.03f;
                    var seam = new GameObject("Raccord_" + n++, typeof(BoxCollider));
                    seam.layer = ground;
                    seam.transform.SetParent(root);
                    seam.transform.position = new Vector3(x, top - 0.2f, edge);
                    seam.GetComponent<BoxCollider>().size = new Vector3(x1 - x0, 0.4f, 0.9f);
                }
            Debug.Log($"NIVEAU03_RACCORDS {n}");
        }

        static float? SurfaceY(Renderer part, float x, float z)
        {
            var col = part.GetComponent<Collider>();
            if (!col) return null;
            return col.Raycast(new Ray(new Vector3(x, 60f, z), Vector3.down), out var hit, 200f) ? hit.point.y : (float?)null;
        }

        static void SetupMaterials3()
        {
            var ondes = AssetDatabase.LoadAssetAtPath<Texture2D>(ChameleoSetup.Root + "/Art/Niveau02/Textures/T_Eau_Ondes.png");
            var flux = AssetDatabase.LoadAssetAtPath<Texture2D>(ChameleoSetup.Root + "/Art/Niveau02/Textures/T_Cascade_Flux.png");
            var anim = new GameObject("Animations_Eau").transform;
            anim.SetParent(level);
            foreach (var kv in mats.ToList())
            {
                var m = kv.Value;
                string n = kv.Key;
                if (!m || !m.HasProperty("_BaseColor")) continue;
                Color c = m.GetColor("_BaseColor");
                m.SetFloat("_Smoothness", n.StartsWith("M_Rock") ? 0.12f : 0.3f);
                if (n.StartsWith("M_Crystal"))
                {
                    m.SetFloat("_Smoothness", 0.85f);
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", c * 0.55f);
                }
                else if (n == "M_LanternGlow")
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.4f) * 2.6f);
                }
                else if (n == "M_Water" || n == "M_Foam" || n == "M_Puddle")
                {
                    c.a = n == "M_Foam" ? 0.6f : n == "M_Puddle" ? 0.55f : 0.8f;
                    m.SetColor("_BaseColor", c);
                    m.SetFloat("_Smoothness", 0.92f);
                    MaterialLibrary.MakeTransparent(m, false);
                    if (n == "M_Water" && ondes)
                    {
                        m.SetTexture("_BaseMap", flux ? flux : ondes);
                        var s = new GameObject("Defilement_" + n).AddComponent<UVScroller>();
                        s.transform.SetParent(anim);
                        s.material = m;
                        s.speed = new Vector2(0f, 0.6f);
                    }
                }
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
        }

        static void SetupLighting3(GameObject env)
        {
            var moon = ChameleoSetup.CreateSun(new Vector3(62f, -25f, 0f), 0.55f);
            moon.color = new Color(0.62f, 0.72f, 1f);
            moon.transform.SetParent(level);
            RenderSettings.sun = moon;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.27f, 0.31f, 0.5f);
            RenderSettings.ambientEquatorColor = new Color(0.2f, 0.22f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.08f, 0.13f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.05f, 0.06f, 0.12f);
            RenderSettings.fogStartDistance = 40f;
            RenderSettings.fogEndDistance = 170f;
            var lights = new GameObject("Lumieres_Lanternes").transform;
            lights.SetParent(level);
            int i = 0;
            foreach (var r in env.GetComponentsInChildren<Renderer>(true).Where(r => r.name.Contains("Lantern_Glass")))
                PointLight($"Lanterne_{i++}", lights, r.bounds.center, new Color(1f, 0.74f, 0.45f), 2.4f, 9f);
            var volume = new GameObject("PostTraitement", typeof(Volume)).GetComponent<Volume>();
            volume.transform.SetParent(level);
            volume.isGlobal = true;
            volume.sharedProfile = Profile("PP_Niveau03", 1.15f, 12f, 16f, 0.28f, -8f, 0.15f);   // grotte froide, cristaux lumineux
            var colors = new GameObject("PostTraitement_Couleurs", typeof(Volume)).GetComponent<Volume>();
            colors.transform.SetParent(level);
            colors.isGlobal = true;
            colors.priority = 1f;
            colors.weight = 0f;
            colors.sharedProfile = Profile("PP_Niveau03_Finale", 1.9f, 14f, 40f, 0.12f);
        }

        internal static Light PointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range)
        {
            var l = Empty(name, parent, pos).AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        // ------------------------------------------------------------------ éléments fabriqués

        internal static Material Glow(string name, Color c, float emission, float alpha = 1f)
        {
            var m = ChameleoSetup.SaveMaterial(name, new Color(c.r, c.g, c.b, alpha), 0.9f, alpha < 1f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Pose un maillage centré sur <paramref name="center"/> et mis à la taille <paramref name="size"/>.</summary>
        internal static GameObject MeshAt(string name, Transform parent, Mesh mesh, Material mat, Vector3 center, Vector3 size, Quaternion? rot = null, int layer = 0)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent);
            go.layer = layer;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var b = mesh.bounds;
            var scale = new Vector3(size.x / Mathf.Max(0.01f, b.size.x), size.y / Mathf.Max(0.01f, b.size.y), size.z / Mathf.Max(0.01f, b.size.z));
            go.transform.localScale = scale;
            go.transform.rotation = rot ?? Quaternion.identity;
            go.transform.position = center - go.transform.rotation * Vector3.Scale(b.center, scale);
            return go;
        }

        /// <summary>Amas de cristaux (un grand et deux petits penchés), posé au sol en <paramref name="foot"/>.</summary>
        internal static Renderer Crystal(string name, Transform parent, Vector3 foot, Material mat, float height)
        {
            var root = Empty(name, parent, foot).transform;
            var main = MeshAt("Cristal", root, crystalMesh, mat, foot + Vector3.up * height * 0.5f, new Vector3(height * 0.34f, height, height * 0.34f));
            MeshAt("Eclat_A", root, crystalMesh, mat, foot + new Vector3(0.22f, height * 0.25f, 0.1f) * 1f, new Vector3(height * 0.18f, height * 0.5f, height * 0.18f), Quaternion.Euler(0f, 0f, -28f));
            MeshAt("Eclat_B", root, crystalMesh, mat, foot + new Vector3(-0.2f, height * 0.2f, -0.12f), new Vector3(height * 0.15f, height * 0.4f, height * 0.15f), Quaternion.Euler(18f, 0f, 24f));
            return main.GetComponent<Renderer>();
        }

        /// <summary>Socle de cristal : plaque de pression + cristal de couleur.</summary>
        internal static PressurePlate Pedestal(string name, Transform parent, Vector3 pos, Color color, out Renderer crystal)
        {
            var root = Empty(name, parent, pos);
            var plate = root.AddComponent<PressurePlate>();
            plate.size = new Vector2(1.5f, 1.5f);
            plate.activeColor = color;
            Prim(PrimitiveType.Cylinder, "Socle", root.transform, pos + Vector3.up * 0.06f, new Vector3(1.7f, 0.06f, 1.7f), Mat("M_Rock_S1", new Color(0.4f, 0.4f, 0.45f)), 0, false);
            var top = Prim(PrimitiveType.Cylinder, "Dessus", root.transform, pos + Vector3.up * 0.13f, new Vector3(1.3f, 0.02f, 1.3f), Glow($"M3_Plaque_{name}", color * 0.6f, 0.3f), 0, false);
            plate.plateTop = top.transform;
            plate.glow = top.GetComponent<Renderer>();
            crystal = Crystal("Cristal", root.transform, pos + new Vector3(0f, 0.1f, 0.95f), Glow($"M3_Cristal_{name}", color, 1.4f), 1.4f);
            return plate;
        }

        /// <summary>Accroche de langue suspendue à une stalactite.</summary>
        internal static TongueAnchor Anchor(string name, Transform parent, Vector3 pos, TongueTargetKind kind, Vector3 swingDir, Transform landing = null, float hang = 6f)
        {
            var a = Empty(name, parent, pos);
            var ring = new GameObject("Anneau", typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(a.transform, false);
            ring.GetComponent<MeshFilter>().sharedMesh = ringMesh;
            var gold = Glow("M3_Anneau_Cristal", new Color(0.55f, 0.95f, 1f), 1.2f);
            ring.GetComponent<MeshRenderer>().sharedMaterial = gold;
            ring.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(swingDir, Vector3.up));
            MeshAt("Stalactite", a.transform, coneMesh, Mat("M_Rock_S2", new Color(0.35f, 0.35f, 0.42f)), pos + Vector3.up * (0.45f + hang * 0.5f), new Vector3(1.1f, hang, 1.1f));
            MeshAt("Cristal_Pointe", a.transform, crystalMesh, Glow("M3_Cristal_Cyan", new Color(0.45f, 0.95f, 1f), 1.6f), pos + Vector3.up * 0.75f, new Vector3(0.28f, 0.7f, 0.28f), Quaternion.Euler(180f, 0f, 0f));
            var anchor = a.AddComponent<TongueAnchor>();
            anchor.kind = kind;
            anchor.swingDirection = swingDir;
            anchor.landingPoint = landing;
            anchor.highlight = ring.GetComponent<MeshRenderer>();
            return anchor;
        }

        static void VoidZone(string name, Transform parent, Vector3 center, Vector3 size)
        {
            var v = Empty(name, parent, center).AddComponent<VoidVolume>();
            v.size = size;
        }

        static T Zone3<T>(string name, int index, string title, string objective, Vector3 focus, params Vector3[] spawn) where T : PuzzleZone
        {
            var z = Zone<T>(name, index, title, objective);
            z.transform.position = focus;
            z.checkpoint = Spawns("Palier" + index, z.transform, spawn);
            return z;
        }

        static void Exit(PuzzleZone z, float lineZ, Vector3 gather, float y = 0f)
        {
            z.exitLine = Line("Sortie", z.transform, new Vector3(0f, y, lineZ), Vector3.forward);
            z.exitPoint = Empty("Rassemblement", z.transform, gather).transform;
        }

        // ------------------------------------------------------------------ palier 1 : le pont de cristal (gouffre z 14 → 24)

        static PuzzleZone Palier1()
        {
            var z = Zone3<Palier1PontCristal>("PontDeCristal", 1, "Le pont de cristal",
                "Un seul cristal fait apparaître le pont au-dessus du gouffre. Tenez-le pendant que les autres passent.",
                P(0f, 15f), P(-3f, 6f), P(-1f, 6f), P(1f, 6f), P(3f, 6f));
            var decoys = new List<PressurePlate>();
            decoys.Add(Pedestal("Orange", z.transform, P(-9f, 11.3f), Orange, out _));
            var near = Pedestal("Violet", z.transform, P(-5f, 11.3f), Violet, out var violetCrystal);
            decoys.Add(Pedestal("Bleu", z.transform, P(5f, 11.3f), Bleu, out _));
            decoys.Add(Pedestal("Vert", z.transform, P(9f, 11.3f), Vert, out _));
            var far = Pedestal("Relais", z.transform, P(4.5f, 27f), Violet, out _);
            var root = Empty("Pont_De_Cristal", z.transform, P(0f, 18.9f, -0.25f));
            var deck = Box("Tablier", root.transform, P(0f, 18.9f, -0.25f), new Vector3(3.2f, 0.5f, 11.4f), Glow("M3_Pont_Cristal", Violet, 1.1f, 0.7f), ground);
            var ghost = Box("Pont_Fantome", root.transform, P(0f, 18.9f, -0.02f), new Vector3(3.2f, 0.03f, 11.4f), Glow("M3_Pont_Fantome", Violet, 0.4f, 0.12f), 0, false);
            for (int i = 0; i < 6; i++)
                for (int side = -1; side <= 1; side += 2)
                    MeshAt("Eclat", deck.transform.parent, crystalMesh, Glow("M3_Pont_Cristal", Violet, 1.1f, 0.7f), P(1.45f * side, 14.2f + i * 1.9f, 0.25f), new Vector3(0.25f, 0.6f, 0.25f), Quaternion.Euler(0f, 0f, -12f * side));
            var bridge = root.AddComponent<HeldBridge>();
            bridge.plates = new[] { near, far };
            bridge.colliders = new[] { deck.GetComponent<Collider>() };
            bridge.solid = root.GetComponentsInChildren<Renderer>().Where(r => r.gameObject != ghost).ToArray();
            bridge.ghost = ghost;
            z.bridge = bridge;
            z.nearPlate = near;
            z.farPlate = far;
            z.decoys = decoys.ToArray();
            z.bridgeStart = Empty("Entree_Pont", z.transform, P(0f, 13.4f)).transform;
            z.bridgeEnd = Empty("Sortie_Pont", z.transform, P(0f, 24.4f)).transform;
            var hints = z.gameObject.AddComponent<HintDirector>();
            hints.levelTimes = new[] { 0f, 30f, 60f };
            hints.levelFailures = new[] { 0, 1, 3 };
            var h = Empty("Indice_Cristal_Violet", z.transform, near.transform.position + Vector3.up).AddComponent<RevealHint>();
            h.director = hints;
            h.color = Violet;
            h.glowRenderers = new[] { violetCrystal, near.glow };
            h.caption = "Ce cristal résonne avec le gouffre…";
            PointLight("Lueur_Gouffre", z.transform, P(0f, 19f, -5f), Violet, 1.4f, 8f);
            VoidZone("Vide_Gouffre_1", z.transform, P(0f, 19f, -10f), new Vector3(40f, 14f, 10.2f));
            Exit(z, 25.2f, P(0f, 27.8f));
            return z;
        }

        // ------------------------------------------------------------------ palier 2 : le cristal bloquant (couloir z 48 → 56)

        static PuzzleZone Palier2()
        {
            var z = Zone3<Palier2CristalBloquant>("CristalBloquant", 2, "Le cristal bloquant",
                "Un amas de cristal ferme le couloir. Seul Caléo, le plus fort, peut le briser.",
                P(0f, 45f), P(-3f, 27f), P(-1f, 27f), P(1f, 27f), P(3f, 27f));
            var root = Empty("Cristal_Bloquant", z.transform, P(0f, 49.2f, 1.8f));
            root.layer = gameplayLayer;
            var box = root.AddComponent<BoxCollider>();
            box.size = new Vector3(6.4f, 3.6f, 1.6f);
            var blue = Glow("M3_Cristal_Bloquant", new Color(0.45f, 0.8f, 1f), 1.3f);
            for (int i = 0; i < 7; i++)
            {
                float x = -2.7f + i * 0.9f;
                float h = 2.2f + (i % 3) * 0.7f;
                MeshAt($"Cristal_{i}", root.transform, crystalMesh, blue, P(x, 49.2f + (i % 2) * 0.3f, h * 0.5f), new Vector3(0.9f, h, 0.9f), Quaternion.Euler(0f, i * 25f, (i - 3) * 6f), gameplayLayer);
            }
            var crystal = root.AddComponent<BreakableCrystal>();
            crystal.mainCollider = box;
            crystal.color = new Color(0.45f, 0.8f, 1f);
            z.wall = crystal;
            z.caleoStand = Empty("Place_Caleo", z.transform, P(0f, 47.7f)).transform;
            z.waitPoint = Empty("Attente", z.transform, P(0f, 44.6f)).transform;
            PointLight("Lueur_Cristal", z.transform, P(0f, 47.5f, 2.5f), new Color(0.45f, 0.8f, 1f), 3f, 8f);
            VoidZone("Vide_Gouffre_Pont", z.transform, P(0f, 35f, -10f), new Vector3(40f, 14f, 10f));
            Exit(z, 57f, P(0f, 59.6f));
            return z;
        }

        // ------------------------------------------------------------------ palier 3 : gouffre de la cascade et corniche haute

        static PuzzleZone Palier3()
        {
            var z = Zone3<CrossingCourse>("Cascade", 3, "Le gouffre de la cascade",
                "Balancez-vous aux stalactites au-dessus du gouffre, puis hissez-vous à la langue sur la corniche haute.",
                P(0f, 72f), P(-3f, 59f), P(-1f, 59f), P(1f, 59f), P(3f, 59f));
            var takeoff = Line("Elan_Cascade", z.transform, P(0f, 63.4f), Vector3.forward);
            var swing = new Crossing
            {
                takeoff = takeoff,
                landing = Empty("Reception_Cascade", z.transform, P(0f, 76.6f)).transform,
                anchors = new[]
                {
                    Anchor("Accroche_Cascade_1", z.transform, P(0f, 67.1f, AnchorAbove), TongueTargetKind.Swing, Vector3.forward),
                    Anchor("Accroche_Cascade_2", z.transform, P(0f, 71.5f, AnchorAbove), TongueTargetKind.Swing, Vector3.forward),
                },
            };
            var top = Empty("Arrivee_Corniche", z.transform, P(0f, 81.6f, Ledge)).transform;
            var hoist = new Crossing
            {
                takeoff = Empty("Pied_De_La_Corniche", z.transform, P(0f, 78.9f)).transform,
                landing = top,
                anchors = new[] { Anchor("Anneau_Corniche", z.transform, P(0f, 79.9f, 5.3f), TongueTargetKind.Grapple, Vector3.forward, top, 1.2f) },
                grapple = true,
            };
            z.crossings = new[] { swing, hoist };
            VoidZone("Vide_Gouffre_Cascade", z.transform, P(0f, 69.2f, -10f), new Vector3(30f, 14f, 9.6f));
            Exit(z, 82.2f, P(0f, 85f, Ledge), Ledge);
            return z;
        }

        // ------------------------------------------------------------------ palier 4 : le pont effondré (deux gouffres sur la corniche haute)

        static PuzzleZone Palier4()
        {
            var z = Zone3<CrossingCourse>("PontEffondre", 4, "Le pont effondré",
                "Le pont de corde s'est effondré : traversez les deux gouffres en vous balançant de stalactite en stalactite.",
                P(0f, 106f, Ledge), P(-2f, 85f, Ledge), P(-0.7f, 85f, Ledge), P(0.7f, 85f, Ledge), P(2f, 85f, Ledge));
            Crossing Swing(string name, float takeoffZ, float landingZ, params float[] anchorsZ) => new Crossing
            {
                takeoff = Line("Elan_" + name, z.transform, P(0f, takeoffZ, Ledge), Vector3.forward),
                landing = Empty("Reception_" + name, z.transform, P(0f, landingZ, Ledge)).transform,
                anchors = anchorsZ.Select((a, i) => Anchor($"Accroche_{name}_{i + 1}", z.transform, P(0f, a, Ledge + AnchorAbove), TongueTargetKind.Swing, Vector3.forward)).ToArray(),
            };
            z.crossings = new[]
            {
                Swing("Gouffre_Nord", 89.1f, 106.6f, 92.8f, 97.2f, 101.6f),
                Swing("Gouffre_Sud", 109.2f, 126.4f, 112.9f, 117.3f, 121.7f),
            };
            VoidZone("Vide_Gouffre_Nord", z.transform, P(0f, 97f, -6f), new Vector3(30f, 14f, 14f));
            VoidZone("Vide_Gouffre_Sud", z.transform, P(0f, 116.5f, -6f), new Vector3(30f, 14f, 12.8f));
            Exit(z, 124f, P(0f, 127.5f, Ledge), Ledge);
            return z;
        }

        // ------------------------------------------------------------------ palier 5 : la chose qui vit dans le noir (caverne z 139 → 179)

        static PuzzleZone Palier5()
        {
            var z = Zone3<ShelterCrossing>("ChoseDuNoir", 5, "La chose qui vit dans le noir",
                "Quelque chose rôde au plafond. Avancez de niche en niche et camouflez-vous contre les cristaux quand son ombre apparaît.",
                P(0f, 159f), P(-3f, 141f), P(-1f, 141f), P(1f, 141f), P(3f, 141f));
            var niches = new[]
            {
                P(-8.6f, 147f), P(-1.0f, 151f), P(4.9f, 151f), P(8.6f, 155f), P(1.0f, 165f), P(-4.9f, 165f), P(-8.6f, 167f), P(8.6f, 173f),
            }.Select((p, i) => Empty($"Niche_{i + 1}", z.transform, p).transform).ToArray();
            foreach (var n in niches)
            {
                PointLight("Lueur_" + n.name, n, n.position + Vector3.up * 1.6f, new Color(0.35f, 0.65f, 1f), 1.6f, 4.5f);
                Prim(PrimitiveType.Cylinder, "Marque", n, n.position + Vector3.up * 0.02f, new Vector3(2.2f, 0.01f, 2.2f), Glow("M3_Niche", new Color(0.35f, 0.65f, 1f), 0.5f, 0.35f), 0, false);
            }
            var predator = BuildCreature(z.transform, niches);
            z.predator = predator;
            z.route = new[] { niches[0], niches[1], niches[4], niches[7], Empty("Sortie_Caverne", z.transform, P(0f, 181.5f)).transform };
            Exit(z, 180.5f, P(0f, 183.6f));
            return z;
        }

        static DivingPredator BuildCreature(Transform parent, Transform[] shelters)
        {
            var root = Empty("Chose_Du_Noir", parent, P(0f, 159f, 11f));
            var body = Empty("Corps", root.transform, root.transform.position).transform;
            var dark = ChameleoSetup.SaveMaterial("M3_Creature", new Color(0.07f, 0.05f, 0.11f), 0.6f);
            var eye = Glow("M3_Creature_Yeux", new Color(0.75f, 1f, 0.3f), 3f);
            Prim(PrimitiveType.Capsule, "Tronc", body, body.position, new Vector3(0.9f, 0.8f, 0.9f), dark, 0, false, Quaternion.Euler(90f, 0f, 0f));
            Prim(PrimitiveType.Sphere, "Tete", body, body.position + new Vector3(0f, 0.1f, 0.85f), new Vector3(0.7f, 0.55f, 0.7f), dark, 0, false);
            for (int s = -1; s <= 1; s += 2)
            {
                Prim(PrimitiveType.Cube, "Aile", body, body.position + new Vector3(1.25f * s, 0.15f, -0.1f), new Vector3(1.9f, 0.05f, 1.1f), dark, 0, false, Quaternion.Euler(0f, 0f, 14f * s));
                Prim(PrimitiveType.Sphere, "Oeil", body, body.position + new Vector3(0.17f * s, 0.2f, 1.13f), Vector3.one * 0.13f, eye, 0, false);
            }
            Prim(PrimitiveType.Capsule, "Queue", body, body.position + new Vector3(0f, 0f, -1.4f), new Vector3(0.25f, 0.8f, 0.25f), dark, 0, false, Quaternion.Euler(90f, 0f, 0f));
            PointLight("Lueur_Yeux", body, body.position + new Vector3(0f, 0.2f, 1.3f), new Color(0.75f, 1f, 0.3f), 1.2f, 3f);
            var p = root.AddComponent<DivingPredator>();
            p.body = body;
            p.areaCenter = P(0f, 159f);
            p.areaRadius = 21f;
            p.impactRadius = 2.3f;
            p.shelterRadius = 2.3f;
            p.shelters = shelters;
            p.period = 7.5f;
            p.warning = 1.8f;
            p.diveTime = 0.7f;
            p.phase = 2f;
            p.orbitRadius = 6f;
            p.dangerName = "La chose du noir";
            p.warningText = "La chose plonge !";
            p.defaultImpact = Empty("Impact_Par_Defaut", root.transform, P(0f, 159f)).transform;
            return p;
        }

        // ------------------------------------------------------------------ palier 6 : le pont de pierre et le pilier (z 187 → 239)

        static PuzzleZone Palier6()
        {
            var z = Zone3<Palier6PontPierre>("PontDePierre", 6, "Le pont de pierre",
                "Le pont de pierre est tombé dans l'abîme. Trouvez le levier-cristal : seul Caléo peut le tirer. Puis franchissez le dernier gouffre à la langue.",
                P(0f, 212f), P(-3f, 190.5f), P(-1f, 190.5f), P(1f, 190.5f), P(3f, 190.5f));
            var root = Empty("Pont_De_Pierre", z.transform, P(0f, 202f, -0.3f));
            var deck = Box("Tablier", root.transform, P(0f, 202f, -0.3f), new Vector3(3.6f, 0.6f, 15.8f), Mat("M_Rock_S4", new Color(0.4f, 0.4f, 0.46f)), ground);
            for (int side = -1; side <= 1; side += 2)
                Box("Parapet", root.transform, P(1.65f * side, 202f, 0.25f), new Vector3(0.3f, 0.5f, 15.8f), Mat("M_Rock_S4", new Color(0.4f, 0.4f, 0.46f)), 0, false);
            var leverRoot = Empty("Levier_Cristal", z.transform, P(11.5f, 193.7f));
            leverRoot.layer = gameplayLayer;
            var leverCol = leverRoot.AddComponent<BoxCollider>();
            leverCol.center = new Vector3(0f, 0.8f, 0f);
            leverCol.size = new Vector3(1.1f, 1.6f, 1.1f);
            Prim(PrimitiveType.Cylinder, "Socle", leverRoot.transform, P(11.5f, 193.7f, 0.15f), new Vector3(1.4f, 0.15f, 1.4f), Mat("M_Rock_S4", Color.gray), 0, false);
            var amber = Crystal("Cristal", leverRoot.transform, P(11.5f, 193.7f, 0.25f), Glow("M3_Levier_Cristal", new Color(1f, 0.7f, 0.3f), 0.35f), 1.6f);
            var bridge = root.AddComponent<WinchBridge>();
            bridge.winch = leverCol;
            bridge.bridge = root.transform;
            bridge.deck = new[] { deck.GetComponent<Collider>() };
            bridge.slack = new Vector3(0f, -12f, 0f);
            bridge.riseTime = 2.5f;
            bridge.message = "Caléo tire le levier-cristal : le pont de pierre remonte !";
            z.bridge = bridge;
            z.caleoStand = Empty("Place_Caleo", z.transform, P(11.5f, 192.4f)).transform;
            z.waitPoint = Empty("Attente", z.transform, P(0f, 191.8f)).transform;
            var h = Empty("Indice_Levier", leverRoot.transform, leverRoot.transform.position + Vector3.up * 1.2f).AddComponent<RevealHint>();
            h.color = new Color(1f, 0.7f, 0.3f);
            h.glowRenderers = new[] { amber };
            h.caption = "Un cristal différent des autres…";
            var pillarTop = Empty("Sommet_Pilier", z.transform, P(-4f, 224f, 2f)).transform;
            var far = Empty("Arrivee_Rive_Sud", z.transform, P(-3f, 232.8f)).transform;
            z.crossings = new[]
            {
                new Crossing
                {
                    takeoff = Empty("Elan_Pilier", z.transform, P(-4f, 216.3f)).transform, landing = pillarTop, grapple = true,
                    anchors = new[] { Anchor("Anneau_Vers_Pilier", z.transform, P(-4f, 220.4f, 4.2f), TongueTargetKind.Grapple, Vector3.forward, pillarTop) },
                },
                new Crossing
                {
                    takeoff = Empty("Elan_Depuis_Pilier", z.transform, P(-4f, 224.2f, 2f)).transform, landing = far, grapple = true,
                    anchors = new[] { Anchor("Anneau_Rive_Sud", z.transform, P(-3.5f, 228f, 4.4f), TongueTargetKind.Grapple, Vector3.forward, far) },
                },
            };
            VoidZone("Vide_Abime", z.transform, P(0f, 202f, -10f), new Vector3(34f, 14f, 14f));
            VoidZone("Vide_Gouffre_Pilier", z.transform, P(0f, 224f, -10f), new Vector3(34f, 14f, 14f));
            Exit(z, 232f, P(0f, 235.6f));
            return z;
        }

        // ------------------------------------------------------------------ final : fusion de lumière (salle ronde)

        static PuzzleZone Final()
        {
            var z = Zone3<RainbowFinale>("FusionDeLumiere", 7, "Fusion de lumière",
                "Réunissez les quatre caméléons autour du cœur de cristal : chacun sur le socle de sa couleur.",
                P(0f, 257f), P(-1.5f, 242.5f), P(-0.5f, 242.5f), P(0.5f, 242.5f), P(1.5f, 242.5f));
            var heart = Crystal("Coeur_De_Cristal", z.transform, P(0f, 257f, 0.2f), Glow("M3_Coeur_Eteint", new Color(0.55f, 0.6f, 0.7f), 0.25f), 2.8f);
            Prim(PrimitiveType.Cylinder, "Socle_Coeur", z.transform, P(0f, 257f, 0.1f), new Vector3(2.2f, 0.1f, 2.2f), Mat("M_Rock_SF", Color.gray), ground, true);
            z.source = heart.transform.parent;
            z.sourceRenderers = heart.transform.parent.GetComponentsInChildren<Renderer>();
            var colored = ChameleoSetup.SaveMaterial("M_Source_Coloree_Unity", new Color(0.65f, 0.95f, 1f), 0.9f);
            colored.EnableKeyword("_EMISSION");
            colored.SetColor("_EmissionColor", new Color(0.9f, 0.6f, 1.3f) * 1.6f);
            z.coloredMaterial = colored;
            Color[] colors = { Orange, Bleu, Vert, Violet };
            Vector3[] spots = { P(0f, 253.2f), P(-3.8f, 257f), P(0f, 260.8f), P(3.8f, 257f) };
            string[] names = { "Orange", "Bleu", "Vert", "Violet" };
            z.socles = new Transform[4];
            var lights = new List<Light>();
            for (int i = 0; i < 4; i++)
            {
                z.socles[i] = Empty("Place_" + names[i], z.transform, spots[i]).transform;
                Prim(PrimitiveType.Cylinder, "Socle_" + names[i], z.socles[i], spots[i] + Vector3.up * 0.04f, new Vector3(1.4f, 0.04f, 1.4f), Glow("M3_Socle_" + names[i], colors[i], 0.8f), 0, false);
                lights.Add(PointLight("Lumiere_Finale_" + names[i], z.transform, spots[i] + Vector3.up * 2.5f, colors[i], 1.5f, 9f));
            }
            z.finaleLights = lights.ToArray();
            var rainbow = new GameObject("Arc_En_Ciel", typeof(MeshFilter), typeof(MeshRenderer));
            rainbow.transform.SetParent(z.transform);
            rainbow.transform.position = P(0f, 269f, -1f);
            rainbow.GetComponent<MeshFilter>().sharedMesh = SaveMesh(ProceduralMeshes.Rainbow(9f, 2f, 64), "Arc_En_Ciel_Grotte");
            string rainbowPath = GenDir + "/M_Arc_En_Ciel_Grotte.mat";
            AssetDatabase.DeleteAsset(rainbowPath);
            var rainbowMat = new Material(MaterialLibrary.VertexColor(true));
            AssetDatabase.CreateAsset(rainbowMat, rainbowPath);
            rainbow.GetComponent<MeshRenderer>().sharedMaterial = rainbowMat;
            rainbow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            z.rainbow = rainbow.transform;
            z.rainbowRise = 7f;
            z.colorVolume = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.name == "PostTraitement_Couleurs");
            return z;
        }

        // ------------------------------------------------------------------ maillages procéduraux

        /// <summary>Prisme hexagonal à pointe (cristal), facettes nettes.</summary>
        internal static Mesh CrystalMesh()
        {
            const int sides = 6;
            const float r = 0.5f, body = 1.4f, tip = 0.6f;
            var v = new List<Vector3>();
            var t = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c) { int i = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(i); t.Add(i + 1); t.Add(i + 2); }
            Vector3 Ring(int i, float y) { float a = i * Mathf.PI * 2f / sides; return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
            var top = new Vector3(0f, body + tip, 0f);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a0 = Ring(i, 0f), a1 = Ring(i + 1, 0f), b0 = Ring(i, body), b1 = Ring(i + 1, body);
                Tri(a0, b0, b1); Tri(a0, b1, a1);
                Tri(b0, top, b1);
                Tri(a1, Vector3.zero, a0);
            }
            var m = new Mesh { name = "Cristal" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Cône pointant vers le bas (stalactite), base en haut.</summary>
        internal static Mesh ConeMesh(float radius, float height, int sides)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            var tip = Vector3.zero;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var p0 = new Vector3(Mathf.Cos(a0) * radius, height, Mathf.Sin(a0) * radius);
                var p1 = new Vector3(Mathf.Cos(a1) * radius, height, Mathf.Sin(a1) * radius);
                int k = v.Count;
                v.Add(tip); v.Add(p1); v.Add(p0);
                t.Add(k); t.Add(k + 1); t.Add(k + 2);
            }
            var m = new Mesh { name = "Stalactite" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
