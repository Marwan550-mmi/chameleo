using System.Collections.Generic;
using System.Linq;
using Chameleo.Archipel;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>L'archipel des vents : matières, lumière du couchant, caméra et vues de contrôle.</summary>
    public static partial class ArchipelBuilder
    {
        static readonly Vector3 GameOffset = new Vector3(0f, 6.5f, -13.3f);

        static Material Fresh(string name, string shader)
        {
            string path = $"{GenDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var s = Shader.Find(shader);
            if (!s) Debug.LogError("ARCHIPEL shader introuvable : " + shader);
            if (!m) { m = new Material(s) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = s;
            return m;
        }

        static void Paint(Material m, float glow, float wind, float through, bool twoSided)
        {
            m.shader = Shader.Find("Chameleo/Archipel/Decor");
            m.shaderKeywords = new string[0];
            m.renderQueue = -1;
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_EmissionColor", Color.black);
            m.SetFloat("_Glow", glow);
            m.SetFloat("_Wind", wind);
            m.SetFloat("_Through", through);
            m.SetFloat("_Cull", (float)(twoSided ? CullMode.Off : CullMode.Back));
            EditorUtility.SetDirty(m);
        }

        static void Cloud(Material m, float soft, float swell, float flash, float edge, float haze)
        {
            m.shader = Shader.Find("Chameleo/Archipel/Nuage");
            m.shaderKeywords = new string[0];
            m.renderQueue = -1;
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_EmissionColor", Color.black);
            m.SetFloat("_Soft", soft);
            m.SetFloat("_Swell", swell);
            m.SetFloat("_Flash", flash);
            m.SetFloat("_Edge", edge);
            m.SetFloat("_Haze", haze);
            EditorUtility.SetDirty(m);
        }

        static void Materials()
        {
            foreach (var m in mats.Values)
                switch (m.name)
                {
                    case "M_Archipel_Decor": Paint(m, 0f, 0f, 0f, false); break;
                    case "M_Archipel_Vent": Paint(m, 0f, 1f, 0.8f, true); break;
                    case "M_Archipel_Lueur": Paint(m, 0.45f, 0f, 0.3f, true); m.SetFloat("_Veille", 1f); break;     // 0 : lueur fixe, comme avant
                    case "M_Archipel_Nuage": Cloud(m, 0.7f, 0.9f, 0.25f, 0.7f, 1f); break;
                    case "M_Archipel_Orage": Cloud(m, 0.35f, 1.6f, 2.4f, 1.0f, 0.08f); break;
                    default: Debug.LogWarning("ARCHIPEL matière inconnue : " + m.name); break;
                }
        }

        /// <summary>Les pièces hautes près du chemin s'effacent devant les joueurs (voir ArcDecoupe).</summary>
        static void SeeThrough(params string[] names)
        {
            var twin = new Dictionary<Material, Material>();
            foreach (string name in names)
                foreach (var r in U(name).GetComponentsInChildren<MeshRenderer>(true))
                    r.sharedMaterials = r.sharedMaterials.Select(m =>
                    {
                        if (!m || m.shader.name != "Chameleo/Archipel/Decor") return m;
                        if (twin.TryGetValue(m, out var t)) return t;
                        t = Fresh(m.name + "_Decoupe", "Chameleo/Archipel/Decor");
                        t.CopyPropertiesFromMaterial(m);
                        t.EnableKeyword("_DECOUPE");
                        EditorUtility.SetDirty(t);
                        return twin[m] = t;
                    }).ToArray();
        }

        static Material RibbonMaterial()
        {
            var m = Fresh("M_Archipel_Ruban", "Chameleo/Archipel/Ruban");
            m.SetColor("_Color", new Color(1f, 0.72f, 0.36f, 1f));
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material RopeMaterial()
        {
            var m = Fresh("M_Archipel_Corde", "Chameleo/Archipel/Decor");
            Paint(m, 0f, 0f, 0f, false);
            m.SetColor("_BaseColor", new Color(0.86f, 0.7f, 0.46f));
            return m;
        }

        // ------------------------------------------------------------------ lumière

        static Color C(float r, float g, float b) => new Color(r, g, b);

        static AmbianceArchipel.Ton Tone(Color fog, float density, Color zenith, Color sky, Color equator, Color floor, Color sun, float power) =>
            new AmbianceArchipel.Ton { fog = fog, density = density, zenith = zenith, sky = sky, equator = equator, ground = floor, sun = sun, power = power };

        /// <summary>Soleil bas, devant à gauche : tout est à contre-jour, les ombres viennent vers nous et les bords s'allument.</summary>
        static AmbianceArchipel Atmosphere()
        {
            var sun = ChameleoSetup.CreateSun(new Vector3(21f, 142f, 0f), 1.9f);
            sun.transform.SetParent(level);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            GraphicsBuilder.Fog(C(1f, 0.72f, 0.56f), 0.0062f);
            var sky = Fresh("M_Archipel_Ciel", "Chameleo/Archipel/Ciel");
            sky.SetFloat("_Clouds", 0.75f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.4f;
            var fill = new GameObject("Contre_Lumiere", typeof(Light)).GetComponent<Light>();        // adoucit les faces tournées vers la caméra
            fill.type = LightType.Directional;
            fill.color = C(1f, 0.86f, 0.9f);
            fill.intensity = 0.42f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(38f, -18f, 0f);
            fill.transform.SetParent(level);
            var volume = new GameObject("PostTraitement").AddComponent<Volume>();
            volume.transform.SetParent(level);
            volume.isGlobal = true;
            volume.sharedProfile = Profile("PP_Archipel", 0.55f, 12f, 10f, 0.2f, 4f);
            var a = new GameObject("Ambiance_Archipel").AddComponent<AmbianceArchipel>();
            a.transform.SetParent(level);
            a.gameObject.AddComponent<HarpeDeVent>();
            a.sun = sun;
            a.fill = fill;
            a.fillPower = new[] { 0.55f, 0.55f, 0.6f, 0.6f, 0.95f, 1.5f, 1.1f };
            a.storm = Many("INT_Orage_", 3, a.transform);
            var shower = Fresh("M_Archipel_Averse", "Chameleo/Archipel/Averse");
            shower.SetFloat("_Force", 0.9f);
            EditorUtility.SetDirty(shower);
            foreach (var (x, wide, tall) in new[] { (-34f, 46f, 34f), (26f, 62f, 40f), (82f, 50f, 36f) })
            {
                var veil = Prim(PrimitiveType.Quad, "Traine_De_Pluie", a.storm[0], a.storm[0].position + new Vector3(x, 15f, -40f), new Vector3(wide, tall, 1f), shower, 0, false);
                veil.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (var s in a.storm) s.position += Vector3.right * 46f;                     // l'orage tient la droite : à gauche, la trouée du couchant
            a.stormZ = new[] { 118f, 160f, 196f, 236f, 205f, 262f, 300f };
            a.places = new[]
            {
                // 1 : or du couchant ; 2 : pêche ; 3 : corail ; 4 : calme rose et doré ; 5 : violet, l'orage est là ; 6 : braise et nuit ; 7 : l'œil, presque nuit
                Tone(C(1.00f, 0.72f, 0.52f), 0.0060f, C(0.30f, 0.24f, 0.52f), C(0.62f, 0.54f, 0.72f), C(0.66f, 0.46f, 0.46f), C(0.34f, 0.22f, 0.30f), C(1f, 0.74f, 0.42f), 2.1f),
                Tone(C(1.00f, 0.66f, 0.50f), 0.0062f, C(0.28f, 0.22f, 0.52f), C(0.60f, 0.52f, 0.72f), C(0.66f, 0.44f, 0.46f), C(0.34f, 0.22f, 0.32f), C(1f, 0.70f, 0.40f), 2.1f),
                Tone(C(0.98f, 0.58f, 0.48f), 0.0062f, C(0.26f, 0.19f, 0.50f), C(0.58f, 0.48f, 0.72f), C(0.64f, 0.40f, 0.46f), C(0.33f, 0.20f, 0.32f), C(1f, 0.64f, 0.38f), 2.1f),
                Tone(C(1.00f, 0.70f, 0.62f), 0.0058f, C(0.34f, 0.26f, 0.56f), C(0.68f, 0.58f, 0.76f), C(0.70f, 0.48f, 0.52f), C(0.36f, 0.24f, 0.34f), C(1f, 0.78f, 0.52f), 2.0f),
                Tone(C(0.62f, 0.40f, 0.62f), 0.0072f, C(0.15f, 0.11f, 0.34f), C(0.46f, 0.40f, 0.70f), C(0.46f, 0.32f, 0.52f), C(0.24f, 0.16f, 0.34f), C(1f, 0.58f, 0.46f), 1.45f),
                Tone(C(0.84f, 0.46f, 0.52f), 0.0052f, C(0.17f, 0.12f, 0.40f), C(0.52f, 0.42f, 0.72f), C(0.56f, 0.35f, 0.50f), C(0.28f, 0.17f, 0.34f), C(1f, 0.58f, 0.40f), 1.8f),
                Tone(C(0.56f, 0.38f, 0.64f), 0.0056f, C(0.12f, 0.09f, 0.30f), C(0.46f, 0.42f, 0.74f), C(0.44f, 0.32f, 0.54f), C(0.24f, 0.16f, 0.36f), C(1f, 0.60f, 0.52f), 1.5f),
            };
            a.dawn = Tone(C(1f, 0.74f, 0.66f), 0.0038f, C(0.20f, 0.42f, 0.78f), C(0.72f, 0.74f, 0.90f), C(0.74f, 0.58f, 0.62f), C(0.38f, 0.29f, 0.38f), C(1f, 0.82f, 0.60f), 1.85f);          // enfin du bleu : le ciel est rendu
            return a;
        }

        static GroupCamera Camera()
        {
            var nothing = Empty("Rien_A_Estomper", level, Vector3.zero).transform;             // tout le relief est derrière l'équipe : rien ne s'efface
            var rig = SetupCamera(nothing);
            rig.offset = GameOffset;
            var opening = rig.gameObject.AddComponent<OuvertureArchipel>();
            opening.eye = new Vector3(13f, 12.5f, -41f);
            opening.look = new Vector3(-3f, 5f, 40f);
            return rig;
        }

        // ------------------------------------------------------------------ vues de contrôle

        static void Views(GroupCamera rig, AmbianceArchipel ambience, List<PuzzleZone> zones)
        {
            var cam = rig.GetComponent<Camera>();
            Vector3 pos = cam.transform.position;
            Quaternion rot = cam.transform.rotation;
            Shader.SetGlobalFloat("_ArchipelAurore", 0f);
            void Shot(string name, int place, Vector3 focus, Vector3 offset)
            {
                ambience.Preview(place);
                Shader.SetGlobalVector("_ArchipelEclair", new Vector4(-20f, -8f, ambience.stormZ[place - 1], 0.6f));
                cam.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
                ChameleoSetup.Capture(cam, $"Logs/captures/a4_{name}.png");
            }
            Vector3 game = rig.offset * 1.8f;
            for (int i = 0; i < zones.Count; i++)
            {
                var party = PreviewCharacters(zones[i].checkpoint);
                Shot($"p{i + 1}_depart", i + 1, zones[i].checkpoint.points[1].position + Vector3.up, game);
                foreach (var c in party) Object.DestroyImmediate(c);
            }
            Shot("p1", 1, new Vector3(0f, 1f, 3f), game);
            Shot("p2", 2, new Vector3(0f, 0.5f, 40f), game);
            Shot("p3", 3, new Vector3(0f, 4f, 70f), new Vector3(0f, 13f, -29f));
            Shot("p4", 4, new Vector3(0f, 7.5f, 95f), game);
            Shot("p5", 5, new Vector3(0f, 8.5f, 124f), game);
            Shot("p7", 7, new Vector3(0f, 18f, 214f), rig.offset * 2.2f);
            Shot("arrivee", 1, new Vector3(-3f, 5f, 40f), new Vector3(16f, 7.5f, -81f));
            Shader.SetGlobalVector("_ArchipelEclair", Vector4.zero);
            cam.transform.SetPositionAndRotation(pos, rot);
        }
    }
}
