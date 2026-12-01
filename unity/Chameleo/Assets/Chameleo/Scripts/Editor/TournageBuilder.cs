using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Scènes de tournage de la bande-annonce (jamais incluses dans le jeu) : plateau de présentation des personnages, et maps 1 et 4
    /// montées à partir de leurs exports Blender (décor, collisions, éléments) avec une zone d'exploration pour les bots — leur gameplay
    /// n'est pas encore programmé dans Unity. Build dédiée : Builds/Tournage (le jeu du Bureau n'est pas touché).
    /// </summary>
    public static class TournageBuilder
    {
        const string Dir = ChameleoSetup.ScenesDir + "/Tournage";
        const string StudioScene = Dir + "/Tournage_Studio.unity";
        const string Map1Scene = Dir + "/Tournage_Niveau01.unity";
        const string Map4Scene = Dir + "/Tournage_Niveau04.unity";

        [MenuItem("Chaméléo/Tournage/Construire les scènes de tournage")]
        public static void BuildAll()
        {
            ChameleoSetup.EnsureFolder(Dir);
            BuildStudio();
            BuildBlenderLevel(Map1Scene, ChameleoSetup.Root + "/Art/Niveau01", "niveau_01", "Map 1 — La grande forêt", false,
                new[] { new Vector3(-6f, 0f, 1.5f), new Vector3(-3.6f, 0f, 1.8f) });
            BuildBlenderLevel(Map4Scene, ChameleoSetup.Root + "/Art/Niveau04", "niveau_04", "Map 4 — La canopée", true,
                new[] { new Vector3(-1.5f, 30f, 0f), new Vector3(-2.4f, 30f, 8.6f) });
            Debug.Log("TOURNAGE_SCENES_DONE");
        }

        [MenuItem("Chaméléo/Tournage/Construire l'application de tournage")]
        public static void BuildPlayer()
        {
            var scenes = new[] { ChameleoSetup.AccueilScene, Niveau02Builder.ScenePath, Niveau03Builder.ScenePath, StudioScene, Map1Scene, Map4Scene };
            Directory.CreateDirectory("Builds/Tournage");
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = "Builds/Tournage/Chameleo_Tournage.app", target = BuildTarget.StandaloneOSX, options = BuildOptions.None,
            });
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            Debug.Log($"TOURNAGE_BUILD {report.summary.result} {report.summary.totalSize / (1024 * 1024)} Mo");
        }

        // ------------------------------------------------------------------ plateau de présentation

        static void BuildStudio()
        {
            ground = LayerMask.NameToLayer(Layers.GroundName);
            gameplayLayer = LayerMask.NameToLayer(Layers.GameplayName);
            genDir = Dir;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            level = new GameObject("Plateau").transform;
            var cam = ChameleoSetup.CreateCamera(new Color(0.035f, 0.035f, 0.07f));
            cam.transform.position = new Vector3(0f, 1.5f, 6f);
            cam.transform.rotation = Quaternion.Euler(8f, 180f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.3f, 0.32f, 0.45f);
            RenderSettings.ambientEquatorColor = new Color(0.16f, 0.16f, 0.24f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.06f, 0.09f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.035f, 0.035f, 0.07f);
            RenderSettings.fogStartDistance = 9f;
            RenderSettings.fogEndDistance = 26f;
            var key = ChameleoSetup.CreateSun(new Vector3(38f, 155f, 0f), 1.15f);
            key.transform.SetParent(level);
            var floor = Prim(PrimitiveType.Cylinder, "Sol", level, new Vector3(0f, -0.05f, 0f), new Vector3(40f, 0.05f, 40f),
                ChameleoSetup.SaveMaterial("MT_Sol_Plateau", new Color(0.07f, 0.075f, 0.1f), 0.82f), ground, true);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, 1f);
            string[] names = { "Orange", "Bleu", "Vert", "Violet" };
            Color[] colors = { new Color(1f, 0.55f, 0.15f), new Color(0.25f, 0.55f, 1f), new Color(0.3f, 0.85f, 0.35f), new Color(0.7f, 0.42f, 1f) };
            var crystal = AssetDatabase.LoadAssetAtPath<Mesh>(ChameleoSetup.Root + "/Art/Niveau03/Genere/Cristal_Prisme.asset");
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = Trailer.TrailerStudio.Stages[i];
                var glow = ChameleoSetup.SaveMaterial("MT_Halo_" + names[i], colors[i], 0.4f);
                glow.EnableKeyword("_EMISSION");
                glow.SetColor("_EmissionColor", colors[i] * 1.4f);
                Prim(PrimitiveType.Cylinder, "Halo_" + names[i], level, p + Vector3.up * 0.01f, new Vector3(2.2f, 0.01f, 2.2f), glow, 0, false);
                Light(level, "Contre_Jour_" + names[i], p + new Vector3(0f, 2.6f, -2.2f), colors[i], 7f, 7f);
                Light(level, "Face_" + names[i], p + new Vector3(0.8f, 2.2f, 2.8f), new Color(1f, 0.95f, 0.88f), 2.2f, 8f);
            }
            // Caléo : un amas de cristal à briser.
            var rock = Box("Cristal_A_Briser", level, Trailer.TrailerStudio.Stages[0] + new Vector3(1.3f, 1f, 0f), new Vector3(0.9f, 2f, 1.4f), null, gameplayLayer);
            Object.DestroyImmediate(rock.GetComponent<MeshRenderer>());
            var cyan = ChameleoSetup.SaveMaterial("MT_Cristal_Bleu", new Color(0.45f, 0.8f, 1f), 0.9f);
            cyan.EnableKeyword("_EMISSION");
            cyan.SetColor("_EmissionColor", new Color(0.45f, 0.8f, 1f) * 0.9f);
            for (int k = 0; k < 5; k++)
                CrystalAt(rock.transform, crystal, cyan, Trailer.TrailerStudio.Stages[0] + new Vector3(1.3f + (k % 2) * 0.2f, 0f, -0.55f + k * 0.28f), 1.3f + (k % 3) * 0.35f, k * 13f);
            var breakable = rock.AddComponent<BreakableCrystal>();
            breakable.mainCollider = rock.GetComponent<Collider>();
            breakable.color = new Color(0.45f, 0.8f, 1f);
            // Caléa : un serpent caché et une dalle fragile, signalés par « ! ».
            var snake = AssetDatabase.LoadAssetAtPath<GameObject>(ChameleoSetup.CharactersDir + "/serpent.fbx");
            Vector3 cs = Trailer.TrailerStudio.Stages[1];
            if (snake)
            {
                var s = (GameObject)PrefabUtility.InstantiatePrefab(snake);
                s.transform.SetParent(level);
                s.transform.position = cs + new Vector3(1.7f, 0f, -1.9f);
                s.transform.rotation = Quaternion.Euler(0f, -150f, 0f);
                ChameleoSetup.FitHeight(s.transform, 1.05f);
            }
            Marker(cs + new Vector3(1.7f, 0.9f, -1.9f), "Serpent");
            Marker(cs + new Vector3(-1.6f, 0.3f, -1.4f), "Dalle fragile");
            Box("Dalle_Fragile", level, cs + new Vector3(-1.6f, 0.02f, -1.4f), new Vector3(1.2f, 0.06f, 1.2f), ChameleoSetup.SaveMaterial("MT_Dalle", new Color(0.32f, 0.3f, 0.34f), 0.2f), 0, false);
            // Caléane : un cristal éteint que Révéler fait briller.
            var dim = ChameleoSetup.SaveMaterial("MT_Cristal_Indice", new Color(0.5f, 0.42f, 0.62f), 0.9f);
            var hint = new GameObject("Indice_Cache").AddComponent<RevealHint>();
            hint.transform.SetParent(level);
            hint.transform.position = Trailer.TrailerStudio.Stages[3] + new Vector3(1.7f, 0.8f, -1.3f);
            hint.color = colors[3];
            hint.caption = "Le bon cristal";
            hint.glowRenderers = new[] { CrystalAt(level, crystal, dim, Trailer.TrailerStudio.Stages[3] + new Vector3(1.7f, 0f, -1.3f), 1.5f, 20f) };
            var volume = new GameObject("PostTraitement", typeof(Volume)).GetComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile("PP_Plateau", 1.2f, 10f, 18f, 0.38f);
            EditorSceneManager.SaveScene(scene, StudioScene);
        }

        static Renderer CrystalAt(Transform parent, Mesh mesh, Material mat, Vector3 foot, float height, float yaw)
        {
            var go = new GameObject("Cristal", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var b = mesh.bounds;
            go.transform.localScale = new Vector3(height * 0.34f / b.size.x, height / b.size.y, height * 0.34f / b.size.z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, (yaw % 30f) - 10f);
            go.transform.position = foot - go.transform.rotation * Vector3.Scale(new Vector3(b.center.x, b.min.y, b.center.z), go.transform.localScale);
            return go.GetComponent<Renderer>();
        }

        static void Marker(Vector3 p, string label)
        {
            var m = new GameObject("Danger_" + label).AddComponent<DangerMarker>();
            m.transform.SetParent(level);
            m.transform.position = p;
            m.label = label;
        }

        static void Light(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent);
            l.transform.position = pos;
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------ maps 1 et 4 (décor Blender, exploration)

        static void BuildBlenderLevel(string scenePath, string artDir, string prefix, string title, bool sunset, Vector3[] route)
        {
            ground = LayerMask.NameToLayer(Layers.GroundName);
            gameplayLayer = LayerMask.NameToLayer(Layers.GameplayName);
            water = LayerMask.NameToLayer(Layers.WaterName);
            genDir = artDir + "/Genere";
            ChameleoSetup.EnsureFolder(genDir);
            PrepareImportersAt(artDir, prefix);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            level = new GameObject(Path.GetFileNameWithoutExtension(scenePath)).transform;
            var env = PlaceAt($"{artDir}/{prefix}_environment.fbx");
            var col = PlaceAt($"{artDir}/{prefix}_collisions.fbx");
            var inter = PlaceAt($"{artDir}/{prefix}_interactive.fbx");
            SetupCollisions(col, false);
            CollectMaterials(env, inter);
            var anim = new GameObject("Animations_Eau").transform;
            anim.SetParent(level);
            TuneMaterials(anim);
            foreach (var t in inter.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("TRIGGER_") || t.name.StartsWith("PATH_") || t.name.StartsWith("PLACEHOLDER_")) t.gameObject.SetActive(false);
            FinishEnvironment(env);
            Physics.SyncTransforms();
            Lighting(prefix, sunset);
            SetupCamera(env.transform);
            gameplay = new GameObject("Gameplay").transform;
            gameplay.SetParent(level);
            var zone = Zone<ExplorationZone>("Exploration", 1, title, "Exploration");
            zone.checkpoint = SpawnFromFbx(inter, "SPAWN_0", "Depart");
            zone.route = route.Select((p, i) => Empty("Etape_" + i, zone.transform, p).transform).ToArray();
            var director = new GameObject("LevelDirector").AddComponent<LevelDirector>();
            director.levelTitle = title;
            director.nextScene = "";
            director.zones = new PuzzleZone[] { zone };
            director.startSpawn = zone.checkpoint;
            BakeNavMesh();
            EditorSceneManager.SaveScene(scene, scenePath);
            SaveNavMesh("NavMesh_" + prefix);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"TOURNAGE_{prefix} depart={zone.checkpoint.transform.position}");
        }

        internal static void Lighting(string prefix, bool sunset)
        {
            var sun = ChameleoSetup.CreateSun(sunset ? new Vector3(22f, -60f, 0f) : new Vector3(48f, -35f, 0f), sunset ? 1.25f : 1.35f);
            if (sunset) sun.color = new Color(1f, 0.78f, 0.55f);
            sun.transform.SetParent(level);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sunset ? new Color(0.85f, 0.66f, 0.55f) : new Color(0.62f, 0.78f, 0.9f);
            RenderSettings.ambientEquatorColor = sunset ? new Color(0.6f, 0.45f, 0.4f) : new Color(0.45f, 0.58f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.2f, 0.18f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = sunset ? new Color(0.95f, 0.72f, 0.58f) : new Color(0.66f, 0.82f, 0.86f);
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 300f;
            string skyPath = $"{genDir}/Ciel_{prefix}.mat";
            AssetDatabase.DeleteAsset(skyPath);
            var sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetColor("_SkyTint", sunset ? new Color(1f, 0.6f, 0.45f) : new Color(0.45f, 0.7f, 0.85f));
            sky.SetColor("_GroundColor", sunset ? new Color(0.75f, 0.55f, 0.5f) : new Color(0.35f, 0.45f, 0.4f));
            sky.SetFloat("_AtmosphereThickness", sunset ? 1.6f : 0.85f);
            sky.SetFloat("_Exposure", 1.15f);
            AssetDatabase.CreateAsset(sky, skyPath);
            RenderSettings.skybox = sky;
            var volume = new GameObject("PostTraitement", typeof(Volume)).GetComponent<Volume>();
            volume.transform.SetParent(level);
            volume.isGlobal = true;
            volume.sharedProfile = Profile("PP_" + prefix, 0.7f, 10f, sunset ? 16f : 12f, 0.22f, sunset ? 14f : 4f);   // lumière du soir dorée pour la canopée
        }
    }
}
