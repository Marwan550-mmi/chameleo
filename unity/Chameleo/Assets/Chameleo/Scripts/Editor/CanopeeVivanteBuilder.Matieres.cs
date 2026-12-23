using System.Collections.Generic;
using System.Linq;
using Chameleo.Canopee;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>Map 4 : matières peintes (couleurs par sommet), eau, peau de Venon, ambiance de chaque lieu et vues de contrôle.</summary>
    public static partial class CanopeeVivanteBuilder
    {
        const string VenonFbx = ArtDir + "/venon.fbx", Textures = ChameleoSetup.Root + "/Art/Refonte/Textures/T_";
        static Material venomSkin, venomGlow;

        static Texture2D Tex(string path, bool normal)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti && normal != (ti.textureType == TextureImporterType.NormalMap))
            {
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Enregistre (ou remet à jour sur place, sans changer son identifiant) un matériau de la map.</summary>
        static Material Asset(string name, Material wanted)
        {
            string path = $"{GenDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            wanted.name = name;
            if (!m) { AssetDatabase.CreateAsset(wanted, path); return wanted; }
            m.shader = wanted.shader;
            m.CopyPropertiesFromMaterial(wanted);
            Object.DestroyImmediate(wanted);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Plant(Material m, string texture, float bump, float wind, float translucency, float glow, float gloss, float rim, bool twoSided)
        {
            m.shader = Shader.Find("Chameleo/Canopee/Vegetal");
            m.shaderKeywords = new string[0];
            m.renderQueue = -1;
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_EmissionColor", Color.black);
            m.SetTexture("_BaseMap", texture == null ? null : Tex(texture + "_A.png", false));
            m.SetTexture("_BumpMap", texture == null ? null : Tex(texture + "_N.png", true));
            m.SetFloat("_BumpScale", texture == null ? 0f : bump);
            m.SetFloat("_Wind", wind);
            m.SetFloat("_Translucency", translucency);
            m.SetFloat("_Glow", glow);
            m.SetFloat("_Gloss", gloss);
            m.SetFloat("_Rim", rim);
            m.SetFloat("_Cull", (float)(twoSided ? CullMode.Off : CullMode.Back));
            EditorUtility.SetDirty(m);
        }

        static void Veil(Material m, Color color, float dust, float soft, BlendMode dst)
        {
            m.shader = Shader.Find("Chameleo/Canopee/Voile");
            m.shaderKeywords = new string[0];
            m.renderQueue = -1;
            m.SetColor("_Color", color);
            m.SetFloat("_Dust", dust);
            m.SetFloat("_Soft", soft);
            m.SetFloat("_Dst", (float)dst);
            EditorUtility.SetDirty(m);
        }

        static void Stream(Material m, Color shallow, Color deep, float alpha, float lines, float venom = 0f)
        {
            m.shader = Shader.Find("Chameleo/Canopee/Eau");
            m.shaderKeywords = new string[0];
            m.renderQueue = -1;
            m.SetColor("_Shallow", shallow);
            m.SetColor("_Deep", deep);
            m.SetFloat("_Alpha", alpha);
            m.SetFloat("_Lines", lines);
            m.SetFloat("_Venom", venom);
            m.SetFloat("_Reveal", 1f);
            m.SetFloat("_Rainbow", 0f);
            EditorUtility.SetDirty(m);
        }

        const string Forest = ChameleoSetup.Root + "/Art/Niveau01_Foret/Materials/";

        /// <summary>Matières de la grande forêt et des chutes, copiées dans le dossier de la map 4 : même herbe, même roche, même bois.</summary>
        static readonly Dictionary<string, (string source, Color? tint, bool twoSided)> Shared = new Dictionary<string, (string, Color?, bool)>
        {
            ["M_Canopee_Sol"] = ("M_Herbe", null, false),
            ["M_Canopee_HerbeClaire"] = ("M_Herbe_Claire", null, false),
            ["M_Canopee_HerbeSombre"] = ("M_Herbe_Sombre", null, false),
            ["M_Canopee_Terre"] = ("M_Terre_Chemin", null, false),
            ["M_Canopee_Ecorce"] = ("M_Tronc", null, false),
            ["M_Canopee_Bois"] = ("M_Tronc", new Color(0.66f, 0.46f, 0.29f), false),
            ["M_Canopee_Roche"] = ("M_Roche", null, false),
            ["M_Canopee_Dalle"] = ("M_Roche", new Color(0.62f, 0.64f, 0.64f), false),
            ["M_Canopee_DalleClaire"] = ("M_Roche", new Color(0.74f, 0.74f, 0.71f), false),
            ["M_Canopee_FeuillageA"] = ("M_Feuillage_A", null, true),
            ["M_Canopee_FeuillageB"] = ("M_Feuillage_B", null, true),
            ["M_Canopee_FeuillageC"] = ("M_Feuillage_C", null, true),
            ["M_Canopee_FeuillageOr"] = ("M_Feuillage_C", new Color(0.93f, 0.7f, 0.2f), true),
            ["M_Canopee_Fougere"] = ("M_Fougere", null, true),
            ["M_Canopee_Touffe"] = ("M_Herbe", new Color(0.4f, 0.7f, 0.28f), true),
        };

        static void CopyShared(Material m)
        {
            var (name, tint, twoSided) = Shared[m.name];
            var source = AssetDatabase.LoadAssetAtPath<Material>(Forest + name + ".mat");
            if (!source) { Debug.LogError("CANOPEE matière d'origine introuvable : " + name); return; }
            m.shader = source.shader;
            m.CopyPropertiesFromMaterial(source);
            if (tint.HasValue) m.SetColor("_BaseColor", tint.Value);
            if (twoSided) { m.SetFloat("_Cull", (float)CullMode.Off); m.doubleSidedGI = true; }
            EditorUtility.SetDirty(m);
        }

        static void Materials()
        {
            foreach (var m in mats.Values)
                switch (m.name)
                {
                    case string n when Shared.ContainsKey(n): CopyShared(m); break;
                    case "M_Canopee_Vegetal": Plant(m, null, 0f, 0.8f, 0.1f, 0f, 0.05f, 0.05f, true); break;
                    case "M_Canopee_Lueur": Plant(m, null, 0f, 0.7f, 0.4f, 0.85f, 0.1f, 0.3f, true); break;
                    case "M_Canopee_Rayon": Veil(m, new Color(1f, 0.9f, 0.66f, 0.13f), 0.6f, 0f, BlendMode.One); break;
                    case "M_Canopee_Embrun": Veil(m, new Color(0.92f, 0.98f, 1f, 0.4f), 0f, 1f, BlendMode.OneMinusSrcAlpha); break;
                    case "M_Nappe_Ruisseau": Stream(m, new Color(0.10f, 0.56f, 0.50f), new Color(0.02f, 0.34f, 0.33f), 0.84f, 0.8f); break;
                    case "M_Nappe_Chute": Stream(m, new Color(0.34f, 0.80f, 0.70f), new Color(0.10f, 0.52f, 0.48f), 0.88f, 1f); break;
                }
            venomSkin = Asset("M_Venon_Peau", new Material(Shader.Find("Chameleo/Canopee/Vegetal")));
            Plant(venomSkin, ArtDir + "/Textures/T_Ecailles", 0.35f, 0f, 0f, 0f, 0.15f, 0.12f, true);
            venomGlow = Asset("M_Venon_Lueur", new Material(Shader.Find("Chameleo/Canopee/Vegetal")));
            Plant(venomGlow, null, 0f, 0f, 0f, 1.5f, 0.3f, 0.3f, true);
        }

        static Material Pool()
        {
            var m = Asset("M_Venon_Flaque", new Material(Shader.Find("Chameleo/Canopee/Eau")));
            Stream(m, new Color(0.5f, 0.9f, 0.2f), new Color(0.12f, 0.3f, 0.05f), 0.9f, 0.2f, 1f);
            return m;
        }

        static void PrepareVenon()
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(VenonFbx);
            if (mi.animationType == ModelImporterAnimationType.Generic && !mi.importAnimation && !mi.importLights) return;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.optimizeGameObjects = false;
            mi.importAnimation = mi.importLights = mi.importCameras = false;
            mi.SaveAndReimport();
        }

        // ------------------------------------------------------------------ ambiances

        static Color C(float r, float g, float b) => new Color(r, g, b);

        static AmbianceCanopee.Ton Tone(Color fog, float density, Color sky, Color equator, Color floor, Color sun, float power) =>
            new AmbianceCanopee.Ton { fog = fog, density = density, sky = sky, equator = equator, ground = floor, sun = sun, power = power };

        static AmbianceCanopee Atmosphere()
        {
            TournageBuilder.Lighting(Look, false);
            GraphicsBuilder.Fog(C(0.72f, 0.85f, 0.8f), 0.0045f);
            RenderSettings.skybox.shader = Shader.Find("Chameleo/Canopee/Ciel");
            RenderSettings.skybox.SetFloat("_Clouds", 0.55f);
            RenderSettings.skybox.SetFloat("_Halo", 0.8f);
            EditorUtility.SetDirty(RenderSettings.skybox);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.5f;
            var post = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.name == "PostTraitement");
            if (post) post.sharedProfile = Profile("PP_" + Look, 0.72f, 15f, 8f, 0.22f, 6f);       // mêmes verts francs que les maps 1 et 2
            if (post) GraphicsBuilder.Atmosphere(post.sharedProfile, GraphicsBuilder.Falls);
            var fill = new GameObject("Ciel", typeof(Light)).GetComponent<Light>();              // même contre-jour bleuté que les maps 1 et 2
            fill.type = LightType.Directional;
            fill.color = C(0.6f, 0.75f, 1f);
            fill.intensity = 0.3f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(30f, 150f, 0f);
            fill.transform.SetParent(level);
            var a = new GameObject("Ambiance_Canopee").AddComponent<AmbianceCanopee>();
            a.transform.SetParent(level);
            a.sun = RenderSettings.sun;
            a.places = new[]
            {
                // 1 : le matin de la grande forêt ; 2 : clairière au clair de lune ; 3 et 5 : le plein jour des chutes ; 4 : l'ombre du tronc creux
                Tone(C(0.72f, 0.85f, 0.80f), 0.0045f, C(0.56f, 0.70f, 0.80f), C(0.40f, 0.50f, 0.40f), C(0.17f, 0.21f, 0.14f), C(1f, 0.92f, 0.78f), 1.6f),
                Tone(C(0.26f, 0.42f, 0.56f), 0.0065f, C(0.52f, 0.64f, 0.84f), C(0.46f, 0.55f, 0.62f), C(0.24f, 0.27f, 0.31f), C(0.74f, 0.86f, 1f), 1.15f),
                Tone(C(0.66f, 0.82f, 0.86f), 0.0045f, C(0.62f, 0.78f, 0.90f), C(0.45f, 0.58f, 0.50f), C(0.22f, 0.26f, 0.20f), C(1f, 0.94f, 0.82f), 1.45f),
                Tone(C(0.46f, 0.58f, 0.56f), 0.0060f, C(0.60f, 0.72f, 0.78f), C(0.46f, 0.52f, 0.46f), C(0.24f, 0.23f, 0.19f), C(1f, 0.92f, 0.78f), 1.35f),
                Tone(C(0.66f, 0.82f, 0.86f), 0.0042f, C(0.62f, 0.78f, 0.90f), C(0.45f, 0.58f, 0.50f), C(0.22f, 0.26f, 0.20f), C(1f, 0.95f, 0.85f), 1.45f),
            };
            a.storm = Tone(C(0.30f, 0.42f, 0.46f), 0.0070f, C(0.46f, 0.56f, 0.66f), C(0.34f, 0.43f, 0.42f), C(0.16f, 0.20f, 0.17f), C(0.82f, 0.94f, 0.92f), 1.15f);
            a.dawn = Tone(C(1f, 0.78f, 0.66f), 0.0050f, C(0.92f, 0.80f, 0.84f), C(0.80f, 0.60f, 0.52f), C(0.38f, 0.30f, 0.24f), C(1f, 0.82f, 0.58f), 1.7f);
            a.Preview(0);
            return a;
        }

        // ------------------------------------------------------------------ vues de contrôle

        static void Views(GroupCamera rig, AmbianceCanopee ambience, List<PuzzleZone> zones)
        {
            var cam = rig.GetComponent<Camera>();
            Vector3 pos = cam.transform.position;
            Quaternion rot = cam.transform.rotation;
            void Shot(string name, int place, Vector3 focus, Vector3 offset)
            {
                ambience.Preview(place);
                cam.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
                ChameleoSetup.Capture(cam, $"Logs/captures/c4_{name}.png");
            }
            Vector3 game = rig.offset * 1.7f;
            for (int i = 0; i < zones.Count; i++)
            {
                var party = PreviewCharacters(zones[i].checkpoint);
                Shot($"p{i + 1}_depart", i, zones[i].checkpoint.points[1].position, game);
                foreach (var c in party) Object.DestroyImmediate(c);
            }
            Shot("p1_bassin", 0, new Vector3(0f, 0f, 16f), game);
            Shot("p2_falaise", 1, new Vector3(0f, 4f, 43f), game);
            Shot("p2_haut", 1, new Vector3(0f, 9f, 50f), game);
            Shot("p3_milieu", 2, new Vector3(0f, 11f, 80f), game);
            Shot("p3_fin", 2, new Vector3(0f, 13.5f, 97f), game);
            Shot("p4_lotus", 3, new Vector3(0f, 14f, 119f), game);
            Shot("p4_haut", 3, new Vector3(0f, 32f, 120.6f), game);
            Shot("p5_arene", 4, new Vector3(0f, 45f, 147f), rig.offset * 2.2f);
            Shot("p5_basse", 4, new Vector3(0f, 49f, 156f), new Vector3(-6f, -1.5f, -23f));
            Shot("ensemble", 0, new Vector3(0f, 22f, 95f), new Vector3(-10f, 34f, -118f));
            cam.transform.SetPositionAndRotation(pos, rot);
        }
    }
}
