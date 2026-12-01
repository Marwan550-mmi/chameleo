using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore.LowLevel;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Ressources de l'interface, générées une fois dans l'éditeur :
    /// polices TextMeshPro statiques (Fredoka, Nunito, icônes Phosphor) et leurs styles (ombre, contour),
    /// portraits 3D des quatre caméléons, réglage des vignettes des mondes.
    /// Lancement : -executeMethod Chameleo.EditorTools.UIAssetsBuilder.ImportTmpEssentials puis .BuildAll
    /// </summary>
    public static class UIAssetsBuilder
    {
        const string FontsDir = "Assets/Chameleo/Fonts";
        const string OutDir = "Assets/Chameleo/Resources/Chameleo/Polices";
        const string PortraitDir = "Assets/Chameleo/Resources/Chameleo/Portraits";
        const string WorldsDir = "Assets/Chameleo/Resources/Chameleo/Mondes";
        const string PhoneDir = "Tools/manette";
        const int SamplingSize = 80, Padding = 8;      // rapport 10 % identique pour toutes les polices

        /// <summary>Ressources essentielles de TextMeshPro (shaders, réglages), sans fenêtre interactive.</summary>
        public static void ImportTmpEssentials()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) { Debug.Log("CHAMELEO_UI TMP déjà présent"); return; }
            TMP_PackageResourceImporter.ImportResources(true, false, false);
            AssetDatabase.Refresh();
            Debug.Log("CHAMELEO_UI TMP importé : " + AssetDatabase.IsValidFolder("Assets/TextMesh Pro"));
        }

        public static void BuildAll()
        {
            BuildFonts();
            ConfigureImages();
            RenderPortraits();
            AssetDatabase.SaveAssets();
            Debug.Log("CHAMELEO_UI ressources prêtes");
        }

        // ------------------------------------------------------------------ polices

        public static void BuildFonts()
        {
            Directory.CreateDirectory(OutDir);
            var display = MakeFont("Fredoka-SemiBold.ttf", "Fredoka SDF", LatinCharacters(), 2048);
            var body = MakeFont("Nunito-Bold.ttf", "Nunito SDF", LatinCharacters(), 2048);
            MakeFont("ChameleoIcones.ttf", "Icones SDF", IconCharacters(), 1024);
            foreach (var fa in new[] { display, body })
            {
                MakePreset(fa, "Ombre", m =>
                {
                    m.EnableKeyword("UNDERLAY_ON");
                    m.SetColor("_UnderlayColor", new Color(0.02f, 0.08f, 0.07f, 0.55f));
                    m.SetFloat("_UnderlayOffsetX", 0.35f);
                    m.SetFloat("_UnderlayOffsetY", -0.75f);
                    m.SetFloat("_UnderlayDilate", 0.15f);
                    m.SetFloat("_UnderlaySoftness", 0.45f);
                });
                MakePreset(fa, "Contour", m =>
                {
                    m.EnableKeyword("OUTLINE_ON");
                    m.SetFloat("_FaceDilate", 0.18f);
                    m.SetFloat("_OutlineWidth", 0.28f);
                    m.SetColor("_OutlineColor", new Color(0.07f, 0.2f, 0.18f, 1f));
                    m.EnableKeyword("UNDERLAY_ON");
                    m.SetColor("_UnderlayColor", new Color(0.02f, 0.08f, 0.07f, 0.5f));
                    m.SetFloat("_UnderlayOffsetY", -0.9f);
                    m.SetFloat("_UnderlayDilate", 0.35f);
                    m.SetFloat("_UnderlaySoftness", 0.35f);
                });
            }
        }

        static string LatinCharacters()
        {
            var sb = new StringBuilder();
            for (int c = 0x20; c < 0x7F; c++) sb.Append((char)c);
            for (int c = 0xA0; c < 0x100; c++) sb.Append((char)c);
            foreach (int c in new[] { 0x152, 0x153, 0x178, 0x2013, 0x2014, 0x2018, 0x2019, 0x201A, 0x201C, 0x201D, 0x201E, 0x2022, 0x2026, 0x2039, 0x203A, 0x20AC, 0x2009, 0x202F })
                sb.Append((char)c);
            return sb.ToString();
        }

        static string IconCharacters()
        {
            var sb = new StringBuilder();
            foreach (var f in typeof(UIIcon).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                if (f.FieldType == typeof(string)) sb.Append((string)f.GetValue(null));
            return sb.ToString();
        }

        static TMP_FontAsset MakeFont(string ttf, string assetName, string characters, int atlas)
        {
            string path = $"{OutDir}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing) { Debug.Log($"CHAMELEO_UI police déjà créée : {assetName}"); return existing; }
            var font = AssetDatabase.LoadAssetAtPath<Font>($"{FontsDir}/{ttf}");
            if (!font) { Debug.LogError($"CHAMELEO_UI police introuvable : {ttf}"); return null; }
            var fa = TMP_FontAsset.CreateFontAsset(font, SamplingSize, Padding, GlyphRenderMode.SDFAA, atlas, atlas, AtlasPopulationMode.Dynamic, false);
            fa.name = assetName;
            AssetDatabase.CreateAsset(fa, path);
            fa.TryAddCharacters(characters, out string missing);
            fa.atlasTexture.name = assetName + " Atlas";
            fa.material.name = assetName + " Material";
            AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            fa.atlasPopulationMode = AtlasPopulationMode.Static;    // tout est précalculé : aucun calcul de glyphe pendant le jeu
            EditorUtility.SetDirty(fa.atlasTexture);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            Debug.Log($"CHAMELEO_UI police {assetName} : {fa.characterTable.Count} caractères, manquants « {missing} »");
            return fa;
        }

        static void MakePreset(TMP_FontAsset fa, string suffix, System.Action<Material> setup)
        {
            if (!fa) return;
            string path = $"{OutDir}/{fa.name} {suffix}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path)) return;
            var m = new Material(fa.material) { name = $"{fa.name} {suffix}" };
            setup(m);
            AssetDatabase.CreateAsset(m, path);
        }

        // ------------------------------------------------------------------ images

        public static void ConfigureImages()
        {
            foreach (var dir in new[] { PortraitDir, WorldsDir })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var file in Directory.GetFiles(dir))
                {
                    if (file.EndsWith(".meta")) continue;
                    if (!(AssetImporter.GetAtPath(file) is TextureImporter ti)) continue;
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.mipmapEnabled = false;
                    ti.alphaIsTransparency = true;
                    ti.maxTextureSize = 1024;
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;
                    ti.SaveAndReimport();
                }
            }
        }

        /// <summary>Portrait de chaque caméléon (pose joyeuse, éclairage à sa couleur), pour le HUD, le salon, la victoire et le téléphone.</summary>
        public static void RenderPortraits()
        {
            Directory.CreateDirectory(PortraitDir);
            Directory.CreateDirectory(PhoneDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.58f, 0.6f, 0.62f);
            Light(new Vector3(32f, 205f, 0f), new Color(1f, 0.96f, 0.9f), 1.35f);
            Light(new Vector3(8f, 130f, 0f), new Color(0.75f, 0.85f, 1f), 0.45f);
            var rim = Light(new Vector3(18f, 15f, 0f), Color.white, 1.6f);

            var camGo = new GameObject("Camera_Portrait");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.fieldOfView = 22f;
            cam.nearClipPlane = 0.05f;

            foreach (var def in CharacterRoster.Load().characters)
            {
                if (!def || !def.modelPrefab) continue;
                var go = Object.Instantiate(def.modelPrefab);
                if (def.modelMaterial) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = def.modelMaterial;
                go.transform.rotation = Quaternion.Euler(0f, def.visualYaw, 0f) * go.transform.rotation;
                var anim = go.GetComponentInChildren<Animation>();
                var clip = anim ? (anim.GetClip("Happy") ?? anim.GetClip("Idle")) : null;
                if (clip) clip.SampleAnimation(anim.gameObject, clip.length * 0.3f);
                var b = Bounds(go);
                go.transform.localScale *= def.visualHeight / Mathf.Max(0.01f, b.size.y);
                b = Bounds(go);

                rim.color = Color.Lerp(def.color, Color.white, 0.25f);
                cam.backgroundColor = Color.Lerp(def.color, new Color(0.04f, 0.15f, 0.14f), 0.5f);
                var focus = new Vector3(b.center.x, b.min.y + b.size.y * 0.66f, b.center.z);
                float dist = b.size.y * 0.62f / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
                cam.transform.position = focus + Quaternion.Euler(-8f, 24f, 0f) * Vector3.forward * dist;
                cam.transform.LookAt(focus);

                ChameleoSetup.Capture(cam, $"{PortraitDir}/{def.PhoneKey}.png", 384, 384);
                ChameleoSetup.Capture(cam, $"{PhoneDir}/portrait_{def.PhoneKey}.png", 192, 192);
                Object.DestroyImmediate(go);
            }
            AssetDatabase.Refresh();
            ConfigureImages();
        }

        static Light Light(Vector3 euler, Color color, float intensity)
        {
            var l = new GameObject("Lumiere").AddComponent<Light>();
            l.type = LightType.Directional;
            l.transform.rotation = Quaternion.Euler(euler);
            l.color = color;
            l.intensity = intensity;
            return l;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.one);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
