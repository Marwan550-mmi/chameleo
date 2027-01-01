using System.Linq;
using UnityEditor;
using UnityEngine;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Finition de la map 3 (audit de décembre 2026) : braise qui coule, eau (voir Eau), sols moins contrastés.
    /// Les formes viennent de blender/scripts/refonte/n3_finition.py ; ici, seulement les matières et leur mouvement.
    /// </summary>
    public static partial class Niveau03LumiereBuilder
    {
        const string EmberTexture = ArtDir + "/Textures/T_Braise.png", FallTexture = ChameleoSetup.Root + "/Art/Niveau02/Textures/T_Nappe_Flux.png";
        const float ClearFloorShare = 0.35f;                               // part de la teinte claire gardée : au-delà, de grands éclats se dessinent

        static void Finish(GameObject env)
        {
            Tune("M_Flaque_Bord", new Color(0.1f, 0.13f, 0.22f), 0f, 0.55f);
            Moss();
            Walls();
            foreach (var floor in mats.Where(m => m.Value && m.Key.StartsWith("M_Sol_Grotte_Z") && m.Key.EndsWith("_Clair")).ToList())
            {
                if (!mats.TryGetValue(floor.Key.Replace("_Clair", ""), out var dark) || !dark) continue;
                // valeur absolue, pas celle du matériau déjà adouci : la teinte ne dérive pas d'une construction à l'autre
                floor.Value.SetColor("_BaseColor", Color.Lerp(dark.GetColor("_BaseColor"), LightFloor(floor.Key), ClearFloorShare));
                EditorUtility.SetDirty(floor.Value);
            }
            var ember = Tune("M_Lumi_Fleuve", new Color(0.12f, 0.03f, 0.02f), 0f, 0.2f);
            Glowing(ember, EmberTexture, 0.55f);
            Flow("Courant_Braise", env, ember, new Vector2(0.012f, 0.004f), "AVN_Fleuve_Braise");
            Eau(env);
        }

        /// <summary>
        /// Galerie de la Lucioche : mousse émeraude au lieu du brun terne d'origine. Le fichier Blender garde encore l'ancienne teinte :
        /// sans ce passage, une reconstruction la ramènerait.
        /// </summary>
        static void Moss()
        {
            Color moss = Hex("#3A7446"), before = Hex("#34365E"), after = Hex("#4C3436");
            Paint("M_Sol_Grotte_Z5", moss);
            Paint("M_Sol_Grotte_Voie_Z5", Hex("#A9C795"));
            Paint("M_Dalle_Voie_Z5", Hex("#A9C795"));
            Paint("M_Roche_Z5", Hex("#33473F"));
            for (int i = 1; i <= 6; i++)
            {
                Paint("M_Sol_Grotte_Fondu_Z4_" + i, Color.Lerp(before, moss, i / 7f));
                Paint("M_Sol_Grotte_Fondu_Z5_" + i, Color.Lerp(moss, after, i / 7f));
            }
        }

        /// <summary>
        /// Parois : toutes tiraient vers le même bleu nuit, sans relief. Chaque salle garde sa teinte, plus claire et plus franche, un cran sous
        /// celle de son sol pour que le chemin reste ce qu'on voit d'abord. Valeurs fixes : relancer ne fait pas dériver la couleur.
        /// </summary>
        internal static void Walls()
        {
            var tints = new[] { "#4A5880", "#604268", "#2E5C66", "#383C74", "#3A6152", "#63393F", "#565A86" };
            for (int i = 0; i < tints.Length; i++)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{ArtDir}/Materials/M_Roche_Z{i + 1}.mat");
                if (!m) continue;
                m.SetColor("_BaseColor", Hex(tints[i]));
                EditorUtility.SetDirty(m);
            }
        }

        static void Paint(string name, Color color)
        {
            if (!mats.TryGetValue(name, out var m) || !m) return;
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
        }

        static Color Hex(string html) => ColorUtility.TryParseHtmlString(html, out var c) ? c : Color.magenta;

        /// <summary>Teintes claires des sols par galerie (n3_aventure.py, colonne « sol clair »).</summary>
        static Color LightFloor(string material)
        {
            var tones = new[] { "#5A6E92", "#6F5472", "#3B7073", "#40436F", "#4A8456", "#5E4041", "#6A6E8E" };
            int gallery = material["M_Sol_Grotte_Z".Length] - '1';
            return gallery >= 0 && gallery < tones.Length && ColorUtility.TryParseHtmlString(tones[gallery], out var c) ? c : Color.gray;
        }

        static Texture2D Load(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!texture) Debug.LogError("NIVEAU03L_FINITION texture absente : " + path);
            return texture;
        }

        static Material Tune(string name, Color color, float glow, float smoothness)
        {
            if (!mats.TryGetValue(name, out var m) || !m) { Debug.LogError("NIVEAU03L_FINITION matériau absent : " + name); return null; }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // sinon une émission noire au départ reste coupée
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(color.r, color.g, color.b) * glow);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>La texture éclaire elle-même (braise) : elle garde ses couleurs dans la grotte sombre.</summary>
        static void Glowing(Material m, string path, float strength)
        {
            if (!m) return;
            var texture = Load(path);
            m.SetTexture("_BaseMap", texture);
            m.SetTexture("_EmissionMap", texture);
            m.SetColor("_EmissionColor", Color.white * strength);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.EnableKeyword("_EMISSION");
        }

        static void Flow(string name, GameObject env, Material material, Vector2 speed, params string[] prefixes)
        {
            var moving = env.GetComponentsInChildren<MeshRenderer>(true).Where(r => prefixes.Any(r.name.StartsWith) && r.sharedMaterials.Contains(material)).ToArray();
            if (!material || moving.Length == 0) { Debug.LogError("NIVEAU03L_FINITION rien à faire couler : " + name); return; }
            foreach (var r in moving) GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
            var scroll = new GameObject(name).AddComponent<UVScroller>();
            scroll.transform.SetParent(level);
            scroll.material = material;
            scroll.own = moving;
            scroll.speed = speed;
        }
    }
}
