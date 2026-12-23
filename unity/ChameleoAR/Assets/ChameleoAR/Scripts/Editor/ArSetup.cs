using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARCore;
using UnityEditor.XR.ARSubsystems;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

namespace Chameleo.AR.EditorTools
{
    /// <summary>Tout le projet se reconstruit d'ici : réglages Android et iOS, matériaux, repère AR, scène, application.</summary>
    public static class ArSetup
    {
        const string Root = "Assets/ChameleoAR/", ScenePath = Root + "Scenes/ChameleoAR.unity";
        public const float MarkerSize = 0.2f;                 // m : la taille imprimée par /repere, à changer des deux côtés

        [MenuItem("Chameleo AR/1. Configurer le projet")]
        public static void Configure()
        {
            Pipeline();
            Assets();
            Player();
            Xr(BuildTargetGroup.Android, "UnityEngine.XR.ARCore.ARCoreLoader");
            Xr(BuildTargetGroup.iOS, "UnityEngine.XR.ARKit.ARKitLoader");
            var arcore = ARCoreSettings.GetOrCreateSettings();
            arcore.requirement = ARCoreSettings.Requirement.Required;
            arcore.depth = ARCoreSettings.Requirement.Optional;            // sans carte de profondeur, les murs relevés cachent quand même
            if (!AssetDatabase.Contains(arcore)) AssetDatabase.CreateAsset(arcore, Root + "Settings/ARCoreSettings.asset");
            ARCoreSettings.currentSettings = arcore;
            EditorUtility.SetDirty(arcore);
            Scene();
            AssetDatabase.SaveAssets();
            Debug.Log("CHAMELEO_AR projet configuré");
        }

