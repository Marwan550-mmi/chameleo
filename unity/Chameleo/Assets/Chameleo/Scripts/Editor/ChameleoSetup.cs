using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Configuration du projet et des personnages, scènes d'accueil et d'attente de la map 3, captures de contrôle.
    /// Tout est reproductible : « Chaméléo > Tout reconstruire » ou en ligne de commande :
    ///   Unity -batchmode -projectPath … -executeMethod Chameleo.EditorTools.ChameleoSetup.BuildAll -quit
    /// </summary>
    public static class ChameleoSetup
    {
        public const string Root = "Assets/Chameleo";
        public const string ScenesDir = Root + "/Scenes";
        public const string DataDir = Root + "/Data";
        public const string CharactersDir = Root + "/Art/Characters";
        public const string ResourcesDir = Root + "/Resources/Chameleo";
        public const string AccueilScene = ScenesDir + "/Accueil.unity";
        public const string Map3Scene = ScenesDir + "/Niveau03_GrottesCristal.unity";

        /// <summary>Hauteur affichée et rotation du modèle de chaque caméléon (le 4e utilise un placeholder si son FBX manque).</summary>
        /// <summary>Foulées mesurées par SourceArt/convert_glb_to_fbx.py (m/s du modèle brut, hauteur brute) : Walk, Run, Hide.</summary>
        static readonly (CharacterId id, string file, float height, float yaw, float rawHeight, float walk, float run, float hide)[] Models =
        {
            (CharacterId.Caleo, "caleo", 1.12f, 0f, 1.676f, 1.064f, 2.401f, 0.794f),
            (CharacterId.Calea, "calea", 1.0f, 0f, 2.014f, 1.329f, 3.053f, 1.083f),
            (CharacterId.Caleon, "caleon", 1.05f, 0f, 1.617f, 0.974f, 2.147f, 0.681f),
            (CharacterId.Caleane, "caleane", 0.98f, 0f, 1.38f, 0.783f, 1.787f, 0.596f),
        };

        static readonly string[] LoopingClips = { "Idle", "Walk", "Run", "Camouflage", "Hide", "Dance", "Crouch" };

        [MenuItem("Chaméléo/Tout reconstruire", priority = 0)]
        public static void BuildAll()
        {
            ConfigureProject();
            ConfigureCharacters();
            Niveau01Builder.Build();
            Niveau02Builder.Build();
            Niveau03Builder.Build();
            Niveau03LumiereBuilder.Build();
            Niveau04Builder.Build();
            BuildMenuScenes();
            ConfigureBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("CHAMELEO_BUILD_ALL_DONE");
        }

        /// <summary>Reconstruit les maps 1 et 3 (reprises Blender de décembre 2026), l'accueil et la liste des scènes ;
        /// les maps 2 et 4 déjà validées restent telles quelles.</summary>
        [MenuItem("Chaméléo/Reconstruire les maps 1 et 3 (reprises)")]
        public static void BuildNewMaps()
        {
            ConfigureProject();
            ConfigureCharacters();
            Niveau01Builder.Build();
            Niveau03LumiereBuilder.Build();
            BuildMenuScenes();
            ConfigureBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("CHAMELEO_BUILD_NEW_MAPS_DONE");
        }

        /// <summary>Reconstruit les maps 3 et 4, l'accueil et la liste des scènes (la map 2 reste telle quelle).</summary>
        [MenuItem("Chaméléo/Reconstruire les maps 3 et 4")]
        public static void BuildMap3()
        {
            ConfigureProject();
            ConfigureCharacters();
            Niveau03Builder.Build();
            Niveau04Builder.Build();
            BuildMenuScenes();
            ConfigureBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("CHAMELEO_BUILD_MAP3_DONE");
        }

        // ------------------------------------------------------------------ projet

        [MenuItem("Chaméléo/1. Configurer le projet")]
        public static void ConfigureProject()
        {
            SetLayer(6, Layers.CharacterName);
            SetLayer(7, Layers.GroundName);
            SetLayer(8, Layers.GameplayName);
            SetLayer(9, Layers.WaterName);
            SetLayer(10, Layers.OccluderName);
            Physics.IgnoreLayerCollision(6, 6, true);
            for (int l = 0; l < 32; l++) Physics.IgnoreLayerCollision(10, l, true);   // collisions d'estompage : seulement pour les rayons de la caméra
            PlayerSettings.companyName = "Chameleo";
            PlayerSettings.productName = "Chaméléo";
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            ConfigureNavMeshAgent();
            var urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (urp)
            {
                urp.shadowDistance = 85f;
                urp.supportsHDR = true;
                urp.msaaSampleCount = 4;                                  // bords nets sur une télévision
                var so = new SerializedObject(urp);
                var res = so.FindProperty("m_MainLightShadowmapResolution");
                if (res != null) res.intValue = 4096;                     // ombres plus précises sur les personnages
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(urp);
            }
            AssetDatabase.SaveAssets();
        }

        static void SetLayer(int index, string name)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var p = tagManager.FindProperty("layers").GetArrayElementAtIndex(index);
            if (p.stringValue == name) return;
            p.stringValue = name;
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Gabarit de navigation des bots = gabarit des caméléons (0,35 m de rayon, 1 m de haut, marche de 0,35 m).</summary>
        static void ConfigureNavMeshAgent()
        {
            var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset").FirstOrDefault();
            if (asset == null) return;
            var so = new SerializedObject(asset);
            var settings = so.FindProperty("m_Settings");
            if (settings == null || settings.arraySize == 0) return;
            var agent = settings.GetArrayElementAtIndex(0);
            agent.FindPropertyRelative("agentRadius").floatValue = 0.35f;
            agent.FindPropertyRelative("agentHeight").floatValue = 1.0f;
            agent.FindPropertyRelative("agentClimb").floatValue = 0.35f;
            agent.FindPropertyRelative("agentSlope").floatValue = 40f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ personnages

        [MenuItem("Chaméléo/2. Configurer les personnages")]
        public static void ConfigureCharacters()
        {
            EnsureFolder(DataDir);
            EnsureFolder(ResourcesDir);
            var stats = LoadOrCreate<CharacterStats>(DataDir + "/StatistiquesCommunes.asset");
            var roster = LoadOrCreate<CharacterRoster>(ResourcesDir + "/CharacterRoster.asset");
            roster.stats = stats;
            stats.groundAcceleration = 24f;
            stats.groundDeceleration = 30f;
            stats.turnSpeed = 600f;
            EditorUtility.SetDirty(stats);
            foreach (var m in Models)
            {
                var def = LoadOrCreate<CharacterDefinition>($"{DataDir}/{m.id}.asset");
                def.id = m.id;
                OfficialValues.Apply(def);
                string fbx = $"{CharactersDir}/{m.file}.fbx";
                bool hasModel = File.Exists(fbx);
                if (hasModel)
                {
                    ConfigureModel(fbx);
                    def.modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                    def.modelMaterial = CreateModelMaterial(m.file);
                }
                else
                {
                    def.modelPrefab = null;
                    def.modelMaterial = null;
                }
                def.isPlaceholder = !hasModel;
                def.visualHeight = m.height;
                def.visualYaw = m.yaw;
                float scale = m.height / m.rawHeight;
                def.walkClipSpeed = m.walk * scale;
                def.runClipSpeed = m.run * scale;
                def.sneakClipSpeed = m.hide * scale;
                EditorUtility.SetDirty(def);
                roster.characters[(int)m.id] = def;
            }
            EditorUtility.SetDirty(roster);
            AssetDatabase.SaveAssets();
        }

        static void ConfigureModel(string path)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            bool changed = mi.animationType != ModelImporterAnimationType.Legacy || mi.materialImportMode != ModelImporterMaterialImportMode.None;
            mi.animationType = ModelImporterAnimationType.Legacy;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = true;
            if (changed) mi.SaveAndReimport();
            var takes = mi.importedTakeInfos;
            if (takes == null || takes.Length == 0) return;
            mi.clipAnimations = takes.Select(t =>
            {
                string clip = t.name.Contains("|") ? t.name.Substring(t.name.LastIndexOf('|') + 1) : t.name;
                bool loop = LoopingClips.Contains(clip);
                return new ModelImporterClipAnimation
                {
                    name = clip, takeName = t.name,
                    firstFrame = t.startTime * t.sampleRate, lastFrame = t.stopTime * t.sampleRate,
                    loopTime = loop, wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever
                };
            }).ToArray();
            mi.SaveAndReimport();
        }

        static Material CreateModelMaterial(string file)
        {
            string matPath = $"{CharactersDir}/M_{file}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            var baseTex = LoadTexture($"{CharactersDir}/{file}_BaseColor.png", false);
            var normal = LoadTexture($"{CharactersDir}/{file}_Normal.png", true);
            mat.SetTexture("_BaseMap", baseTex);
            mat.SetColor("_BaseColor", Color.white);
            if (normal)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Smoothness", 0.38f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D LoadTexture(string path, bool normal)
        {
            if (!File.Exists(path)) return null;
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type || ti.maxTextureSize != 2048)
            {
                ti.textureType = type;
                ti.sRGBTexture = !normal;
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ scènes de menu

        [MenuItem("Chaméléo/4. Construire l'accueil")]
        public static void BuildMenuScenes()
        {
            EnsureFolder(ScenesDir);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = CreateCamera(new Color(0.035f, 0.09f, 0.11f));
            cam.transform.position = new Vector3(0f, 1.5f, -5.6f);          // caméléons au centre, entre le titre et leurs plaques
            cam.transform.rotation = Quaternion.identity;
            cam.fieldOfView = 46f;
            CreateSun(new Vector3(40f, -30f, 0f), 1.2f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.6f, 0.75f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.55f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.25f, 0.2f);
            var roster = AssetDatabase.LoadAssetAtPath<CharacterRoster>(ResourcesDir + "/CharacterRoster.asset");
            var podium = new GameObject("Vitrine_Personnages");
            for (int i = 0; i < 4; i++)
            {
                var d = roster ? roster.characters[i] : null;
                var slot = new GameObject("Socle_" + (d ? d.displayName : i.ToString()));
                slot.transform.SetParent(podium.transform);
                slot.transform.position = new Vector3((i - 1.5f) * 2.0f, 1.0f, 0f);       // les quatre caméléons et leurs plaques tiennent dans le cadre 16:9
                if (d)
                {
                    var spot = new GameObject("Projecteur").AddComponent<Light>();
                    spot.transform.SetParent(slot.transform, false);
                    spot.transform.localPosition = new Vector3(0f, 3.2f, -1.6f);
                    spot.transform.LookAt(slot.transform.position + Vector3.up * 0.6f);
                    spot.type = LightType.Spot;
                    spot.color = Color.Lerp(d.color, Color.white, 0.35f);
                    spot.intensity = 2.2f;
                    spot.range = 8f;
                    spot.spotAngle = 42f;
                }
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(disc.GetComponent<Collider>());
                disc.transform.SetParent(slot.transform, false);
                disc.transform.localScale = new Vector3(1.4f, 0.08f, 1.4f);
                disc.GetComponent<Renderer>().sharedMaterial = SaveMaterial($"M_Socle_{i}", d ? Color.Lerp(d.color, Color.black, 0.35f) : Color.gray, 0.5f);
                if (d && d.modelPrefab)
                {
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(d.modelPrefab);
                    model.transform.SetParent(slot.transform, false);
                    model.transform.localPosition = Vector3.up * 0.08f;
                    model.transform.localRotation = Quaternion.Euler(0f, 180f + d.visualYaw, 0f);
                    FitHeight(model.transform, d.visualHeight * 1.3f);
                    foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterial = d.modelMaterial;
                }
                // pas de rotation continue : MenuCharacter anime le caméléon (attente, joie à la sélection)
            }
            new GameObject("Accueil").AddComponent<TitleScreen>();
            EditorSceneManager.SaveScene(scene, AccueilScene);
        }

        public static Camera CreateCamera(Color background)
        {
            var go = new GameObject("Camera", typeof(Camera), typeof(AudioListener));
            go.tag = "MainCamera";
            var cam = go.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            return cam;
        }

        public static Light CreateSun(Vector3 euler, float intensity)
        {
            var go = new GameObject("Soleil", typeof(Light));
            var l = go.GetComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.94f, 0.82f);
            l.intensity = intensity;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.8f;
            go.transform.rotation = Quaternion.Euler(euler);
            return l;
        }

        public static void FitHeight(Transform model, float height)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            if (b.size.y > 0.01f) model.localScale *= height / b.size.y;
        }

        public static Material SaveMaterial(string name, Color color, float smoothness, bool transparent = false)
        {
            string dir = Root + "/Art/Materials";
            EnsureFolder(dir);
            string path = $"{dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            if (transparent) MaterialLibrary.MakeTransparent(m, false);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ build et utilitaires

        [MenuItem("Chaméléo/5. Scènes de la build")]
        public static void ConfigureBuildSettings()
        {
            // L'ancienne map 3 (décor GLB) reste chargeable dans l'éditeur (ses tests), mais n'est plus dans la campagne ni dans l'application.
            EditorBuildSettings.scenes = BuildScenes.Select(p => new EditorBuildSettingsScene(p, true))
                .Append(new EditorBuildSettingsScene(Map3Scene, true)).ToArray();
        }

        /// <summary>Scènes embarquées dans l'application : l'accueil puis les quatre maps de la campagne, dans l'ordre.</summary>
        public static readonly string[] CampaignScenes =
        {
            AccueilScene, Niveau01Builder.ScenePath, Niveau02Builder.ScenePath, Niveau03LumiereBuilder.ScenePath, Niveau04Builder.ScenePath,
        };

        /// <summary>Scènes de l'application : la campagne, puis la salle témoin (hors campagne, ouverte par ?map=salle).</summary>
        public static string[] BuildScenes => System.IO.File.Exists(SalleTemoinBuilder.ScenePath)
            ? CampaignScenes.Append(SalleTemoinBuilder.ScenePath).ToArray() : CampaignScenes;

        /// <summary>Application Mac jouable (dossier donné par CHAMELEO_BUILD_DIR, sinon Builds/Mac).</summary>
        [MenuItem("Chaméléo/6. Construire le jeu (Mac)")]
        public static void BuildMac()
        {
            ConfigureBuildSettings();
            string dir = System.Environment.GetEnvironmentVariable("CHAMELEO_BUILD_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "Builds/Mac";
            Directory.CreateDirectory(dir);
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.enableFrameTimingStats = true;    // temps CPU / GPU par image (journal de performance)
            var options = new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = Path.Combine(dir, "Chameleo.app"),
                target = BuildTarget.StandaloneOSX,
                // cache de build reconstruit seulement sur demande (CHAMELEO_BUILD_PROPRE=1), sinon build incrémental, bien plus rapide
                options = System.Environment.GetEnvironmentVariable("CHAMELEO_BUILD_PROPRE") == "1" ? BuildOptions.CleanBuildCache : BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"CHAMELEO_BUILD {report.summary.result} {report.summary.totalSize / (1024 * 1024)} Mo {report.summary.outputPath}");
        }

        /// <summary>
        /// Version navigateur (WebGL) : les mêmes scènes, jouées au clavier et à la manette (un navigateur ne peut pas héberger le
        /// serveur des téléphones). Compression Gzip avec repli de décompression : se lance depuis n'importe quel serveur local.
        /// </summary>
        [MenuItem("Chaméléo/7. Construire le jeu (WebGL)")]
        public static void BuildWebGL()
        {
            ConfigureBuildSettings();
            string dir = System.Environment.GetEnvironmentVariable("CHAMELEO_BUILD_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "Builds/WebGL";
            Directory.CreateDirectory(dir);
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.memorySize = 512;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;              // noms des fichiers = empreinte du contenu : jamais d'ancien fichier en cache
            PlayerSettings.WebGL.template = "PROJECT:Chameleo";        // plein écran, résolution plafonnée, config.js (relais)
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = BuildScenes, locationPathName = dir, target = BuildTarget.WebGL });
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded) { PublishPhonePage(dir); StampBuildUrls(dir); }
            Debug.Log($"CHAMELEO_BUILD_WEBGL {report.summary.result} {report.summary.totalSize / (1024 * 1024)} Mo {report.summary.outputPath}");
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX);   // le projet reste en Mac
        }

        /// <summary>
        /// Numéro de build ajouté aux adresses des fichiers du jeu (?v=…) : sans lui, un navigateur peut garder l'ancien moteur
        /// (.wasm) en cache près d'une heure et le mélanger aux nouvelles données. Le cache du jeu reste actif entre deux builds.
        /// </summary>
        static void StampBuildUrls(string dir)
        {
            string path = Path.Combine(dir, "index.html");
            if (!File.Exists(path)) return;
            string stamp = System.DateTime.UtcNow.ToString("yyyyMMddHHmm");
            string html = File.ReadAllText(path).Replace(".unityweb\"", $".unityweb?v={stamp}\"").Replace(".loader.js\"", $".loader.js?v={stamp}\"");
            File.WriteAllText(path, html);
        }

        /// <summary>
        /// Page manette publiée avec le jeu (manette/index.html, celle du QR code) et config.js : l'adresse du relais des téléphones,
        /// modifiable sur le serveur sans recompiler (variable d'environnement CHAMELEO_RELAY_URL au moment du build).
        /// </summary>
        static void PublishPhonePage(string dir)
        {
            string html = File.ReadAllText(Path.Combine(Root, "Resources/Chameleo/controller.html"));
            int head = html.IndexOf("<head>", System.StringComparison.Ordinal);
            if (head >= 0) html = html.Insert(head + 6, "\n<script src=\"../config.js\"></script>");
            Directory.CreateDirectory(Path.Combine(dir, "manette"));
            File.WriteAllText(Path.Combine(dir, "manette", "index.html"), html);
            string relay = System.Environment.GetEnvironmentVariable("CHAMELEO_RELAY_URL") ?? "";
            File.WriteAllText(Path.Combine(dir, "config.js"),
                "// Adresse du relais des téléphones (wss://…), modifiable sans recompiler le jeu. Voir relay/README.md.\n" +
                $"window.CHAMELEO_RELAY = \"{relay}\";\n");
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        /// <summary>Rendu d'une caméra dans un PNG (contrôle visuel en mode batch).</summary>
        public static void Capture(Camera cam, string file, int width = 1600, int height = 900)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var previous = cam.targetTexture;
            cam.targetTexture = rt;
            var request = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
            else cam.Render();
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            cam.targetTexture = previous;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}
