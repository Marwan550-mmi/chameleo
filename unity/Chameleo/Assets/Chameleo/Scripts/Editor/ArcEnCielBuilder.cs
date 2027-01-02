using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Cinématique de fusion et caméléon arc-en-ciel (Cale-x) : réglages d'import du modèle Calex.fbx (squelette chameleon_body,
    /// 12 animations), matériaux, puis objets posés dans la scène de la finale.
    /// Utilisable par n'importe quelle map : <see cref="Build"/> renvoie le composant à assigner à <c>RainbowFinale.fusion</c>.
    /// </summary>
    public static class ArcEnCielBuilder
    {
        public const string Dir = ChameleoSetup.Root + "/Art/Characters/ArcEnCiel";
        const string ModelDir = Dir + "/Calex";
        const string Fbx = ModelDir + "/Calex.fbx";
        const string Armature = "chameleon_body";                 // prises du squelette : « chameleon_body|idle »…
        static readonly string[] LoopingClips = { "idle", "walk", "run", "camouflage" };
        // langue : objets à part, ni rattachés à la tête ni animés avec elle (elle resterait en l'air quand la tête bouge) ; cachée
        static readonly string[] HiddenParts = { "tongue_tip", "tongue_tube" };

        /// <summary>Crée la cinématique (inactive tant que la finale ne l'appelle pas) et le caméléon arc-en-ciel caché.</summary>
        public static FusionCinematic Build(Transform parent, Vector3 position)
        {
            var model = PrepareModel();
            var skin = SkinMaterial();
            var go = new GameObject("Cinematique_Fusion");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var cinematic = go.AddComponent<FusionCinematic>();
            cinematic.glowMaterial = Material("M_Fusion_Lueur", "Chameleo/Arc-en-ciel/Lueur");
            cinematic.haloMaterial = Material("M_Fusion_Halo", "Chameleo/Arc-en-ciel/Halo");
            cinematic.veils = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                .Where(r => r.name.Contains("Rayon_Lumiere") && Vector2.Distance(new Vector2(r.bounds.center.x, r.bounds.center.z), new Vector2(position.x, position.z)) < 8f).ToArray();
            if (!model)
            {
                Debug.LogWarning("ARC_EN_CIEL modèle absent : " + Fbx);
                return cinematic;
            }
            var root = new GameObject("Cameleon_Arc_En_Ciel");
            root.transform.SetParent(go.transform, false);
            root.transform.position = position;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            instance.name = "Modele";
            foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                if (HiddenParts.Contains(t.name)) t.gameObject.SetActive(false);
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = skin;
                r.enabled = false;                                       // caché jusqu'à la naissance
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            var anim = instance.GetComponentInChildren<Animation>();
            if (anim) anim.playAutomatically = false;
            var creature = root.AddComponent<RainbowChameleon>();
            creature.skinMaterial = skin;
            creature.model = instance.transform;
            creature.height = 2.6f;                                // les quatre réunis : nettement plus grand que chacun (1,3 à 2 m)
            cinematic.creature = creature;
            Debug.Log($"ARC_EN_CIEL cinématique prête : clips={(anim ? anim.GetClipCount() : 0)}");
            return cinematic;
        }

        /// <summary>
        /// Met la cinématique dans la finale de la dernière map et la retire de toutes les autres, sans reconstruire les scènes
        /// (menu et ligne de commande : -executeMethod Chameleo.EditorTools.ArcEnCielBuilder.InstallInLastLevel).
        /// </summary>
        [MenuItem("Chaméléo/Fusion dans la dernière map")]
        public static void InstallInLastLevel()
        {
            for (int i = 0; i < MapCatalog.Maps.Length; i++)
            {
                if (MapCatalog.Maps[i].scene == MapCatalog.Archipel.scene) continue;      // l'archipel construit la sienne (ArchipelBuilder)
                bool last = MapCatalog.Maps[i].scene == "Niveau04_Canopee";
                var scene = EditorSceneManager.OpenScene($"{ChameleoSetup.Root}/Scenes/{MapCatalog.Maps[i].scene}.unity");
                var old = Object.FindObjectsByType<FusionCinematic>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (!last && old.Length == 0) continue;
                var finale = Object.FindObjectsByType<Level02.RainbowFinale>(FindObjectsInactive.Include, FindObjectsSortMode.None).First();
                foreach (var f in old) Object.DestroyImmediate(f.gameObject);
                finale.fusion = last ? Build(finale.transform, finale.source.position) : null;
                EditorUtility.SetDirty(finale);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"ARC_EN_CIEL {scene.name} : fusion {(last ? "installée" : "retirée")}");
            }
        }

        /// <summary>Diagnostic : échelles et dimensions du modèle importé (journal ARC_EN_CIEL_MESURE).</summary>
        public static void Diagnose()
        {
            var model = PrepareModel();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            Debug.Log($"ARC_EN_CIEL_MESURE racine échelle={go.transform.localScale} enfants={go.transform.childCount}");
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                if (t.parent == go.transform || t.name.ToLowerInvariant().Contains("root") || t.name.ToLowerInvariant() == "head")
                    Debug.Log($"ARC_EN_CIEL_MESURE noeud {t.name} parent={t.parent?.name} pos={t.position} échelle={t.localScale} globale={t.lossyScale}");
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = new Mesh();
                smr.BakeMesh(mesh, true);
                var b1 = mesh.bounds;
                smr.BakeMesh(mesh, false);
                Debug.Log($"ARC_EN_CIEL_MESURE smr {smr.name} os={smr.bones.Length} racineOs={smr.rootBone?.name} globale={smr.transform.lossyScale} " +
                          $"maillage={smr.sharedMesh.bounds.size} local={smr.localBounds.size} cuit(échelle)={b1.size} cuit={mesh.bounds.size} sommets={mesh.vertexCount} lisible={smr.sharedMesh.isReadable}");
                Object.DestroyImmediate(mesh);
            }
            Object.DestroyImmediate(go);
            Debug.Log("ARC_EN_CIEL_MESURE fin");
        }

        /// <summary>
        /// Import « legacy » (comme les quatre caméléons), sans matériaux importés, clips aux noms courts. Le FBX contient chaque
        /// animation trois fois (squelette, bout et tube de la langue) : seules les prises du squelette deviennent des clips.
        /// </summary>
        static GameObject PrepareModel()
        {
            if (!File.Exists(Fbx)) return null;
            var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            bool changed = mi.animationType != ModelImporterAnimationType.Legacy || mi.materialImportMode != ModelImporterMaterialImportMode.None
                           || mi.importCameras || mi.importLights || mi.importBlendShapes;
            if (changed)
            {
                mi.animationType = ModelImporterAnimationType.Legacy;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importCameras = false;
                mi.importLights = false;
                mi.importBlendShapes = false;
                mi.importAnimation = true;
                mi.SaveAndReimport();
            }
            var takes = mi.importedTakeInfos?.Where(t => !t.name.Contains("|") || t.name.StartsWith(Armature + "|")).ToArray();
            if (takes != null && takes.Length > 0)
            {
                var clips = takes.Select(t =>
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
                var current = mi.clipAnimations;
                bool same = current != null && current.Length == clips.Length
                            && current.Zip(clips, (a, b) => a.name == b.name && a.takeName == b.takeName && a.loopTime == b.loopTime).All(x => x);
                if (!same)
                {
                    mi.clipAnimations = clips;
                    mi.SaveAndReimport();
                }
                Debug.Log("ARC_EN_CIEL clips " + string.Join(", ", clips.Select(c => c.name)));
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        }

        static Material SkinMaterial()
        {
            var mat = Material("M_ArcEnCiel_Peau", "Chameleo/Arc-en-ciel/Peau");
            // la peau affiche sa propre texture (couleurs peintes du modèle) ; rugosité et métal de la carte metal_rough (glTF)
            var baseTex = Texture(ModelDir + "/Calex_chameleon_basecolor.png", true);
            var metalRough = Texture(ModelDir + "/Calex_chameleon_metal_rough.png", false);
            if (baseTex) mat.SetTexture("_BaseMap", baseTex);
            if (metalRough) mat.SetTexture("_MetalRoughMap", metalRough);
            mat.SetTexture("_BumpMap", null);
            mat.SetFloat("_Vivid", 1f);            // texture du modèle telle quelle (monter vers 1,5 si la lumière dorée la pâlit)
            mat.SetFloat("_GlowIntensity", 1f);     // naissance : silhouette de lumière aux couleurs de la peau
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Matériau enregistré (mis à jour sur place : son identifiant ne change pas d'une construction à l'autre).</summary>
        static Material Material(string name, string shaderName)
        {
            string path = $"{Dir}/{name}.mat";
            var shader = Shader.Find(shaderName);
            if (!shader) Debug.LogError("ARC_EN_CIEL shader introuvable : " + shaderName);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader) mat.shader = shader;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Texture de couleur (sRGB) ou de données (linéaire : rugosité, métal), 1024 px, sans alpha.</summary>
        static Texture2D Texture(string path, bool color)
        {
            if (!File.Exists(path)) return null;
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return null;
            if (ti.textureType != TextureImporterType.Default || ti.maxTextureSize != 1024 || ti.sRGBTexture != color
                || ti.alphaSource != TextureImporterAlphaSource.None)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = color;
                ti.maxTextureSize = 1024;
                ti.alphaSource = TextureImporterAlphaSource.None;
                ti.alphaIsTransparency = false;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