        static void Pipeline()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Root + "Settings/Mobile_Renderer.asset");
            foreach (var f in renderer.rendererFeatures.Where(f => f is not ARBackgroundRendererFeature).ToArray()) { renderer.rendererFeatures.Remove(f); Object.DestroyImmediate(f, true); }
            if (!renderer.rendererFeatures.Any(f => f is ARBackgroundRendererFeature))
            {
                var f = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
                f.name = "AR Background";
                AssetDatabase.AddObjectToAsset(f, renderer);
                renderer.rendererFeatures.Add(f);
            }
            var so = new SerializedObject(renderer);
            var map = so.FindProperty("m_RendererFeatureMap");
            map.arraySize = renderer.rendererFeatures.Count;
            for (int i = 0; i < map.arraySize; i++) { AssetDatabase.TryGetGUIDAndLocalFileIdentifier(renderer.rendererFeatures[i], out _, out long id); map.GetArrayElementAtIndex(i).longValue = id; }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Root + "Settings/Mobile_RPAsset.asset");
            rp.shadowDistance = 9f;
            rp.renderScale = 1f;
            rp.msaaSampleCount = 4;
            rp.supportsHDR = false;
            var s = new SerializedObject(rp);
            s.FindProperty("m_MainLightShadowsSupported").boolValue = true;
            s.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            s.FindProperty("m_SoftShadowsSupported").boolValue = true;
            s.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            s.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rp);
            GraphicsSettings.defaultRenderPipeline = rp;
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = rp; }
        }

        static T Make<T>(string path, System.Func<T> create) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a) return a;
            a = create();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static void Assets()
        {
            string res = Root + "Resources/ChameleoAR/";
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "Resources/ChameleoAR" }))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g));
                if (ti.textureType == TextureImporterType.Sprite) continue;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.SaveAndReimport();
            }
            var marker = (TextureImporter)AssetImporter.GetAtPath(Root + "Marker/repere.png");
            if (!marker.isReadable || marker.npotScale != TextureImporterNPOTScale.None) { marker.isReadable = true; marker.mipmapEnabled = false; marker.npotScale = TextureImporterNPOTScale.None; marker.SaveAndReimport(); }

            var a = Make(res + "ARAssets.asset", ScriptableObject.CreateInstance<ARAssets>);
            for (int i = 0; i < 4; i++)
            {
                a.models[i] = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}Art/Characters/{Cast.Keys[i]}.fbx");
                a.skins[i] = AssetDatabase.LoadAssetAtPath<Material>($"{Root}Art/Characters/M_{Cast.Keys[i]}.mat");
                if (!a.models[i] || !a.skins[i]) throw new System.Exception("Personnage absent : " + Cast.Keys[i]);
            }
            Material Mat(string name, string shader) => Make(Root + "Settings/M_" + name + ".mat", () => new Material(Shader.Find(shader)));
            a.lit = Mat("Lit", "Universal Render Pipeline/Lit");
            a.glow = Mat("Glow", "ChameleoAR/Glow");
            a.occluder = Mat("Occluder", "ChameleoAR/Occluder");
            a.shadow = Mat("Shadow", "ChameleoAR/ShadowCatcher");
            a.silhouette = a.glow;
            var lib = Make(Root + "Marker/Reperes.asset", ScriptableObject.CreateInstance<XRReferenceImageLibrary>);
            if (lib.count == 0) lib.Add();
            lib.SetName(0, "chameleo");
            lib.SetTexture(0, AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Marker/repere.png"), true);
            lib.SetSpecifySize(0, true);
            lib.SetSize(0, new Vector2(MarkerSize, MarkerSize));
            EditorUtility.SetDirty(lib);
            a.markers = lib;
            EditorUtility.SetDirty(a);
        }

        static void Player()
        {
            PlayerSettings.companyName = "Chameleo";
            PlayerSettings.productName = "Chaméléo AR";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.chameleo.ar");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.chameleo.ar");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)Mathf.Max(29, (int)PlayerSettings.Android.minSdkVersion);
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            PlayerSettings.iOS.cameraUsageDescription = "La caméra affiche ta pièce : c'est l'arène. Aucune image n'est enregistrée ni envoyée.";
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            ps.FindProperty("activeInputHandler").intValue = 1;                     // nouveau système d'entrées
            var net = ps.FindProperty("iOSLocalNetworkUsageDescription") ?? ps.FindProperty("localNetworkUsageDescription");
            if (net != null) net.stringValue = "Pour trouver la partie sur ton Wi-Fi.";
            ps.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Xr(BuildTargetGroup group, string loader)
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget per))
            {
                per = Make(Root + "Settings/XRGeneralSettings.asset", ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>);
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, per, true);
            }
            if (!per.HasSettingsForBuildTarget(group)) per.CreateDefaultSettingsForBuildTarget(group);
            if (!per.HasManagerSettingsForBuildTarget(group)) per.CreateDefaultManagerSettingsForBuildTarget(group);
            var m = per.ManagerSettingsForBuildTarget(group);
            if (m.activeLoaders.Count == 0 && !XRPackageMetadataStore.AssignLoader(m, loader, group)) throw new System.Exception("Chargeur XR refusé : " + loader);
            EditorUtility.SetDirty(m);
            EditorUtility.SetDirty(per);
        }

        static void Scene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Chameleo AR").AddComponent<ChameleoARApp>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        [MenuItem("Chameleo AR/2. Construire l'APK Android")]
        public static void BuildAndroid()
        {
            Directory.CreateDirectory("Builds");
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, locationPathName = "Builds/ChameleoAR.apk" });
            Debug.Log($"CHAMELEO_AR construction : {r.summary.result}, {r.summary.totalErrors} erreur(s), {r.summary.totalSize / 1048576} Mo");
            bool ok = r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
            if (ok && !HasMarker("Builds/ChameleoAR.apk")) { ok = false; Debug.LogError("CHAMELEO_AR : la base du repère manque dans l'APK, aucun téléphone ne pourrait s'aligner"); }
            else if (ok) Debug.Log("CHAMELEO_AR : base du repère présente dans l'APK");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>La bibliothèque d'images embarque sa base ARCore (environ 11 Ko) ; vide, elle ne pèse que quelques centaines d'octets.</summary>
        static bool HasMarker(string apk)
        {
            using var zip = System.IO.Compression.ZipFile.OpenRead(apk);
            foreach (var e in zip.Entries)
            {
                if (!e.FullName.StartsWith("assets/bin/Data/") || e.Length < 5000 || e.Length > 200000) continue;
                using var m = new MemoryStream();
                using (var f = e.Open()) f.CopyTo(m);
                string t = System.Text.Encoding.ASCII.GetString(m.ToArray());
                if (t.Contains("com.unity.xr.arcore") && t.Contains("Reperes")) return true;
            }
            return false;
        }

        /// <summary>Configure puis construit, en une seule ouverture de Unity.</summary>
        public static void ConfigureAndBuild() { Configure(); BuildAndroid(); }
    }
}
