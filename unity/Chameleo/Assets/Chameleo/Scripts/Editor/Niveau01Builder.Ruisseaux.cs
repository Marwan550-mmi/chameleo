using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Petits ruisseaux colorés de la map 1 (blender/scripts/refonte/n1_ruisseaux.py, sur la copie niveau_01_vivante.blend) :
    /// un par couleur de la famille, chacun né d'une source (vasque, pierres moussues, cristaux de sa couleur), qui serpente entre
    /// galets, fougères et fleurs puis tombe en cascade jusqu'à la rivière du canyon. Décor seul : aucune collision, le NavMesh et les
    /// épreuves ne changent pas. L'eau utilise « Chameleo/Ruisseau » (courant lumineux qui descend, éclats, berges plus sombres).
    /// </summary>
    public static partial class Niveau01Builder
    {
        const string StreamsFbx = "niveau_01_ruisseaux";
        const string StreamShader = "Chameleo/Ruisseau";
        // orange plus rouge que celui de Caléo (#FF8A2A jusqu'au 22/12) : les reflets blancs de l'eau le tiraient vers le doré des
        // accroches de la langue (vu dans Chrome) ; ainsi il se lit orange
        const float OrangeAlpha = 0.9f, OrangeFallAlpha = 0.92f;
        static readonly (string name, string hex)[] StreamColors =
        {
            ("Bleu", "#3E8BFF"), ("Orange", "#FF6418"), ("Vert", "#45D45A"), ("Violet", "#A766FF"),
        };

        static GameObject PlaceStreams()
        {
            string path = $"{ArtDir}/{StreamsFbx}.fbx";
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(path))
            {
                Debug.LogWarning($"NIVEAU01_RUISSEAUX absent : {path} (lancer blender/scripts/refonte/n1_ruisseaux.py)");
                return null;
            }
            PrepareStreamImporter(path);
            var go = PlaceAt(path);
            go.name = "Ruisseaux_Colores";
            go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);           // comme le décor : Blender +X → Unity +Z
            int water = TuneStreamMaterials(go);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                bool isWater = r.sharedMaterials.Any(m => m && m.shader && m.shader.name == StreamShader);
                r.shadowCastingMode = isWater ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.receiveShadows = !isWater;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
            }
            Debug.Log($"NIVEAU01_RUISSEAUX {go.transform.childCount} objets, {water} matériaux d'eau");
            return go;
        }

        /// <summary>Pas de lumières, caméras ni animations ; matériaux extraits (ou remappés s'ils existent déjà).</summary>
        static void PrepareStreamImporter(string path)
        {
            string matDir = ArtDir + "/Materials";
            ChameleoSetup.EnsureFolder(matDir);
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            bool dirty = mi.importLights || mi.importCameras || mi.importAnimation || mi.isReadable;
            mi.importLights = false;
            mi.importCameras = false;
            mi.importAnimation = false;
            mi.isReadable = false;
            if (dirty) mi.SaveAndReimport();
            bool changed = false;
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToArray())
            {
                string target = $"{matDir}/{m.name}.mat";
                if (System.IO.File.Exists(target)) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(m), AssetDatabase.LoadAssetAtPath<Material>(target));
                else AssetDatabase.ExtractAsset(m, target);
                changed = true;
            }
            if (changed) mi.SaveAndReimport();
        }

        static int TuneStreamMaterials(GameObject root)
        {
            var shader = Shader.Find(StreamShader);
            int water = 0;
            var all = root.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m).Distinct();
            foreach (var m in all)
            {
                string n = m.name;
                if (shader && (n.StartsWith("M1_Ruisseau_") || n.StartsWith("M1_Cascade_")))
                {
                    bool fall = n.StartsWith("M1_Cascade_");
                    Color c = StreamColor(n.Substring(n.LastIndexOf('_') + 1));
                    m.shader = shader;
                    // eau profonde et transparente (le lit de terre mouillée se devine dessous) : un ruisseau, pas un chemin peint
                    m.SetColor("_Color", Saturate(c, 1.25f) * (fall ? 1.15f : 0.8f));
                    m.SetColor("_DeepColor", Saturate(c, 1.4f) * (fall ? 0.16f : 0.1f));
                    m.SetFloat("_Glow", fall ? 1.15f : 0.9f);
                    // l'orange, transparent sur l'herbe verte, se mélangeait en doré (vu dans Chrome le 22/12) : il est plus opaque
                    bool orange = n.EndsWith("_Orange");
                    m.SetFloat("_Alpha", fall ? (orange ? OrangeFallAlpha : 0.82f) : (orange ? OrangeAlpha : 0.7f));
                    m.SetFloat("_Speed", fall ? 2.4f : 0.6f);
                    m.SetFloat("_Streaks", fall ? 7f : 5f);
                    m.SetFloat("_StreakLength", fall ? 0.9f : 0.55f);
                    m.SetFloat("_Sparkle", fall ? 0.4f : 0.8f);
                    m.SetFloat("_Foam", fall ? 0.45f : 0.08f);
                    m.SetFloat("_Shore", fall ? 0.15f : 0.75f);
                    water++;
                }
                else if (shader && n == "M1_Ecume_Ruisseau")
                {
                    m.shader = shader;
                    m.SetColor("_Color", new Color(0.95f, 0.98f, 1f));
                    m.SetColor("_DeepColor", new Color(0.7f, 0.82f, 0.92f));
                    m.SetFloat("_Glow", 0.95f);
                    m.SetFloat("_Alpha", 0.55f);
                    m.SetFloat("_Speed", 0.35f);
                    m.SetFloat("_Streaks", 9f);
                    m.SetFloat("_StreakLength", 0.3f);
                    m.SetFloat("_Sparkle", 0.8f);
                    m.SetFloat("_Foam", 0.6f);
                    m.SetFloat("_Shore", 0f);
                    water++;
                }
                else if (n.StartsWith("M1_Cristal_"))
                    Glow(m, StreamColor(n.Substring(n.LastIndexOf('_') + 1)), 2.4f, 0.85f);
                else if (n == "M_Champignon_Lumineux")
                    Glow(m, new Color(0.5f, 0.92f, 1f), 1.6f, 0.5f);
                else if (n == "M1_Berge_Ruisseau" && m.HasProperty("_Smoothness"))
                    m.SetFloat("_Smoothness", 0.55f);                      // terre mouillée
                EditorUtility.SetDirty(m);
            }
            return water;
        }

        static void Glow(Material m, Color c, float intensity, float smooth)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        /// <summary>Couleur plus saturée (même teinte, même luminosité maximale) : l'étalonnage de la forêt pâlit les tons d'eau.</summary>
        static Color Saturate(Color c, float amount)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return Color.HSVToRGB(h, Mathf.Clamp01(s * amount), v);
        }

        static Color StreamColor(string name)
        {
            foreach (var (n, hex) in StreamColors)
                if (n == name && ColorUtility.TryParseHtmlString(hex, out var c)) return c;
            return Color.white;
        }
    }
}
