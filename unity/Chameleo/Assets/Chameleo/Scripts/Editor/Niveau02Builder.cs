using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chameleo.Level02;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Construit la scène de la map 2 à partir du décor Blender (FBX du dépôt) et y place les huit paliers du Game Design.
    /// Coordonnées : un point Blender (x, y, z) arrive dans Unity en (x, z, y) une fois le niveau tourné de 180° ;
    /// la progression va vers +Z. Les altitudes des objets posés au sol sont lues par lancer de rayon sur les collisions.
    /// </summary>
    public static partial class Niveau02Builder
    {
        public const string ScenePath = ChameleoSetup.ScenesDir + "/Niveau02_ChutesEmeraude.unity";
        const string ArtDir = ChameleoSetup.Root + "/Art/Niveau02";
        const string RefontePrefix = "niveau_02_vivante";                  // refonte coopérative (blender/exports/niveau_02_vivante)
        const string GenDir = ArtDir + "/Genere";

        internal static Transform level, gameplay;
        internal static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        internal static Mesh rockMesh;
        /// <summary>Dossier des ressources générées de la map en cours de construction (maillages, profils, NavMesh).</summary>
        internal static string genDir = GenDir;
        internal static int ground, gameplayLayer, water;

        // ------------------------------------------------------------------ entrée

        [MenuItem("Chaméléo/3. Construire la map 2")]
        public static void Build()
        {
            ground = LayerMask.NameToLayer(Layers.GroundName);
            gameplayLayer = LayerMask.NameToLayer(Layers.GameplayName);
            water = LayerMask.NameToLayer(Layers.WaterName);
            genDir = GenDir;
            ChameleoSetup.EnsureFolder(GenDir);
            PrepareImporters();
            PrepareImportersAt(ArtDir, RefontePrefix);
            PrepareImporter(ArtDir, RefontePrefix + "_kit");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            level = new GameObject("Niveau02_ChutesEmeraude").transform;
            var env = Place(RefontePrefix + "_environment");              // décor de la refonte 3D (texturé, parois habillées)
            var col = Place("niveau_02_collisions");                      // collisions validées, inchangées
            var inter = Place(RefontePrefix + "_interactive");
            SetupCollisions(col);
            LoadKit();
            CollectMaterials(env, inter, kit);
            SetupEnvironment(env, inter);
            FallsPalette();
            GraphicsBuilder.Surfaces(mats.Values);
            FoamThreads();
            GraphicsBuilder.Water(env.transform, 5f);
            ColouredFalls();
            ClearViews(env, col);
            RebuildFalls(env);
            Physics.SyncTransforms();
            SetupLighting();
            GraphicsBuilder.ReflectionProbe(level, B(5f, 120f, 6f), new Vector3(110f, 60f, 300f), GenDir + "/Reflets_Niveau02.exr", 0.6f, env, inter);
            var cameraRig = SetupCamera(env.transform);
            AddAmbience(cameraRig, AmbientParticles.Preset.Pollen);
            gameplay = new GameObject("Gameplay").transform;
            gameplay.SetParent(level);

            var zones = new List<PuzzleZone>
            {
                BuildPalier1(inter), BuildPalier2(), BuildPalier3(inter), BuildPalier4(inter), BuildPalier5(),
                BuildPalier6(), BuildPalier7(), BuildFinal(inter)
            };
            var director = new GameObject("LevelDirector").AddComponent<LevelDirector>();
            director.zones = zones.ToArray();
            director.coopSpread = 10.5f;                          // rayon coopératif : grands espaces, énigmes larges
            director.startSpawn = SpawnFromFbx(inter, "SPAWN_0", "Depart");
            new GameObject("HUD").AddComponent<HUD>();
            TrailSignsBuilder.Place(director.zones, true);
            PlacePowerSigns(director.zones);
            PlaceSprays();
            SummitEdge(level);
            RampFeet(level);
            BakeNavMesh(director.zones);
            SecretsBuilder.Place(director.zones);                     // trois éclats de couleur, dans des recoins atteignables
            ClearMarks(env);
            CheckPassages();
            EditorSceneManager.SaveScene(scene, ScenePath);
            SaveNavMesh();
            Captures(cameraRig, zones);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("NIVEAU02_BUILD_DONE");
        }

        internal static Vector3 B(float x, float y, float z) => new Vector3(x, z, y);

        // ------------------------------------------------------------------ import du décor

        internal static void PrepareImporters() => PrepareImportersAt(ArtDir, "niveau_02");

        /// <summary>Prépare les trois FBX d'un niveau exporté de Blender (décor, interactifs, collisions) et extrait leurs matériaux.</summary>
        internal static void PrepareImportersAt(string artDir, string prefix)
        {
            string matDir = artDir + "/Materials";
            ChameleoSetup.EnsureFolder(matDir);
            foreach (var name in new[] { prefix + "_environment", prefix + "_interactive", prefix + "_collisions" })
                if (name.EndsWith("_collisions") && !File.Exists($"{artDir}/{name}.fbx")) Debug.Log($"IMPORT {name} absent : collisions d'origine conservées");
                else PrepareImporter(artDir, name);
        }

        internal static void PrepareImporter(string artDir, string name)
        {
            string path = $"{artDir}/{name}.fbx", matDir = artDir + "/Materials";
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            bool readable = name.Contains("collisions");
            bool dirty = mi.importLights || mi.importCameras || mi.importAnimation || mi.isReadable != readable;
            mi.importLights = false;
            mi.importCameras = false;
            mi.importAnimation = false;
            mi.isReadable = readable;
            if (dirty) mi.SaveAndReimport();
            if (readable) return;
            bool extracted = false;
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToArray())
            {
                string target = $"{matDir}/{m.name}.mat";
                if (File.Exists(target)) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(m), AssetDatabase.LoadAssetAtPath<Material>(target));
                else AssetDatabase.ExtractAsset(m, target);
                extracted = true;
            }
            if (extracted) mi.SaveAndReimport();
        }

        internal static GameObject Place(string name) => PlaceAt($"{ArtDir}/{name}.fbx");

        internal static GameObject PlaceAt(string fbxPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.transform.SetParent(level);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            return go;
        }

        static readonly string[] OldDesign =
        {
            "INT_Z1_Rondin", "INT_Z2_", "INT_Z3_", "INT_Z4_", "TRIGGER_", "PATH_", "PLACEHOLDER_",
            "COL_INT_Z1_", "COL_INT_Z2_", "COL_INT_Z3_", "COL_INT_Z4_"
        };

        internal static bool IsOldDesign(string n) => OldDesign.Any(n.StartsWith);

        internal static void SetupCollisions(GameObject col, bool hideOldDesign = true)
        {
            foreach (var mf in col.GetComponentsInChildren<MeshFilter>(true))
            {
                var go = mf.gameObject;
                if (hideOldDesign && IsOldDesign(go.name)) { go.SetActive(false); continue; }
                var r = go.GetComponent<Renderer>();
                if (r) r.enabled = false;
                var mc = go.GetComponent<MeshCollider>();
                if (!mc) mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                go.layer = ground;
            }
        }

        internal static void CollectMaterials(params GameObject[] roots)
        {
            mats.Clear();
            foreach (var root in roots)
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m && !mats.ContainsKey(m.name)) mats[m.name] = m;
        }

        internal static Material Mat(string name, Color fallback)
        {
            if (mats.TryGetValue(name, out var m) && m) return m;
            return mats[name] = ChameleoSetup.SaveMaterial(name + "_Unity", fallback, 0.25f);
        }

        internal static void SetupEnvironment(GameObject env, GameObject inter)
        {
            var anim = new GameObject("Animations_Eau").transform;
            anim.SetParent(level);
            TuneMaterials(anim);
            foreach (var t in inter.GetComponentsInChildren<Transform>(true))
                if (IsOldDesign(t.name)) t.gameObject.SetActive(false);
            FinishEnvironment(env);
        }

        /// <summary>Réglages communs des matériaux des niveaux Blender : eau transparente qui défile, cristaux et lanternes lumineux,
        /// feuillages visibles des deux côtés.</summary>
        internal static void TuneMaterials(Transform anim)
        {
            var ondes = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/Textures/T_Eau_Ondes.png");
            var flux = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/Textures/T_Cascade_Flux.png");
            var scrolled = new HashSet<Material>();
            foreach (var kv in mats.ToList())
            {
                var m = kv.Value;
                string n = kv.Key;
                if (!m || !m.HasProperty("_BaseColor")) continue;
                m.SetFloat("_Smoothness", 0.18f);
                bool water = n.StartsWith("M_Eau") || n.StartsWith("M_Cascade") || n.StartsWith("M_Ecume") || n.StartsWith("M_Brume");
                if (water)
                {
                    var c = m.GetColor("_BaseColor");
                    bool fall = n.StartsWith("M_Cascade");
                    c.a = n.StartsWith("M_Brume") ? 0.3f : n.StartsWith("M_Ecume") ? 0.6f : fall ? 0.85f : 0.78f;
                    m.SetColor("_BaseColor", c);
                    m.SetFloat("_Smoothness", 0.9f);
                    MaterialLibrary.MakeTransparent(m, false);
                    if (!n.StartsWith("M_Brume"))
                    {
                        m.SetTexture("_BaseMap", fall ? flux : ondes);
                        m.SetTextureScale("_BaseMap", fall ? new Vector2(1f, 2f) : new Vector2(5f, 5f));
                        if (scrolled.Add(m))
                        {
                            var s = new GameObject("Defilement_" + n).AddComponent<UVScroller>();
                            s.transform.SetParent(anim);
                            s.material = m;
                            s.speed = fall ? new Vector2(0f, 0.7f) : new Vector2(0.03f, 0.06f);
                        }
                    }
                }
                if (n.StartsWith("M_Lumineux") || n == "M_Etincelles" || n == "M_Rune" || n == "M_Lumiere_Doree" || n == "M_Lanterne" || n.StartsWith("M_Cristal"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * 1.6f);
                }
                if (n.StartsWith("M_Feuillage") || n == "M_Fougere" || n == "M_Herbe_Touffe" || n == "M_Pin" || n == "M_Roseau")
                    m.SetFloat("_Cull", 0f);
                EditorUtility.SetDirty(m);
            }
        }

        /// <summary>
        /// Rayons de lumière, étincelles et traînées de vent (toutes les maps) : des voiles légers et sans ombre, plus des colonnes
        /// opaques qui cachaient les caméléons (audit de visibilité de décembre 2026, finale de la map 2 notamment).
        /// </summary>
        internal static void SoftenVeils(GameObject env)
        {
            var veils = new Dictionary<string, (Color color, float emission)>
            {
                ["M_Rayon_Lumiere"] = (new Color(1f, 0.88f, 0.62f, 0.09f), 0.1f),
                ["M_Etincelles"] = (new Color(1f, 0.95f, 0.77f, 0.5f), 0.6f),
                ["M_Vent"] = (new Color(1f, 1f, 1f, 0.12f), 0.05f),
            };
            var done = new HashSet<Material>();
            foreach (var r in env.GetComponentsInChildren<Renderer>(true))
            {
                bool veil = false;
                foreach (var m in r.sharedMaterials)
                {
                    if (!m || !veils.TryGetValue(m.name, out var v)) continue;
                    veil = true;
                    if (!done.Add(m)) continue;
                    MaterialLibrary.MakeTransparent(m, false);
                    m.SetColor("_BaseColor", v.color);
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(v.color.r, v.color.g, v.color.b) * v.emission);
                    EditorUtility.SetDirty(m);
                }
                if (veil) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        internal static void FinishEnvironment(GameObject env)
        {
            SoftenVeils(env);
            foreach (var r in env.GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterials.Any(x => x && x.name == "M_ArcEnCiel")) r.gameObject.SetActive(false);   // remplacé par l'arc-en-ciel de la finale
                r.shadowCastingMode = r.sharedMaterials.Any(x => x && x.name.StartsWith("M_Eau"))
                    || r.name == "Z4_Pont_Suspendu_Fond"                     // hors de l'image : son ombre tombait en pointillés sur l'eau du gué
                    ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
            foreach (Transform t in env.transform)
            {
                if (!rockMesh && t.name.StartsWith("Z1_Rocher") && t.GetComponent<MeshFilter>()) rockMesh = t.GetComponent<MeshFilter>().sharedMesh;
                if (!LivingDecor.IsReactivePlant(t.name))                   // la végétation qui ploie au passage ne doit pas être fusionnée
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            }
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ lumière, caméra, post-traitement

        internal static void SetupLighting()
        {
            var sun = ChameleoSetup.CreateSun(new Vector3(48f, -35f, 0f), 1.35f);
            sun.transform.SetParent(level);
            var fill = new GameObject("Contre_Jour", typeof(Light)).GetComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.55f, 0.7f, 1f);
            fill.intensity = 0.35f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(25f, 150f, 0f);
            fill.transform.SetParent(level);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.78f, 0.9f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.58f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.26f, 0.2f);
            GraphicsBuilder.Fog(new Color(0.66f, 0.82f, 0.86f), 0.0042f);    // profondeur : la vallée se fond dans l'air humide des chutes
            string skyPath = GenDir + "/Ciel_Niveau02.mat";
            AssetDatabase.DeleteAsset(skyPath);
            var sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetColor("_SkyTint", new Color(0.45f, 0.7f, 0.85f));
            sky.SetColor("_GroundColor", new Color(0.35f, 0.45f, 0.4f));
            sky.SetFloat("_AtmosphereThickness", 0.85f);
            sky.SetFloat("_Exposure", 1.15f);
            AssetDatabase.CreateAsset(sky, skyPath);
            RenderSettings.skybox = sky;
            var volume = new GameObject("PostTraitement", typeof(Volume)).GetComponent<Volume>();
            volume.transform.SetParent(level);
            volume.isGlobal = true;
            volume.sharedProfile = Profile("PP_Niveau02", 0.7f, 15f, 6f, 0.22f, 6f);          // matin ensoleillé, verts francs
            GraphicsBuilder.Atmosphere(volume.sharedProfile, GraphicsBuilder.Falls);             // ombres bleutées, embruns lumineux
            var colors = new GameObject("PostTraitement_Couleurs", typeof(Volume)).GetComponent<Volume>();
            colors.transform.SetParent(level);
            colors.isGlobal = true;
            colors.priority = 1f;
            colors.weight = 0f;
            colors.sharedProfile = Profile("PP_Niveau02_Finale", 1.1f, 14f, 38f, 0.1f);
        }

        /// <summary>
        /// Palette de la refonte (décembre 2026) : verts plus profonds (les textures ajoutent la nuance), brume de vallée plus
        /// légère et sans lueur (deux nappes superposées blanchissaient le fond des chutes). Couleurs absolues.
        /// </summary>
        static void FallsPalette()
        {
            var palette = new Dictionary<string, Color>
            {
                ["M_Herbe"] = new Color(0.38f, 0.66f, 0.27f), ["M_Mousse"] = new Color(0.42f, 0.68f, 0.28f),
                ["M_Feuillage_C"] = new Color(0.47f, 0.69f, 0.24f), ["M_Brume_Vallee"] = new Color(0.86f, 0.95f, 0.94f, 0.1f),
                ["M_Rayon_Lumiere"] = new Color(1f, 0.88f, 0.62f, 0.04f),    // cinq rayons superposés blanchissaient les personnages à la Source
            };
            foreach (var kv in palette)
                if (mats.TryGetValue(kv.Key, out var m) && m && m.HasProperty("_BaseColor"))
                {
                    m.SetColor("_BaseColor", kv.Value);
                    if (kv.Key.StartsWith("M_Brume")) m.SetColor("_EmissionColor", Color.black);
                    EditorUtility.SetDirty(m);
                }
            EauTurquoise.Poser(mats, true);
        }

        internal static VolumeProfile Profile(string name, float bloom, float contrast, float saturation, float vignette, float temperature = 0f, float exposure = 0f)
        {
            string path = $"{genDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            var b = p.Add<Bloom>(true);
            b.intensity.Override(bloom);
            b.threshold.Override(0.95f);
            var ca = p.Add<ColorAdjustments>(true);
            ca.contrast.Override(contrast);
            ca.saturation.Override(saturation);
            if (exposure != 0f) ca.postExposure.Override(exposure);
            if (temperature != 0f) p.Add<WhiteBalance>(true).temperature.Override(temperature);
            var t = p.Add<Tonemapping>(true);
            t.mode.Override(TonemappingMode.Neutral);
            var v = p.Add<Vignette>(true);
            v.intensity.Override(vignette);
            foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
            EditorUtility.SetDirty(p);
            return p;
        }

        internal static GroupCamera SetupCamera(Transform env)
        {
            var cam = ChameleoSetup.CreateCamera(new Color(0.6f, 0.75f, 0.85f));
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.transform.SetParent(level);
            cam.transform.position = new Vector3(0f, 17f, -15f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -17f, 12f));
            var rig = cam.gameObject.AddComponent<GroupCamera>();
            rig.fadeRoot = env;
            cam.fieldOfView = rig.fieldOfView;
            cam.farClipPlane = 900f;
            MarkBigOccluders(env);
            return rig;
        }

        static readonly string[] SolidDecor = { "Rocher", "Arbre", "Pin_", "Lanterne", "Menhir", "Ruine", "Arche", "Cristal", "Souche", "Tronc", "Statue" };
        static readonly string[] TrunkDecor = { "Arbre", "Pin_" };

        /// <summary>
        /// Décors solides (rochers, troncs, lanternes, menhirs, ruines, cristaux) posés sur une zone de marche sans collision : un cylindre
        /// ajusté (le tronc seul pour un arbre) sur la couche du sol, pour que les caméléons ne les traversent plus à l'écran et que le
        /// NavMesh les contourne. La végétation souple (buissons, roseaux, plantes) reste traversable ; rien près d'un point d'apparition,
        /// d'une sortie ou d'un mécanisme (les énigmes ne doivent jamais être bloquées). À appeler avant la cuisson du NavMesh.
        /// </summary>
        internal static int AddDecorObstacles(PuzzleZone[] zones)
        {
            int ground = Layers.Ground;
            var keep = new List<Vector3>();
            foreach (var z in zones)
            {
                if (!z) continue;
                if (z.checkpoint) keep.AddRange(z.checkpoint.points.Where(p => p).Select(p => p.position));
                if (z.exitPoint) keep.Add(z.exitPoint.position);
            }
            var gameplay = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c => c.gameObject.layer == Layers.Gameplay).Select(c => c.bounds).ToList();
            var root = new GameObject("Obstacles_Decor").transform;
            root.SetParent(level);
            int count = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!SolidDecor.Any(k => r.name.Contains(k)) || r.GetComponentInParent<Collider>() || r.GetComponentInParent<ChameleonCharacter>()) continue;
                if (r.name.StartsWith("REF_")) continue;                 // décor fusionné de la refonte (cristaux de paroi, rochers de rivière…) :
                                                                           // sa boîte englobante n'est pas un volume, une capsule y bloquerait le passage
                int layer = r.gameObject.layer;
                if (layer == Layers.Gameplay || layer == Layers.Water || layer == Layers.Character) continue;
                var b = r.bounds;
                float wide = Mathf.Max(b.size.x, b.size.z), narrow = Mathf.Min(b.size.x, b.size.z);
                if (b.size.y < 0.9f || wide > 12f) continue;
                Vector3 foot = new Vector3(b.center.x, b.min.y, b.center.z);
                if (keep.Any(p => Flat(p - foot) < 1.8f) || gameplay.Any(g => { var e = g; e.Expand(new Vector3(2.4f, 2f, 2.4f)); return e.Contains(foot); })) continue;
                int walk = 0;
                foreach (var k in new[] { Vector2.zero, new Vector2(0.3f, 0.3f), new Vector2(-0.3f, 0.3f), new Vector2(0.3f, -0.3f), new Vector2(-0.3f, -0.3f) })
                {
                    var p = new Vector3(b.center.x + k.x * b.size.x, b.min.y + 0.2f, b.center.z + k.y * b.size.z);
                    if (NavMesh.SamplePosition(p, out var hit, 0.3f, NavMesh.AllAreas) && hit.position.y > b.min.y - 0.6f && hit.position.y < b.min.y + Mathf.Min(1.5f, b.size.y)) walk++;
                }
                if (walk < 2) continue;
                bool trunk = TrunkDecor.Any(k => r.name.Contains(k));
                var go = new GameObject("Obstacle_" + r.name) { layer = ground };
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(b.center.x, b.min.y + b.size.y * 0.5f, b.center.z);
                var cap = go.AddComponent<CapsuleCollider>();
                cap.height = b.size.y;
                cap.radius = Mathf.Max(0.12f, narrow * (trunk ? 0.1f : 0.36f));
                count++;
            }
            Debug.Log($"OBSTACLES {count} décors solides rendus infranchissables");
            return count;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        /// <summary>
        /// Grands décors (montagnes, arbres géants, piliers fusionnés, ≥ 20 m de large ou ≥ 10 m de haut, non plats) : maillage de
        /// collision sur la couche « Estompage », ignorée par toute la physique, pour que la caméra teste exactement s'ils cachent un
        /// caméléon (OcclusionFader). Le sol et les plateformes plats ne sont jamais concernés, sauf un décor plat suspendu plus haut que
        /// ceilingAbove (plafond, forêt de stalactites) ; un objet qui a déjà un collider garde le sien.
        /// </summary>
        internal static int MarkBigOccluders(Transform env, float ceilingAbove = float.PositiveInfinity)
        {
            int occluder = Layers.Occluder;
            if (occluder < 0) { ChameleoSetup.ConfigureProject(); occluder = Layers.Occluder; }
            int count = 0;
            foreach (var mf in env.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (!r || !mf.sharedMesh || mf.GetComponent<Collider>()) continue;
                var b = r.bounds;
                float wide = Mathf.Max(b.size.x, b.size.z);
                bool big = wide >= 20f || b.size.y >= 10f, flat = b.size.y < 0.3f * wide;
                bool ceiling = flat && b.min.y > ceilingAbove;           // forêt de stalactites : plate par sa boîte, mais suspendue, pas un sol
                if (!big || flat && !ceiling || r.sharedMaterials.Any(m => !m || m.renderQueue >= 2900)) continue;
                mf.gameObject.layer = occluder;
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                count++;
            }
            Debug.Log($"ESTOMPAGE {env.name} : {count} grands décors testés exactement par la caméra");
            return count;
        }

        // ------------------------------------------------------------------ outils de construction

        internal static void AddAmbience(GroupCamera rig, AmbientParticles.Preset preset)
        {
            var a = new GameObject("Ambiance_" + preset).AddComponent<AmbientParticles>();
            a.transform.SetParent(rig.transform, false);
            a.preset = preset;
        }

        internal static GameObject Empty(string name, Transform parent, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            return go;
        }

        internal static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, int layer, bool collider, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(pos, rot ?? Quaternion.identity);
            go.transform.localScale = scale;
            go.layer = layer;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        internal static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Material mat, int layer, bool collider = true, Quaternion? rot = null)
            => Prim(PrimitiveType.Cube, name, parent, center, size, mat, layer, collider, rot);

        internal static float GroundY(float x, float z, float fallback, float from = 60f)
        {
            var hits = Physics.RaycastAll(new Vector3(x, from, z), Vector3.down, 120f, 1 << ground, QueryTriggerInteraction.Ignore);
            return hits.Length == 0 ? fallback : hits.Max(h => h.point.y);
        }

        internal static Vector3 OnGround(float x, float z, float fallback) => new Vector3(x, GroundY(x, z, fallback), z);

        internal static SpawnGroup Spawns(string name, Transform parent, params Vector3[] points)
        {
            var g = Empty("Points_" + name, parent, points[0]).AddComponent<SpawnGroup>();
            g.points = points.Select((p, i) => Empty($"Point_{i + 1}", g.transform, p).transform).ToArray();
            return g;
        }

        internal static SpawnGroup SpawnFromFbx(GameObject inter, string prefix, string name)
        {
            var pts = inter.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(prefix)).OrderBy(t => t.name).Select(t => t.position).ToArray();
            if (pts.Length < 4) pts = new[] { new Vector3(-3, 0, -3), new Vector3(-1, 0, -3), new Vector3(1, 0, -3), new Vector3(3, 0, -3) };
            return Spawns(name, gameplay, pts.Take(4).ToArray());
        }

        internal static Transform Line(string name, Transform parent, Vector3 pos, Vector3 forward)
        {
            var t = Empty(name, parent, pos).transform;
            t.rotation = Quaternion.LookRotation(forward);
            return t;
        }

        internal static T Zone<T>(string name, int index, string title, string objective) where T : PuzzleZone
        {
            var go = new GameObject($"Palier{index}_{name}");
            go.transform.SetParent(gameplay);
            var z = go.AddComponent<T>();
            z.index = index;
            z.title = title;
            z.objective = objective;
            return z;
        }

        internal static WaterVolume Water(string name, Transform parent, Vector3 center, Vector3 size, float surface, Vector3 flow, WaterVolume.Mode mode, float timeout = 0f)
        {
            var w = Empty(name, parent, center).AddComponent<WaterVolume>();
            w.gameObject.layer = water;
            w.size = size;
            w.surfaceY = surface;
            w.flow = flow;
            w.mode = mode;
            w.timeout = timeout;
            return w;
        }

        /// <summary>Mur de rochers infranchissable (collision en boîte + rochers du décor pour l'aspect). <paramref name="look"/> : rochers plus bas que
        /// la collision, là où ils cacheraient la suite du chemin.</summary>
        internal static void RockWall(string name, Transform parent, Vector3 a, Vector3 b, float height = 3.2f, float thickness = 1.6f, float look = 0f)
        {
            var root = Empty(name, parent, (a + b) * 0.5f).transform;
            Vector3 d = b - a;
            d.y = 0f;
            float len = d.magnitude;
            var rot = Quaternion.LookRotation(d.normalized);
            float baseY = Mathf.Min(GroundY(a.x, a.z, a.y), GroundY(b.x, b.z, b.y));
            var colBox = Box("Collision", root, new Vector3(root.position.x, baseY + height * 0.5f, root.position.z), new Vector3(thickness, height + 1f, len), null, ground, true, rot);
            Object.DestroyImmediate(colBox.GetComponent<MeshRenderer>());
            var rockMat = Mat("M_Roche", new Color(0.45f, 0.45f, 0.42f));
            var mossMat = Mat("M_Mousse", new Color(0.45f, 0.62f, 0.2f));
            int n = Mathf.Max(2, Mathf.CeilToInt(len / 1.6f));
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < n; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (i + 0.5f) / n);
                p.y = GroundY(p.x, p.z, baseY) - 0.3f;
                var go = new GameObject("Rocher_" + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root);
                go.GetComponent<MeshFilter>().sharedMesh = rockMesh ? rockMesh : Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                go.GetComponent<MeshRenderer>().sharedMaterials = rockMesh && rockMesh.subMeshCount > 1 ? new[] { rockMat, mossMat } : new[] { rockMat };   // une seule matière : dessus absent, rocher creux
                go.transform.position = p;
                go.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 20f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 20f);
                FitTo(go, new Vector3(2.0f + (float)rng.NextDouble() * 0.6f, (look > 0f ? look : height) + 0.4f + (float)rng.NextDouble() * 0.8f, 2.0f));
            }
        }

        internal static void FitTo(GameObject go, Vector3 size)
        {
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            var s = mesh.bounds.size;
            go.transform.localScale = new Vector3(size.x / Mathf.Max(0.01f, s.x), size.y / Mathf.Max(0.01f, s.y), size.z / Mathf.Max(0.01f, s.z));
            go.transform.position += Vector3.up * (-mesh.bounds.min.y * go.transform.localScale.y);
        }

        /// <summary>Pont de planches avec rambardes (planches visibles, collisions simplifiées).</summary>
        internal static Transform Bridge(string name, Vector3 start, Vector3 end, float width, out List<Renderer> planks)
        {
            planks = new List<Renderer>();
            var root = Empty(name, gameplay, (start + end) * 0.5f).transform;
            Vector3 d = end - start;
            float len = d.magnitude;
            var rot = Quaternion.LookRotation(d.normalized);
            var wood = Mat("M_Bois", new Color(0.55f, 0.38f, 0.22f));
            var dark = Mat("M_Bois_Sombre", new Color(0.35f, 0.24f, 0.14f));
            var rope = Mat("M_Corde", new Color(0.75f, 0.65f, 0.45f));
            int n = Mathf.CeilToInt(len / 0.5f);
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < n; i++)
            {
                float k = (i + 0.5f) / n;
                Vector3 p = Vector3.Lerp(start, end, k) + Vector3.up * (i % 2 == 0 ? 0.25f : 0.246f);   // au ras de la collision : bombées, elles avalaient les pattes et les anneaux
                var plank = Box($"Planche_{i:00}", root, p, new Vector3(width, 0.1f, 0.44f), i % 3 == 0 ? dark : wood, ground, false,
                    rot * Quaternion.Euler(0f, (float)rng.NextDouble() * 4f - 2f, 0f));
                planks.Add(plank.GetComponent<Renderer>());
            }
            var deck = Box("Collision_Tablier", root, (start + end) * 0.5f + Vector3.up * 0.18f, new Vector3(width, 0.25f, len + 0.4f), null, ground, true, rot);
            Object.DestroyImmediate(deck.GetComponent<MeshRenderer>());
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 off = rot * Vector3.right * (width * 0.5f + 0.05f) * side;
                var rail = Box("Collision_Rambarde", root, (start + end) * 0.5f + off + Vector3.up * 0.8f, new Vector3(0.2f, 1.2f, len), null, ground, true, rot);
                Object.DestroyImmediate(rail.GetComponent<MeshRenderer>());
                Prim(PrimitiveType.Cylinder, "Corde", root, (start + end) * 0.5f + off + Vector3.up * 1.0f, new Vector3(0.06f, len * 0.5f, 0.06f), rope, ground, false,
                    rot * Quaternion.Euler(90f, 0f, 0f));
                for (int i = 0; i <= 3; i++)
                {
                    Vector3 p = Vector3.Lerp(start, end, i / 3f) + off;
                    Prim(PrimitiveType.Cylinder, "Poteau", root, p + Vector3.up * 0.5f, new Vector3(0.16f, 0.6f, 0.16f), dark, ground, false);
                }
            }
            return root;
        }

        internal static Mesh SaveMesh(Mesh m, string name)
        {
            string path = $"{genDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        internal static Mesh Torus(float radius, float tube, int seg = 32, int sides = 10)
        {
            var m = new Mesh { name = "Anneau" };
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
                for (int j = 0; j <= sides; j++)
                {
                    float b = j * Mathf.PI * 2f / sides;
                    v.Add(c + (c.normalized * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b)) * tube);
                    if (i < seg && j < sides)
                    {
                        int q = i * (sides + 1) + j, r = q + sides + 1;
                        t.AddRange(new[] { q, r, q + 1, q + 1, r, r + 1 });
                    }
                }
            }
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            return m;
        }

        // ------------------------------------------------------------------ palier 1 : nénuphars et pont

        internal static PuzzleZone BuildPalier1(GameObject inter)
        {
            var z = Zone<Palier1Nenuphars>("Nenuphars", 1, "Le pont englouti",
                "Un pont dort sous le courant violet. Caléane le révèle, deux caméléons sur les fleurs le font remonter.");
            z.checkpoint = SpawnFromFbx(inter, "SPAWN_0", "Palier1");
            z.current = Water("Courant_Violet", z.transform, new Vector3(1.9f, -0.9f, 13.5f), new Vector3(33.8f, 2f, 5f), -0.45f, new Vector3(1.6f, 0f, 0f), WaterVolume.Mode.Current);
            z.current.bankMargin = 0.9f;
            Water("Courant_Bleu", gameplay, new Vector3(1.9f, -0.9f, 27f), new Vector3(33.8f, 2f, 6f), -0.45f, new Vector3(1.9f, 0f, 0f), WaterVolume.Mode.Current);
            Water("Courant_Vert", gameplay, new Vector3(1.9f, -0.9f, 40.5f), new Vector3(33.8f, 2f, 5f), -0.45f, new Vector3(1.5f, 0f, 0f), WaterVolume.Mode.Current);
            RockWall("Embacle_Aval_Violet", gameplay, new Vector3(18.8f, -0.9f, 10.8f), new Vector3(18.8f, -0.9f, 16.2f), 3.2f, 1.2f);
            // Les piles de l'ancien pont brisé (décor) ne doivent pas offrir un passage : rochers sur les deux berges.
            RockWall("Rochers_Pont_Brise_Sud", gameplay, new Vector3(11.0f, 0f, 10.3f), new Vector3(18.3f, 0f, 10.3f), 3.2f, 1.2f);
            RockWall("Rochers_Pont_Brise_Nord", gameplay, new Vector3(11.0f, 0f, 16.7f), new Vector3(18.3f, 0f, 16.7f), 3.2f, 1.2f);
            var edge = Empty("Vide_Bord_Est_Salle1", gameplay, new Vector3(32f, -18f, 22f)).AddComponent<VoidVolume>();
            edge.size = new Vector3(24f, 30f, 72f);
            float[] padX = { -6.5f, -3f, 0.5f, 4f };
            var pads = inter.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("INT_Z1_Nenuphar")).OrderBy(t => t.name).ToArray();
            var traps = new List<LilyPadTrap>();
            for (int i = 0; i < pads.Length && i < padX.Length; i++)
            {
                var p = pads[i];
                p.gameObject.SetActive(true);
                p.position = new Vector3(padX[i], -0.38f, 13.5f + (i % 2 == 0 ? -0.2f : 0.2f));
                p.gameObject.layer = gameplayLayer;
                var bc = p.gameObject.AddComponent<BoxCollider>();
                bc.size = new Vector3(2.15f, 0.14f, 2.15f);
                var mf = p.GetComponent<MeshFilter>();
                if (mf && mf.sharedMesh) bc.center = new Vector3(mf.sharedMesh.bounds.center.x, 0f, mf.sharedMesh.bounds.center.z);
                p.gameObject.AddComponent<UnsafeGround>();
                var trap = p.gameObject.AddComponent<LilyPadTrap>();
                trap.pad = p.GetComponent<Renderer>();
                trap.padCollider = bc;
                traps.Add(trap);
            }
            z.pads = traps.ToArray();
            var pont = Bridge("Pont_Courant_Violet", new Vector3(9f, 0f, 9.5f), new Vector3(9f, 0f, 17.5f), 3f, out _);
            z.bridgeStart = Empty("Entree_Pont", z.transform, new Vector3(9f, 0f, 9.2f)).transform;
            z.bridgeEnd = Empty("Sortie_Pont", z.transform, new Vector3(9f, 0f, 18.2f)).transform;
            SinkBridge(z, pont);
            z.exitLine = Line("Sortie", z.transform, new Vector3(0f, 0f, 16.4f), Vector3.forward);
            z.exitPoint = Empty("Rassemblement", z.transform, new Vector3(9f, 0f, 19.5f)).transform;
            return z;
        }

        // ------------------------------------------------------------------ palier 2 : rondins

        internal static PuzzleZone BuildPalier2()
        {
            var z = Zone<Palier2Rondins>("Rondins", 2, "La cascade du pont",
                "Caléo pousse les rondins, puis toute l'équipe passe la cascade sous le dôme de Caléon.");
            z.checkpoint = Spawns("Palier2", z.transform, new Vector3(7.5f, 0f, 18.6f), new Vector3(9f, 0f, 18.6f), new Vector3(10.5f, 0f, 18.6f), new Vector3(9f, 0f, 19.8f));
            RockWall("Barrage_Ouest", gameplay, new Vector3(-16f, 0f, 21.2f), new Vector3(-3.3f, 0f, 21.2f), look: 1.1f);
            RockWall("Barrage_Est", gameplay, new Vector3(3.3f, 0f, 21.2f), new Vector3(18.5f, 0f, 21.2f));
            var logs = new List<PushableLog>();
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -1.6f : 1.6f;
                var pos = new Vector3(x, GroundY(x, 21.2f, 0f) + 0.85f, 21.2f);
                var root = Empty($"Rondin_{i + 1}", z.transform, pos);
                root.layer = gameplayLayer;
                Kit("KIT_Rondin", root.transform, pos, i == 0 ? 0f : 180f);
                Kit("KIT_Ornieres", z.transform, new Vector3(x, pos.y - 0.85f + 0.04f, 21.2f)).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var cap = root.AddComponent<CapsuleCollider>();
                cap.direction = 0;
                cap.radius = 0.85f;
                cap.height = 3.4f;
                var obstacle = root.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.size = new Vector3(3.3f, 1.7f, 1.7f);
                obstacle.carving = true;
                var log = root.AddComponent<PushableLog>();
                log.mainCollider = cap;
                log.radius = 0.85f;
                log.pushDirection = Vector3.forward;
                log.pushDistance = 3.0f;
                log.fallsInWater = true;
                log.waterLevel = -0.45f;
                log.driftVelocity = new Vector3(1.9f, 0f, 0f);
                logs.Add(log);
            }
            z.logs = logs.ToArray();
            z.waitPoint = Empty("Attente", z.transform, new Vector3(0f, 0f, 19.2f)).transform;
            Bridge("Pont_Courant_Bleu", new Vector3(-7f, 0f, 23.3f), new Vector3(-7f, 0f, 30.7f), 3f, out _);
            Bridge("Pont_Courant_Vert", new Vector3(0f, 0f, 37.4f), new Vector3(0f, 0f, 43.6f), 3f, out _);
            z.curtain = Curtain(z.transform, new Vector3(-7f, 0f, 27f));
            z.bridgeStart = Empty("Entree_Pont", z.transform, new Vector3(-7f, 0f, 23.0f)).transform;
            z.bridgeEnd = Empty("Sortie_Pont", z.transform, new Vector3(-7f, 0f, 31.4f)).transform;
            z.exitLine = Line("Sortie", z.transform, new Vector3(0f, 0f, 30.9f), Vector3.forward);
            z.exitPoint = Empty("Rassemblement", z.transform, new Vector3(-4f, 0f, 33.5f)).transform;
            return z;
        }

        // ------------------------------------------------------------------ palier 3 : langues au-dessus de la chute

        internal static PuzzleZone BuildPalier3(GameObject inter)
        {
            var z = Zone<Palier3Langues>("Langues", 3, "Traverser la rivière avec les langues",
                "Lancez la langue vers les accroches dorées, balancez-vous et lâchez au-dessus de l'autre rive.");
            z.checkpoint = SpawnFromFbx(inter, "SPAWN_Z2_", "Palier3");
            var gold = Mat("M_Lumiere_Doree", new Color(1f, 0.8f, 0.35f));
            var rope = Mat("M_Corde", new Color(0.75f, 0.65f, 0.45f));
            var ringMesh = SaveMesh(Torus(0.32f, 0.07f), "Anneau_Accroche");
            PlaceRootArch(z.transform);
            var anchors = new List<TongueAnchor>();
            foreach (var x in new[] { -3.0f, 1.4f })
            {
                var a = Empty($"Accroche_{anchors.Count + 1}", z.transform, new Vector3(x, 8.6f, 68.5f));
                var ring = new GameObject("Anneau", typeof(MeshFilter), typeof(MeshRenderer));
                ring.transform.SetParent(a.transform, false);
                ring.GetComponent<MeshFilter>().sharedMesh = ringMesh;
                ring.GetComponent<MeshRenderer>().sharedMaterial = gold;
                ring.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                Prim(PrimitiveType.Cylinder, "Liane", a.transform, new Vector3(x, 11.2f, 68.5f), new Vector3(0.05f, 2.6f, 0.05f), rope, ground, false);
                var anchor = a.AddComponent<TongueAnchor>();
                anchor.kind = TongueTargetKind.Swing;
                anchor.swingDirection = Vector3.right;
                anchor.highlight = ring.GetComponent<MeshRenderer>();
                anchors.Add(anchor);
            }
            EdgeRail(z.transform);
            z.anchors = anchors.ToArray();
            z.takeoff = Line("Elan", z.transform, new Vector3(-6.7f, GroundY(-6.7f, 68.5f, 4f), 68.5f), Vector3.right);
            z.landing = Empty("Reception", z.transform, new Vector3(6.6f, GroundY(6.6f, 68.5f, 4f), 68.5f)).transform;
            var v = Empty("Vide_Chute", z.transform, new Vector3(-0.75f, -7.25f, 70f)).AddComponent<VoidVolume>();
            v.size = new Vector3(10.4f, 17.5f, 26f);
            z.exitLine = Line("Sortie", z.transform, new Vector3(5.0f, 4f, 68.5f), Vector3.right);
            z.exitPoint = Empty("Rassemblement", z.transform, new Vector3(9f, 4f, 70f)).transform;
            return z;
        }

        // ------------------------------------------------------------------ palier 4 : serpents et camouflage

        internal static PuzzleZone BuildPalier4(GameObject inter)
        {
            var z = Zone<Palier4Serpents>("Serpents", 4, "Les serpents et le camouflage",
                "Des serpents surveillent la berge. Maintenez Camouflage pour passer sans être vus.");
            z.checkpoint = SpawnFromFbx(inter, "SPAWN_Z3_", "Palier4");
            z.path = SnakePath(z.transform);
            var tint = Empty("Couleur_Camouflage_Berge", z.transform, new Vector3(-6f, 7f, 112f)).AddComponent<CamouflageTint>();
            tint.size = new Vector3(40f, 8f, 30f);
            tint.color = new Color(0.32f, 0.5f, 0.24f);
            z.snakes = PalierSnakes(z.transform);
            z.cameraOffset = new Vector3(0f, 18.8f, -9.4f);            // plongée : le plateau de la chute ne cache plus l'entrée, on voit serpents et chemin
            z.cameraMinZoom = 1.22f;
            RockWall("Barrage_Berge_Est", gameplay, new Vector3(12.5f, 7f, 107.8f), new Vector3(27.5f, 7f, 107.8f));
            z.exitLine = Line("Sortie", z.transform, new Vector3(-12.5f, 7f, 122.2f), Vector3.forward);
            z.exitPoint = Empty("Rassemblement", z.transform, OnGround(-12.6f, 123.8f, 7f)).transform;
            return z;
        }

        static Transform[] SnakePath(Transform parent)
        {
            // Couloir réel de la berge ouest (relevé le 24/12, SerpentsTests.Releve_du_passage) : 6 m de large à l'entrée, un recoin à
            // l'ouest (x -11, z 105), 7 m au tournant, puis un goulot de 3 m vers z 112-113. Le haut commence après le goulot.
            var path = new[] { new Vector3(7f, 0, 103.5f), new Vector3(1.5f, 0, 105.2f), new Vector3(-4.8f, 0, 106.2f), new Vector3(-10.7f, 0, 104.9f), new Vector3(-11.8f, 0, 108.8f),
                               new Vector3(-12.2f, 0, 112.6f), new Vector3(-12.5f, 0, 117.5f), new Vector3(-13.5f, 0, 121.5f), new Vector3(-13.6f, 0, 124f) };
            return path.Select((p, i) => Empty($"Chemin_{i}", parent, OnGround(p.x, p.z, 7f)).transform).ToArray();
        }

        /// <summary>
        /// Deux serpents, en bas seulement (demande du 24/12/2026). Le premier regarde le couloir d'entrée depuis la rive, le second le
        /// tournant ; ni leur regard ni leur poursuite n'atteignent le départ, le recoin entre les deux ou le goulot du haut.
        /// </summary>
        static SnakeSentinel[] PalierSnakes(Transform parent)
        {
            void Common(SnakeSentinel s)
            {
                s.warnsFirst = true;
                s.detectTime = 1f;                                 // puis 0,2 s dressé avant de bondir : 1,2 s pour réagir
                s.sweepPeriod = 5f;
                s.chaseSpeed = 9f;                                 // un bond : prévenu longtemps, on ne le distance pas en courant
            }
            return new[]
            {
                Snake(parent, new Vector3(-4.4f, 0f, 102.1f), 0f, false, s => { Common(s); s.viewDistance = 5.6f; s.viewAngle = 76f; s.sweepAngle = 58f; s.leash = 4f; }, LowSnakeHeight),
                Snake(parent, new Vector3(-8f, 0f, 110.5f), 235f, false, s => { Common(s); s.viewDistance = 5.6f; s.viewAngle = 72f; s.sweepAngle = 32f; s.leash = 3.8f; }, LowSnakeHeight),
            };
        }
        const float LowSnakeHeight = 1.7f;                             // 1,75 m d'anneaux : un quart du passage, à peine plus haut qu'un caméléon

        /// <summary>
        /// Remplace les serpents, le chemin des bots et les repères du palier 4 dans la scène, sans reconstruire la map
        /// (menu et ligne de commande : -executeMethod Chameleo.EditorTools.Niveau02Builder.ReplaceSnakes).
        /// </summary>
        [MenuItem("Chaméléo/Serpents de la map 2")]
        public static void ReplaceSnakes()
        {
            ground = LayerMask.NameToLayer(Layers.GroundName);
            gameplayLayer = LayerMask.NameToLayer(Layers.GameplayName);
            water = LayerMask.NameToLayer(Layers.WaterName);
            genDir = GenDir;
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Physics.SyncTransforms();
            var z = Object.FindObjectsByType<Palier4Serpents>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
            foreach (var s in z.GetComponentsInChildren<SnakeSentinel>(true)) Object.DestroyImmediate(s.gameObject);
            foreach (var p in z.path) if (p) Object.DestroyImmediate(p.gameObject);
            foreach (var sign in Object.FindObjectsByType<Level01.PowerFloorSign>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(s => s.zone == z)) Object.DestroyImmediate(sign.gameObject);
            z.path = SnakePath(z.transform);
            z.snakes = PalierSnakes(z.transform);
            EditorUtility.SetDirty(z);
            foreach (var old in new[] { "Serpent_106", "Serpent_117", "Serpent_Cache_122" })
            {
                AssetDatabase.DeleteAsset($"{GenDir}/M_Regard_{old}.mat");
                AssetDatabase.DeleteAsset($"{GenDir}/Regard_{old}.asset");
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"NIVEAU02_SERPENTS {string.Join(" ", z.snakes.Select(s => s.transform.position.ToString("F1")))}, {z.path.Length} points de chemin");
        }

        /// <param name="setup">Réglages du comportement, appliqués avant de tracer le cône de vision (qui en prend la portée et l'angle).</param>
        internal static SnakeSentinel Snake(Transform parent, Vector3 p, float yaw, bool hidden, System.Action<SnakeSentinel> setup = null, float height = SnakeHeight)
        {
            var pos = OnGround(p.x, p.z, 7f);
            var root = Empty(hidden ? "Serpent_Cache" : "Serpent", parent, pos);
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChameleoSetup.CharactersDir + "/serpent.fbx");
            if (modelPrefab)
            {
                var sentinel = root.AddComponent<SnakeSentinel>();
                sentinel.hidden = hidden;
                sentinel.showGaze = true;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                model.name = "Modele_Serpent";
                model.transform.SetParent(root.transform, false);
                ChameleoSetup.FitHeight(model.transform, height);
                var renderers = model.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                model.transform.position += Vector3.up * (pos.y - bounds.min.y);
                foreach (var r in renderers) r.shadowCastingMode = ShadowCastingMode.On;
                BrightenSnake(renderers);
                sentinel.body = renderers;
                sentinel.head = Empty("Regard", root.transform, root.transform.TransformPoint(new Vector3(0f, 0.45f, 0.35f))).transform;
                sentinel.neck = model.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "cou_racine");
                setup?.Invoke(sentinel);
                AddVisionCone(sentinel, root, p);
                return sentinel;
            }
            var green = ChameleoSetup.SaveMaterial("M_Serpent", new Color(0.32f, 0.55f, 0.18f), 0.55f);
            var belly = ChameleoSetup.SaveMaterial("M_Serpent_Ventre", new Color(0.85f, 0.8f, 0.35f), 0.4f);
            var eye = ChameleoSetup.SaveMaterial("M_Serpent_Oeil", new Color(1f, 0.85f, 0.1f), 0.8f);
            eye.EnableKeyword("_EMISSION");
            eye.SetColor("_EmissionColor", new Color(1f, 0.7f, 0.1f) * 2f);
            var body = new List<Renderer>();
            var segs = new List<Transform>();
            for (int i = 0; i < 16; i++)
            {
                float k = i / 15f;
                float r = Mathf.Lerp(0.3f, 0.07f, k * k);
                var s = Prim(PrimitiveType.Sphere, $"Anneau_{i}", root.transform, root.transform.TransformPoint(new Vector3(0f, r * 0.85f, -0.25f - i * 0.2f)),
                    new Vector3(r * 2.1f, r * 1.7f, r * 2.6f), i % 3 == 1 ? belly : green, 0, false);
                body.Add(s.GetComponent<Renderer>());
                segs.Add(s.transform);
            }
            var head = Prim(PrimitiveType.Sphere, "Tete", root.transform, root.transform.TransformPoint(new Vector3(0f, 0.45f, 0.35f)), new Vector3(0.46f, 0.34f, 0.6f), green, 0, false);
            body.Add(head.GetComponent<Renderer>());
            for (int side = -1; side <= 1; side += 2)
                body.Add(Prim(PrimitiveType.Sphere, "Oeil", head.transform, head.transform.TransformPoint(new Vector3(0.32f * side, 0.25f, 0.3f)), Vector3.one * 0.1f, eye, 0, false).GetComponent<Renderer>());
            var s0 = root.AddComponent<SnakeSentinel>();
            s0.hidden = hidden;
            s0.head = head.transform;
            s0.body = body.ToArray();
            s0.segments = segs.ToArray();
            setup?.Invoke(s0);
            AddVisionCone(s0, root, p);
            return s0;
        }

        static void AddVisionCone(SnakeSentinel s0, GameObject root, Vector3 p)
        {
            var cone = new GameObject("Cone_Vision", typeof(MeshFilter), typeof(MeshRenderer));
            cone.transform.SetParent(root.transform, false);
            cone.transform.localPosition = Vector3.up * 0.1f;
            cone.GetComponent<MeshFilter>().sharedMesh = SaveMesh(ProceduralMeshes.Fan(s0.viewDistance, s0.viewAngle, 24, new Color(1f, 0.92f, 0.4f, 0.55f)), "Regard_" + root.name + "_" + Mathf.RoundToInt(p.z));
            var coneMat = new Material(MaterialLibrary.VertexColor(false));
            string coneMatPath = $"{GenDir}/M_Regard_{root.name}_{Mathf.RoundToInt(p.z)}.mat";
            AssetDatabase.DeleteAsset(coneMatPath);
            AssetDatabase.CreateAsset(coneMat, coneMatPath);
            cone.GetComponent<MeshRenderer>().sharedMaterial = coneMat;
            cone.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            s0.cone = cone.GetComponent<MeshRenderer>();
        }

        // ------------------------------------------------------------------ palier 5 : plaque et tyrolienne

        internal static PuzzleZone BuildPalier5()
        {
            var z = Zone<Palier5Tyrolienne>("Tyrolienne", 5, "La tyrolienne",
                "Caléane révèle l'anneau caché dans les embruns, Caléon y tend sa langue : traversez un par un.");
            z.checkpoint = Spawns("Palier5", z.transform, new Vector3(-13.6f, 7f, 123.0f), new Vector3(-13.6f, 7f, 124.4f), new Vector3(-14.8f, 7f, 123.0f), new Vector3(-14.8f, 7f, 124.4f));
            var dark = Mat("M_Bois_Sombre", new Color(0.35f, 0.24f, 0.14f));
            Dock("Ponton_Plaque", "KIT_Ponton_Plaque", z.transform, new Vector3(-9.9f, 7.25f, 124.0f), new Vector3(5.0f, 0.2f, 2.6f));
            Dock("Ponton_Arrivee", "KIT_Ponton_Quai", z.transform, new Vector3(-2.3f, 6.9f, 125.9f), new Vector3(2.6f, 0.2f, 6.8f));
            RockWall("Barrage_Berge_Ouest", gameplay, new Vector3(-19.5f, 7f, 126.4f), new Vector3(-3.8f, 7f, 126.4f));
            var plateRoot = Empty("Plaque_Caleon", z.transform, new Vector3(-8.2f, 7.35f, 124.0f));
            var plate = plateRoot.AddComponent<PressurePlate>();
            plate.requireSpecific = true;
            plate.requiredCharacter = CharacterId.Caleon;
            plate.size = new Vector2(1.5f, 1.5f);
            var plateMat = ChameleoSetup.SaveMaterial("M_Plaque", new Color(0.35f, 0.6f, 0.4f), 0.5f);
            var top = Prim(PrimitiveType.Cylinder, "Dessus", plateRoot.transform, new Vector3(-8.2f, 7.41f, 124.0f), new Vector3(1.3f, 0.04f, 1.3f), plateMat, 0, false);
            plate.plateTop = top.transform;
            plate.glow = top.GetComponent<Renderer>();
            // posé sur le dessus : il descend avec lui, et la plaque enfoncée reste au-dessus des planches
            Prim(PrimitiveType.Cube, "Pictogramme_Vert", top.transform, new Vector3(-8.2f, 7.452f, 124.0f), new Vector3(0.5f / 1.3f, 0.25f, 0.5f / 1.3f),
                ChameleoSetup.SaveMaterial("M_Plaque_Pictogramme", new Color(0.3f, 0.85f, 0.35f), 0.3f), 0, false, Quaternion.Euler(0f, 45f, 0f));
            var gold = Mat("M_Lumiere_Doree", new Color(1f, 0.8f, 0.35f));
            Prim(PrimitiveType.Cylinder, "Poteau_Anneau", z.transform, new Vector3(-3.0f, 7.75f, 124.0f), new Vector3(0.18f, 0.75f, 0.18f), dark, ground, true);
            var ring = new GameObject("Anneau_Tyrolienne", typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(z.transform);
            ring.transform.SetPositionAndRotation(new Vector3(-3.0f, 8.55f, 124.0f), Quaternion.Euler(0f, 90f, 0f));
            ring.GetComponent<MeshFilter>().sharedMesh = SaveMesh(Torus(0.3f, 0.06f), "Anneau_Tyrolienne");
            ring.GetComponent<MeshRenderer>().sharedMaterial = gold;
            var station = z.gameObject.AddComponent<ZiplineStation>();
            station.plate = plate;
            station.ring = ring.transform;
            station.ringRenderer = ring.GetComponent<MeshRenderer>();
            station.arrival = Empty("Arrivee", z.transform, new Vector3(-2.3f, 7.0f, 125.4f)).transform;
            z.station = station;
            z.veil = Empty("Embruns_Anneau", z.transform, ring.transform.position).AddComponent<VeiledRing>();
            z.veil.station = station;
            z.queuePoint = Empty("File_Attente", z.transform, new Vector3(-11.2f, 7.35f, 124.0f)).transform;
            z.arrivalWait = Empty("Attente_Arrivee", z.transform, new Vector3(-2.3f, 7.0f, 128.0f)).transform;
            // Surface « de capture » un peu au-dessus de l'eau visible (6,3 m) : les rives immergées en pente comptent comme de l'eau,
            // sinon on pourrait contourner la tyrolienne à pied par les hauts-fonds (relevé MapInspector).
            Water("Bassin", z.transform, new Vector3(4f, 5.6f, 118f), new Vector3(29f, 2.6f, 23f), 6.75f, Vector3.zero, WaterVolume.Mode.Still, 3f);
            z.exitLine = Line("Sortie", z.transform, new Vector3(-4.8f, 7f, 124f), Vector3.right);
            z.exitPoint = Empty("Rassemblement", z.transform, OnGround(1f, 132f, 7f)).transform;
            return z;
        }

        // ------------------------------------------------------------------ palier 6 : nénuphar circulaire

        internal static PuzzleZone BuildPalier6()
        {
            var z = Zone<Palier6NenupharCirculaire>("NenupharCirculaire", 6, "Le lotus des quatre pouvoirs",
                "Réunissez-vous sur le lotus et donnez-lui vos quatre pouvoirs.");
            Vector3 o = OnGround(19f, 152.5f, 10.5f);
            float g = o.y;
            z.checkpoint = Spawns("Palier6", z.transform, new Vector3(5.0f, g, 151.6f), new Vector3(5.0f, g, 153.4f), new Vector3(3.8f, g, 151.6f), new Vector3(3.8f, g, 153.4f));
            var stone = Mat("M_Menhir", new Color(0.5f, 0.5f, 0.48f));
            for (int i = 0; i < 26; i++)
            {
                float a = i / 26f * Mathf.PI * 2f;
                float deg = Mathf.Repeat(a * Mathf.Rad2Deg, 360f);
                if (deg < 16f || deg > 344f || (deg > 164f && deg < 196f)) continue;   // ouvertures : pontons de départ (ouest) et d'arrivée (est)
                var p = o + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 6.7f;
                Prim(PrimitiveType.Cube, $"Pierre_Cercle_{i:00}", z.transform, p + Vector3.up * 1.4f, new Vector3(1.1f, 2.8f + (i % 3) * 0.3f, 0.9f), stone, ground, true,
                    Quaternion.Euler(0f, -deg + 90f, i % 2 == 0 ? 4f : -3f));
            }
            RockWall("Fermeture_Nord", gameplay, new Vector3(12.5f, g, 159.4f), new Vector3(25.5f, g, 159.4f), 3f, 1.4f);
            RockWall("Fermeture_Sud", gameplay, new Vector3(12.5f, g, 145.6f), new Vector3(25.5f, g, 145.6f), 3f, 1.4f);
            var waterMat = Mat("M_Eau_Bassin", new Color(0.3f, 0.6f, 0.65f, 0.78f));
            var disc = new GameObject("Eau_Source", typeof(MeshFilter), typeof(MeshRenderer));
            disc.transform.SetParent(z.transform);
            disc.transform.position = o + Vector3.up * 0.65f;
            disc.GetComponent<MeshFilter>().sharedMesh = SaveMesh(ProceduralMeshes.Disc(6.5f, 48), "Disque_Source");
            disc.GetComponent<MeshRenderer>().sharedMaterial = waterMat;
            z.pond = Water("Eau_Cercle", z.transform, o + Vector3.up * 0.4f, new Vector3(12.4f, 1.6f, 12.4f), g + 0.65f, Vector3.zero, WaterVolume.Mode.Still, 2f);
            z.pond.circular = true;
            Dock("Ponton_Depart", "KIT_Ponton_Source", z.transform, new Vector3(11.6f, g + 0.82f, 152.5f), new Vector3(4.8f, 0.2f, 2.4f));
            Dock("Rampe_Depart", "KIT_Rampe", z.transform, new Vector3(8.0f, g + 0.42f, 152.5f), new Vector3(2.6f, 0.2f, 2.4f), Quaternion.Euler(0f, 0f, 17f));
            Dock("Ponton_Arrivee", "KIT_Ponton_Source", z.transform, new Vector3(26.4f, g + 0.82f, 152.5f), new Vector3(4.8f, 0.2f, 2.4f));
            Dock("Rampe_Arrivee", "KIT_Rampe", z.transform, new Vector3(30.0f, g + 0.42f, 152.5f), new Vector3(2.6f, 0.2f, 2.4f), Quaternion.Euler(0f, 0f, -17f));
            var lily = Mat("M_Nenuphar", new Color(0.3f, 0.65f, 0.3f));
            z.padA = Pad(z.transform, "Petit_Nenuphar_A", new Vector3(15.4f, g + 0.72f, 152.5f), z.padRadius, lily).transform;
            var center = Pad(z.transform, "Nenuphar_Du_Cercle", new Vector3(19f, g + 0.72f, 152.5f), z.centerRadius, lily);
            z.center = center.transform;
            z.padB = Pad(z.transform, "Petit_Nenuphar_B", new Vector3(22.6f, g + 0.72f, 152.5f), z.padRadius, lily).transform;
            foreach (var pad in new[] { z.padA, z.padB }) pad.GetComponent<BoxCollider>().size = new Vector3(3.5f, 0.14f, 2.8f);   // sol continu du ponton au lotus
            center.GetComponent<BoxCollider>().size = new Vector3(z.centerRadius * 2f, 0.14f, z.centerRadius * 2f);
            DressLotus(z);
            FenceLotus(z, g + 0.92f);
            var slots = new List<Renderer>();
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                var m = ChameleoSetup.SaveMaterial($"M_Fleur_Cercle_{i}", new Color(0.95f, 0.9f, 0.8f), 0.4f);
                m.EnableKeyword("_EMISSION");
                slots.Add(Prim(PrimitiveType.Cylinder, $"Place_{i}", z.center, z.center.position + new Vector3(Mathf.Cos(a) * SlotDistance, 0.12f, Mathf.Sin(a) * SlotDistance), new Vector3(0.95f, 0.02f, 0.95f), m, 0, false).GetComponent<Renderer>());
            }
            z.slotLights = slots.ToArray();
            z.nearStand = Line("Bord_Depart", z.transform, new Vector3(13.6f, g + 0.92f, 152.5f), Vector3.right);
            z.farStand = Empty("Bord_Arrivee", z.transform, new Vector3(24.6f, g + 0.92f, 152.5f)).transform;
            z.exitLine = Line("Sortie", z.transform, new Vector3(24.1f, g, 152.5f), Vector3.right);
            z.exitPoint = Empty("Rassemblement", z.transform, OnGround(30.5f, 156.5f, g)).transform;
            return z;
        }

        internal static GameObject Pad(Transform parent, string name, Vector3 pos, float radius, Material mat)
        {
            var root = Empty(name, parent, pos);
            root.layer = gameplayLayer;
            Prim(PrimitiveType.Cylinder, "Feuille", root.transform, pos, new Vector3(radius * 2f, 0.05f, radius * 2f), mat, gameplayLayer, false);
            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(radius * 1.8f, 0.14f, radius * 1.8f);
            root.AddComponent<UnsafeGround>();
            return root;
        }

        // ------------------------------------------------------------------ palier 7 : rochers et poissons

        internal static PuzzleZone BuildPalier7()
        {
            var z = Zone<Palier7Poissons>("Poissons", 7, "La montée et le fleuve aux poissons",
                "Sautez de rocher en rocher. Sur un rocher occupé, les poissons ne sautent plus.");
            float g = GroundY(28f, 157f, 10.5f);
            z.checkpoint = Spawns("Palier7", z.transform, new Vector3(27f, g, 156.8f), new Vector3(29f, g, 156.8f), new Vector3(27f, g, 155.4f), new Vector3(29f, g, 155.4f));
            z.southTakeoff = Line("Elan_Rive_Sud", z.transform, new Vector3(28f, g, 159.0f), Vector3.forward);
            var rocks = new List<FishRock>();
            var fish = new List<JumpingFish>();
            for (int i = 0; i < 8; i++)
            {
                float zc = 160.9f + i * 2.9f;
                float x = 28f + (i % 2 == 0 ? -0.4f : 0.4f);
                float top = 9.9f + i * 0.1f;
                var r = Empty($"Rocher_{i + 1}", z.transform, new Vector3(x, top, zc));
                r.layer = gameplayLayer;
                Kit("KIT_Rocher_Gue_" + i % 3, r.transform, r.transform.position, i * 47f);
                var col = r.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, -0.3f, 0f);
                col.size = new Vector3(1.6f, 0.6f, 1.6f);
                r.AddComponent<UnsafeGround>();
                rocks.Add(r.AddComponent<FishRock>());
                var f = Empty($"Poisson_{i + 1}", z.transform, new Vector3(x, 8.3f, zc)).AddComponent<JumpingFish>();
                var body = Empty("Corps", f.transform, new Vector3(x, 8.0f, zc));
                Kit("KIT_Koi", body.transform, body.transform.position, 0f, 1.1f);
                f.body = body.transform;
                f.rock = rocks[i];
                f.axis = Vector3.right;
                f.waterY = 8.3f;
                f.period = 2.8f;
                f.phase = i * 0.7f;
                fish.Add(f);
            }
            z.rocks = rocks.ToArray();
            z.fish = fish.ToArray();
            z.northLanding = Empty("Reception_Rive_Nord", z.transform, new Vector3(28f, GroundY(28f, 183.4f, 10.5f), 183.4f)).transform;
            Water("Fleuve", z.transform, new Vector3(-6.25f, 7.2f, 171f), new Vector3(113.5f, 4.2f, 24.6f), 8.3f, new Vector3(2.0f, 0f, 0f), WaterVolume.Mode.Current, 12f).bankMargin = 1.4f;
            z.exitLine = Line("Sortie", z.transform, new Vector3(28f, 10.5f, 182.6f), Vector3.forward);
            z.exitPoint = Empty("Rassemblement", z.transform, OnGround(12f, 191f, 10.5f)).transform;
            return z;
        }

        // ------------------------------------------------------------------ final : la Source des couleurs

        internal static PuzzleZone BuildFinal(GameObject inter)
        {
            var z = Zone<RainbowFinale>("SourceDesCouleurs", 8, "La Source des couleurs",
                "Réunissez les quatre caméléons autour de la Source pour lui rendre ses couleurs.");
            z.staging = RainbowFinale.Staging.Falls;                     // mise en scène propre à la map (refonte)
            z.checkpoint = SpawnFromFbx(inter, "SPAWN_Z5_", "Final");
            var all = inter.GetComponentsInChildren<Transform>(true);
            var src = all.FirstOrDefault(t => t.name == "INT_Z5_Source");
            z.source = src ? src : Empty("Source", z.transform, B(0f, 236f, 16.3f)).transform;
            z.sourceRenderers = all.Where(t => t.name.StartsWith("INT_Z5_Source")).Select(t => t.GetComponent<Renderer>()).Where(r => r).ToArray();
            string[] socles = { "INT_Z5_Socle_Orange", "INT_Z5_Socle_Bleu", "INT_Z5_Socle_Vert", "INT_Z5_Socle_Violet" };
            z.socles = socles.Select(n => all.FirstOrDefault(t => t.name == n))
                .Select(t => t ? Empty("Place_" + t.name.Substring(13), z.transform, t.position + Vector3.up * 0.3f).transform : null).ToArray();
            var colored = ChameleoSetup.SaveMaterial("M_Source_Coloree_Unity", new Color(0.42f, 0.82f, 1f), 0.9f);
            colored.EnableKeyword("_EMISSION");
            colored.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // sinon URP retire la lueur (voir Niveau01Builder.KeepGlowing)
            colored.SetColor("_EmissionColor", new Color(0.9f, 0.6f, 1.3f) * 0.35f);   // finition : un cœur coloré, pas un disque blanc saturé
            z.coloredMaterial = colored;
            var rainbow = new GameObject("Arc_En_Ciel", typeof(MeshFilter), typeof(MeshRenderer));
            rainbow.transform.SetParent(z.transform);
            rainbow.transform.position = z.source.position + new Vector3(0f, -1f, 14f);
            rainbow.GetComponent<MeshFilter>().sharedMesh = SaveMesh(ProceduralMeshes.Rainbow(15f, 3.2f, 64), "Arc_En_Ciel");
            string rainbowPath = GenDir + "/M_Arc_En_Ciel.mat";
            AssetDatabase.DeleteAsset(rainbowPath);
            var rainbowMat = new Material(MaterialLibrary.VertexColor(true));
            AssetDatabase.CreateAsset(rainbowMat, rainbowPath);
            rainbow.GetComponent<MeshRenderer>().sharedMaterial = rainbowMat;
            rainbow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            z.rainbow = rainbow.transform;
            var lights = new List<Light>();
            Color[] colors = { new Color(1f, 0.55f, 0.15f), new Color(0.25f, 0.55f, 1f), new Color(0.3f, 0.85f, 0.35f), new Color(0.66f, 0.38f, 0.98f) };
            for (int i = 0; i < 4; i++)
            {
                var l = Empty($"Lumiere_Finale_{i}", z.transform, (z.socles[i] ? z.socles[i].position : z.source.position) + Vector3.up * 2.5f).AddComponent<Light>();
                l.type = LightType.Point;
                l.color = colors[i];
                l.intensity = 1.5f;
                l.range = 9f;
                lights.Add(l);
            }
            z.finaleLights = lights.ToArray();
            z.colorVolume = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.name == "PostTraitement_Couleurs");
            return z;
        }

        // ------------------------------------------------------------------ navigation des bots

        internal static NavMeshSurface surface;

        /// <summary>NavMesh des bots ; avec les paliers, une seconde cuisson après avoir rendu solides les décors posés sur les chemins.</summary>
        internal static void BakeNavMesh(PuzzleZone[] zones = null)
        {
            surface = new GameObject("Navigation_Bots").AddComponent<NavMeshSurface>();
            surface.transform.SetParent(level);
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << ground;
            surface.agentTypeID = 0;
            surface.BuildNavMesh();
            if (zones != null && AddDecorObstacles(zones) > 0)
            {
                Physics.SyncTransforms();
                surface.BuildNavMesh();
            }
            BatchPlantsAwayFromPaths();
        }

        /// <summary>
        /// Végétation réactive (LivingDecor) loin des chemins : refusionnée en lots statiques, elle ne sera jamais frôlée ; seule celle au
        /// bord d'une zone de marche reste mobile. Sans ce tri, la map 2 (très végétale) perdait les quatre cinquièmes de ses images/s.
        /// </summary>
        internal static int BatchPlantsAwayFromPaths()
        {
            int batched = 0, kept = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!LivingDecor.IsReactivePlant(r.name)) continue;
                var go = r.gameObject;
                var flags = GameObjectUtility.GetStaticEditorFlags(go);
                if ((flags & StaticEditorFlags.BatchingStatic) != 0) continue;
                var b = r.bounds;
                var foot = new Vector3(b.center.x, b.min.y + 0.2f, b.center.z);
                bool nearPath = NavMesh.SamplePosition(foot, out var hit, Mathf.Max(b.extents.x, b.extents.z) + 1f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - b.min.y) < 1.5f;
                if (nearPath) { kept++; continue; }
                GameObjectUtility.SetStaticEditorFlags(go, flags | StaticEditorFlags.BatchingStatic);
                batched++;
            }
            Debug.Log($"VEGETATION {kept} plantes vivantes au bord des chemins, {batched} refusionnées en lots statiques");
            return batched;
        }

        internal static void SaveNavMesh(string name = "NavMesh_Niveau02")
        {
            if (!surface || !surface.navMeshData) return;
            string path = $"{genDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
            EditorUtility.SetDirty(surface);
        }

        // ------------------------------------------------------------------ captures de contrôle

        internal static void Captures(GroupCamera rig, List<PuzzleZone> zones, string prefix = "n2", Vector3? overview = null, Vector3? overviewTarget = null)
        {
            var cam = rig.GetComponent<Camera>();
            Vector3 savedPos = cam.transform.position;
            Quaternion savedRot = cam.transform.rotation;
            var previews = PreviewCharacters(zones[0].checkpoint);
            foreach (var z in zones)
            {
                Vector3 focus = FocusOf(z);
                cam.transform.position = focus + rig.offset * 1.55f;
                cam.transform.rotation = Quaternion.LookRotation(-rig.offset.normalized);
                ChameleoSetup.Capture(cam, $"Logs/captures/{prefix}_palier{z.index}.png");
            }
            cam.transform.position = zones[0].checkpoint.transform.position + new Vector3(0f, 3.5f, -7f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -2.2f, 7f));
            ChameleoSetup.Capture(cam, $"Logs/captures/{prefix}_personnages.png");
            cam.transform.position = overview ?? new Vector3(60f, 120f, 40f);
            cam.transform.rotation = Quaternion.LookRotation(overviewTarget.HasValue ? overviewTarget.Value - cam.transform.position : new Vector3(-55f, -110f, 75f));
            ChameleoSetup.Capture(cam, $"Logs/captures/{prefix}_vue_ensemble.png");
            foreach (var p in previews) Object.DestroyImmediate(p);
            cam.transform.SetPositionAndRotation(savedPos, savedRot);
        }

        internal static Vector3 FocusOf(PuzzleZone z)
        {
            switch (z)
            {
                case Palier1Nenuphars _: return new Vector3(2f, 0f, 12f);
                case Palier2Rondins _: return new Vector3(0f, 0f, 23f);
                case Palier3Langues _: return new Vector3(-0.5f, 4f, 69f);
                case Palier4Serpents _: return new Vector3(-9f, 7f, 110f);
                case Palier5Tyrolienne _: return new Vector3(-6f, 7f, 124f);
                case Palier6NenupharCirculaire _: return new Vector3(19f, 10.5f, 152.5f);
                case Palier7Poissons _: return new Vector3(28f, 10f, 171f);
                case RainbowFinale f: return f.source ? f.source.position : Vector3.zero;
                default: return z.transform.position;
            }
        }

        /// <summary>Modèles posés au départ le temps de la capture (vérification des proportions, matériaux et orientation).</summary>
        internal static List<GameObject> PreviewCharacters(SpawnGroup spawn)
        {
            var list = new List<GameObject>();
            var roster = AssetDatabase.LoadAssetAtPath<CharacterRoster>(ChameleoSetup.ResourcesDir + "/CharacterRoster.asset");
            if (!roster) return list;
            for (int i = 0; i < 4; i++)
            {
                var d = roster.characters[i];
                var pose = spawn.GetPose(i);
                GameObject go;
                if (d.modelPrefab)
                {
                    go = (GameObject)PrefabUtility.InstantiatePrefab(d.modelPrefab);
                    foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = d.modelMaterial;
                    go.transform.rotation = Quaternion.Euler(0f, d.visualYaw, 0f) * go.transform.rotation;
                    ChameleoSetup.FitHeight(go.transform, d.visualHeight);
                }
                else
                {
                    go = new GameObject("Apercu_Placeholder");
                    PlaceholderBuilder.Build(go.transform, d.color, d.visualHeight);
                }
                go.transform.position = pose.position;
                var rs = go.GetComponentsInChildren<Renderer>();
                Debug.Log($"APERCU {d.displayName}: pos={go.transform.position} renderers={rs.Length} " +
                          string.Join(" ", rs.Select(r => $"{r.GetType().Name}:{r.bounds.center}/{r.bounds.size}/{(r.sharedMaterial ? r.sharedMaterial.name : "null")}/{r.enabled}")));
                list.Add(go);
            }
            return list;
        }
    }
}
