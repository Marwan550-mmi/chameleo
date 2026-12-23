using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chameleo.Level02;
using Chameleo.Level03;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;
using Object = UnityEngine.Object;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Construit la nouvelle map 3 « Les grottes de cristal » sur la reprise Blender de niveau_03.blend (Documents/Chaméléo ;
    /// copie de travail blender/levels/niveau_03_reprise.blend) et sa fiche « Lumière · Prudence » : pont de cristal, cristal
    /// bloquant, stalactites au-dessus du gouffre puis corniche, sentier obscur, la chose qui vit dans le noir, pont vivant,
    /// fusion de lumière. L'ancienne map 3 (décor GLB) reste dans le projet (Niveau03Builder) mais ne fait plus partie de la campagne.
    /// Coordonnées : Blender (x, y, z) → Unity (x, z, y).
    /// </summary>
    public static class Niveau03LumiereBuilder
    {
        public const string SceneName = "Niveau03_GrottesLumiere";
        public const string ScenePath = ChameleoSetup.ScenesDir + "/" + SceneName + ".unity";
        const float CeilingAbove = 6f;                                    // au-dessus du sol de la grotte (y ≈ 0) : plafond
        const string ArtDir = ChameleoSetup.Root + "/Art/Niveau03_Lumiere";
        const string GenDir = ArtDir + "/Genere";
        const string Prefix = "niveau_03_aventure";                // refonte complète du 23 décembre 2026 : décor, pièces des épreuves, collisions
        const string ValidatedPrefix = "niveau_03_reprise";        // lumières de la reprise (JSON), inchangées
        const float AnchorAbove = 4.6f;
        static Dictionary<string, Transform> inter, cols;
        static readonly Color Orange = new Color(1f, 0.55f, 0.15f), Bleu = new Color(0.25f, 0.55f, 1f), Vert = new Color(0.3f, 0.85f, 0.35f),
                              Violet = new Color(0.7f, 0.42f, 1f), Ambre = new Color(1f, 0.7f, 0.3f);

        static Vector3 W(float bx, float by, float bz = 0f) => new Vector3(bx, bz, by);
        static Vector3 WG(float bx, float by, float level) => Niveau04Builder.G(bx, by, level);

        [Serializable] public class LightInfo
        {
            public string nom, type, couleur;
            public float x, y, z, energie, taille;
            public Color Color => ColorUtility.TryParseHtmlString(couleur, out var c) ? c : Color.white;
        }

        [Serializable] class LightList { public LightInfo[] lumieres = new LightInfo[0]; }

        /// <summary>Lumières de la reprise Blender (exportées en JSON à côté des FBX).</summary>
        public static LightInfo[] ReadLights(string assetPath)
        {
            if (!File.Exists(assetPath)) { Debug.LogWarning("Lumières introuvables : " + assetPath); return new LightInfo[0]; }
            return JsonUtility.FromJson<LightList>(File.ReadAllText(assetPath)).lumieres ?? new LightInfo[0];
        }

        [MenuItem("Chaméléo/3 b. Construire la map 3 (grottes de cristal, reprise Blender)")]
        public static void Build()
        {
            ground = LayerMask.NameToLayer(Layers.GroundName);
            gameplayLayer = LayerMask.NameToLayer(Layers.GameplayName);
            water = LayerMask.NameToLayer(Layers.WaterName);
            genDir = GenDir;
            ChameleoSetup.EnsureFolder(GenDir);
            PrepareImportersAt(ArtDir, Prefix);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            level = new GameObject(SceneName).transform;
            var env = PlaceAt($"{ArtDir}/{Prefix}_environment.fbx");
            var col = PlaceAt($"{ArtDir}/{Prefix}_collisions.fbx");
            var interGo = PlaceAt($"{ArtDir}/{Prefix}_interactive.fbx");
            SetupCollisions(col, false);
            CollectMaterials(env, interGo);
            var anim = new GameObject("Animations_Eau").transform;
            anim.SetParent(level);
            TuneMaterials(anim);
            TuneCave();
            GraphicsBuilder.Surfaces(mats.Values, cave: true);        // refonte : roche de grotte stratifiée, cristaux facettés
            GraphicsBuilder.Water(env.transform, 4f, 0.45f);
            KeepCrystalColours();
            inter = interGo.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            cols = col.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            foreach (var t in inter.Values)
                if (t.name.StartsWith("TRIGGER_") || t.name.StartsWith("PATH_") || t.name.StartsWith("PLACEHOLDER_") || t.name.StartsWith("INT_Z2_Lancer") || t.name.StartsWith("INT_Z2_Point")
                    || t.name.StartsWith("INT_A"))                       // pièces des épreuves : modèles posés plus loin (Piece)
                    t.gameObject.SetActive(false);
            var noCollision = new[] { "COL_INT_Z1_PontCristal", "COL_INT_Z2_Stalactite", "COL_INT_Z2_Stalactite_Accroche", "COL_INT_Z3_Predateur",
                                      "COL_INT_Z3_Alerte", "COL_INT_Z3_TrajetPredateur", "COL_INT_Z4_PontPierre", "COL_INT_Z4_LevierCristal" };
            foreach (var t in cols.Values)
                if (t.name.StartsWith("COL_PLACEHOLDER_") || t.name.StartsWith("COL_TRIGGER_") || noCollision.Contains(t.name))
                    t.gameObject.SetActive(false);
            FinishEnvironment(env);
            Physics.SyncTransforms();
            var check = I("INT_Z3_Niche_Orange");
            Debug.Log($"NIVEAU03L_AXES niche orange {(check ? check.position.ToString() : "?")} (attendu ≈ (-9.4, 4, 115))");

            SetupLighting3L();
            // la braise et les cascades, très vives, rougissaient les reflets de toutes les roches : absentes de la sonde
            var bright = env.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("AVN_Fleuve_Braise") || r.name.Contains("Cascade")).ToList();
            bright.ForEach(r => r.enabled = false);
            // sans ciel dans la scène, le reflet par défaut est aberrant (rouge vif) : coupé pendant le calcul, puis remplacé par la sonde
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 0f;
            var probe = GraphicsBuilder.ReflectionProbe(level, new Vector3(0f, 2f, 100f), new Vector3(70f, 50f, 240f), GenDir + "/Reflets_Niveau03L.exr", 0.5f, env, interGo);
            SettleReflections(probe, GenDir + "/Reflets_Niveau03L.exr");
            bright.ForEach(r => r.enabled = true);
            RenderSettings.reflectionIntensity = 0.5f;
            if (probe) RenderSettings.customReflectionTexture = probe.customBakedTexture;
            var rig = SetupCamera(env.transform);
            // la caméra passe au milieu des stalactites du plafond (GRO_Stalactites) et derrière la grande stalactite du gouffre
            // (INT_Z2_Stalactite, racine « interactive ») : toutes deux estompées quand elles cachent l'équipe
            MarkBigOccluders(env.transform, CeilingAbove);
            MarkBigOccluders(interGo.transform);
            rig.offset = new Vector3(0f, 16f, -12f);
            AddAmbience(rig, AmbientParticles.Preset.CrystalDust);
            var cam = rig.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.02f, 0.05f);
            gameplay = new GameObject("Gameplay").transform;
            gameplay.SetParent(level);
            Niveau03Builder.crystalMesh = SaveMesh(Niveau03Builder.CrystalMesh(), "Cristal_Prisme_M3L");
            Niveau03Builder.coneMesh = SaveMesh(Niveau03Builder.ConeMesh(0.5f, 1f, 7), "Stalactite_Cone_M3L");
            Niveau03Builder.ringMesh = SaveMesh(Torus(0.32f, 0.07f), "Anneau_Accroche_M3L");

            var zones = new List<PuzzleZone> { Palier1(interGo), Palier2(), Palier3(interGo), Palier4(), Palier5(interGo), Palier6(interGo), Final(interGo) };
            foreach (var v in new[] { "TRIGGER_Z1_Vide", "TRIGGER_Z2_Vide", "TRIGGER_Z2_Vide_Sentier", "TRIGGER_Z4_Vide" })
                if (inter.TryGetValue(v, out var tv)) Niveau04Builder.VoidAt(v, tv);
            var floorVoid = Empty("Vide_Abime", gameplay, new Vector3(0f, -14f, 95f)).AddComponent<VoidVolume>();
            floorVoid.size = new Vector3(160f, 10f, 280f);
            var director = new GameObject("LevelDirector").AddComponent<LevelDirector>();
            director.levelTitle = "Map 3 — Les grottes de cristal";
            director.nextScene = "Niveau04_Canopee";
            director.zones = zones.ToArray();
            director.coopSpread = 8f;                          // rayon coopératif : galeries étroites de la grotte
            director.startSpawn = SpawnFromFbx(interGo, "SPAWN_0", "Depart");
            director.characterGlow = 1.5f;                          // grotte sombre : chaque caméléon porte une petite lueur
            director.ambience = Ambience.Cave;
            new GameObject("HUD").AddComponent<HUD>();
            TrailSignsBuilder.Place(director.zones);
            PlacePowerSigns(director.zones);
            PlaceLightVein(director.zones);
            BakeNavMesh(director.zones);
            SecretsBuilder.Place(director.zones);                     // trois éclats de couleur, dans des recoins atteignables
            Niveau04Builder.SnapPointsToNavMesh();
            Niveau04Builder.EnsureReachable((RainbowFinale)zones[zones.Count - 1]);
            EditorSceneManager.SaveScene(scene, ScenePath);
            SaveNavMesh("NavMesh_Niveau03_Lumiere");
            Captures(rig, zones, "n3l", new Vector3(60f, 120f, 40f), new Vector3(0f, 0f, 110f));
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("NIVEAU03L_BUILD_DONE");
        }

        static Transform I(string name) => inter.TryGetValue(name, out var t) ? t : null;
        static Transform C(string name) => cols.TryGetValue(name, out var t) ? t : null;

        // ------------------------------------------------------------------ matériaux, lumière

        static void TuneCave()
        {
            foreach (var kv in mats.ToList())
            {
                var m = kv.Value;
                string n = kv.Key;
                if (!m || !m.HasProperty("_BaseColor")) continue;
                if (n == "M_Brume_Grotte")
                {
                    // brume de l'abîme : un voile bleuté dans le noir, pas un aplat clair (rendu Blender : brume très légère)
                    // valeur absolue (validée le 3 décembre) : l'ancienne version multipliait la couleur courante et assombrissait la
                    // brume un peu plus à chaque reconstruction de la scène
                    // refonte (4 décembre) : plus légère encore, l'abîme reste noir et profond, les aiguilles s'en détachent
                    m.SetColor("_BaseColor", new Color(0.093f, 0.104f, 0.512f, 0.045f));
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(0.18f, 0.2f, 0.45f) * 0.12f);
                }
                else if (n == "M_Eau_Abysse") m.SetColor("_BaseColor", new Color(0.02f, 0.06f, 0.14f, 0.85f));
                else if (n == "M_Cascade_Gouffre")
                {
                    m.SetColor("_BaseColor", new Color(0.5f, 0.82f, 0.9f, 0.7f));
                    m.SetFloat("_Smoothness", 0.35f);
                    m.SetColor("_EmissionColor", new Color(0.12f, 0.24f, 0.28f));
                }
                else if (n == "M_Flaque")                                         // une flaque sombre se lisait comme un trou
                {
                    m.SetFloat("_Smoothness", 0.9f);
                    m.SetFloat("_Metallic", 0f);
                    m.SetColor("_BaseColor", new Color(0.3f, 0.44f, 0.58f));
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(0.05f, 0.09f, 0.13f));
                }
                else if (n.StartsWith("M_Sol_Grotte") || n == "M_Roche" || n == "M_Stalagmite" || n == "M_Caillou") m.SetFloat("_Smoothness", 0.14f);
                if (n == "M_Roche") m.SetColor("_BaseColor", new Color(0.2313725f, 0.2117647f, 0.3137254f));   // couleurs d'origine, valeurs absolues
                if (n == "M_Mousse") m.SetColor("_BaseColor", new Color(0.172549f, 0.2431372f, 0.290196f));
                else if (n == "M_Lumiere_Guide" || n == "M_Lumineux_Veine" || n == "M_Lumineux_Champignon")
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * (n == "M_Lumineux_Veine" ? 2.2f : 1.8f));
                }
                else if (n == "M_Pont_Cristal" || n == "M_Pont_Givre" || n == "M_Predateur" || n == "M_Rayon_Lumiere")
                {
                    var c = m.GetColor("_BaseColor");
                    c.a = n.StartsWith("M_Pont_") ? 0.8f : n == "M_Predateur" ? 0.6f : 0.05f;     // rais : un voile, plus des pans blancs
                    m.SetColor("_BaseColor", c);
                    MaterialLibrary.MakeTransparent(m, false);
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", c * (n == "M_Predateur" ? 0.2f : n == "M_Pont_Givre" ? 0.08f : n == "M_Rayon_Lumiere" ? 0.35f : 0.9f));
                }
                else if (n.StartsWith("M_Cristal_Sur"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * 0.35f);
                }
                float glow = ZoneGlow(n);
                if (glow > 0f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * glow);
                }
                if (n.StartsWith("M_Roche_") || n.StartsWith("M_Dalle_Voie")) m.SetFloat("_Smoothness", n.StartsWith("M_Dalle") ? 0.35f : 0.14f);
                EditorUtility.SetDirty(m);
            }
        }

        /// <summary>
        /// Lueur des matières de la refonte. Le décor luit peu (ses teintes ne sont celles d'aucun pouvoir) ; les orgues, éteintes ici,
        /// s'allument en jeu quand leur caméléon répond.
        /// </summary>
        static float ZoneGlow(string n)
        {
            if (n == "M_Lumi_Braise") return 0.9f;
            if (n == "M_Lumi_Miel") return 1.2f;
            if (n == "M_Rune_Mecanisme") return 0.7f;
            if (n.StartsWith("M_Cristal_Orgue_")) return 0.12f;
            if (n.StartsWith("M_Cristal_Profond_Z")) return 0.3f;
            if (n.StartsWith("M_Cristal_Z")) return 0.38f;
            if (n.StartsWith("M_Lumineux_Veine_Z")) return 0.75f;
            return n == "M_Cristal_Coque" ? 0.12f : 0f;
        }

        /// <summary>
        /// Les cristaux et veines gardent leur couleur : leur lueur (jusqu'à 2,2) dépassait le blanc dans le navigateur. Les cristaux
        /// éteints (M_Cristal_Eteint_*) ne sont pas touchés : ils ne s'éveillent qu'à la finale.
        /// </summary>
        static void KeepCrystalColours()
        {
            const float Strongest = 0.85f;
            foreach (var kv in mats)
            {
                var m = kv.Value;
                if (!m || !m.HasProperty("_EmissionColor") || kv.Key.StartsWith("M_Cristal_Eteint")) continue;
                if (!kv.Key.StartsWith("M_Cristal_") && !kv.Key.StartsWith("M_Lumineux_") && kv.Key != "M_Lumiere_Guide") continue;
                float strongest = kv.Key.StartsWith("M_Cristal_") ? 0.45f : Strongest;   // les cristaux colorés des niches pâlissaient
                var c = m.GetColor("_EmissionColor");
                if (c.maxColorComponent <= strongest) continue;
                m.SetColor("_EmissionColor", c * (strongest / c.maxColorComponent));
                EditorUtility.SetDirty(m);
            }
        }

        /// <summary>Repères au sol à l'entrée des épreuves : les pouvoirs attendus, dans l'ordre (mêmes pastilles que les maps 1 et 2).</summary>
        static void PlacePowerSigns(IEnumerable<PuzzleZone> zones)
        {
            var at = new Dictionary<int, Vector3> { [1] = WG(0f, 5.6f, 0f), [2] = WG(0f, 31f, 0f), [4] = WG(0f, 82.6f, 3.2f), [6] = WG(0.6f, 143.4f, 4f) };
            foreach (var zone in zones)
            {
                var steps = zone is IPowerRelay relay ? relay.RelaySteps : null;
                if (steps == null) continue;
                if (!at.TryGetValue(zone.index, out var p))                // paliers 3 et 5 : juste devant l'arrivée de l'équipe
                {
                    var points = zone.checkpoint.points.Where(t => t).Select(t => t.position).ToList();
                    p = points.Aggregate(Vector3.zero, (a, b) => a + b) / points.Count;
                    p = WG(p.x, p.z + 1.6f, p.y);
                }
                var sign = Empty("Repere_Pouvoirs_" + zone.index, zone.transform, p + Vector3.up * 0.02f).AddComponent<Level01.PowerFloorSign>();
                sign.zone = zone;
                sign.steps = steps;
                Debug.Log($"NIVEAU03L_REPERE palier {zone.index} : {string.Join(" → ", steps)} à {sign.transform.position}");
            }
        }

        /// <summary>
        /// Chaque calcul de la sonde est encore éclairé par le précédent, et le tout premier est aberrant (rouge vif) : on recalcule jusqu'à ce
        /// qu'il n'en reste rien. Sans cela, toutes les roches de la grotte gardaient un liseré rouge.
        /// </summary>
        static void SettleReflections(ReflectionProbe probe, string path)
        {
            const int Passes = 4;
            if (!probe) return;
            float intensity = probe.intensity;
            for (int i = 0; i < Passes; i++)
            {
                probe.intensity = 0f;
                probe.customBakedTexture = null;
                probe.mode = ReflectionProbeMode.Baked;
                Lightmapping.BakeReflectionProbe(probe, path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            probe.intensity = intensity;
        }

        static Color GalleryTone(float z) =>
            z < 31f ? new Color(0.72f, 0.86f, 1f) : z < 53f ? new Color(1f, 0.68f, 0.84f) : z < 82f ? new Color(0.5f, 0.95f, 0.88f) : z < 109f ? new Color(0.72f, 0.76f, 1f)
            : z < 142f ? new Color(1f, 0.78f, 0.45f) : z < 181f ? new Color(1f, 0.5f, 0.38f) : new Color(0.9f, 0.9f, 1f);

        static void SetupLighting3L()
        {
            var moon = ChameleoSetup.CreateSun(new Vector3(60f, -28f, 0f), 0.85f);
            moon.color = new Color(0.86f, 0.88f, 1f);
            moon.transform.SetParent(level);
            RenderSettings.sun = moon;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.64f, 0.64f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.43f, 0.42f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.06f, 0.1f);
            GraphicsBuilder.Fog(new Color(0.05f, 0.05f, 0.12f), 0.009f);    // l'abîme s'enfonce dans le noir bleuté
            var root = Empty("Lumieres_Grotte", level, Vector3.zero).transform;
            foreach (var l in ReadLights($"{ArtDir}/{ValidatedPrefix}_lumieres.json"))
            {
                if (l.type == "SUN") continue;
                Vector3 p = W(l.x, l.y, l.z);
                // le décor s'éclaire de la teinte de sa galerie ; seules les niches et les socles gardent la couleur de leur caméléon
                var tone = GalleryTone(p.z);
                if (l.nom.StartsWith("LIGHT_Appoint")) Niveau03Builder.PointLight(l.nom, root, p, Color.Lerp(tone, Color.white, 0.4f), 1.35f, 30f);   // appoints doux des salles
                else if (l.nom.StartsWith("LIGHT_Fond")) Niveau03Builder.PointLight(l.nom, root, p, tone, 3f, 22f);          // cristaux du fond
                else if (l.nom.Contains("Coeur")) Niveau03Builder.PointLight(l.nom, root, p, l.Color, 1.2f, 12f);
                else if (l.nom.Contains("Lanterne")) Niveau03Builder.PointLight(l.nom, root, p, l.Color, 1.6f, 7f);
                else if (l.nom.Contains("Niche") || l.nom.Contains("Socle")) Niveau03Builder.PointLight(l.nom, root, p, l.Color, 1.4f, 6.5f);
                else if (!l.nom.Contains("Levier")) Niveau03Builder.PointLight(l.nom, root, p, tone, 1.2f, 6.5f);   // le levier reste dans le noir
            }
            foreach (var (z, y, x, tint, power) in new[]
                     {
                         (4f, 7f, 5f, new Color(0.72f, 0.86f, 1f), 1.5f), (26f, 7f, -4f, new Color(0.72f, 0.86f, 1f), 1.3f),       // givre
                         (39f, 6f, 0f, new Color(1f, 0.68f, 0.84f), 1.7f), (52f, 6f, 4f, new Color(1f, 0.72f, 0.86f), 1.2f),       // orgues
                         (62f, 6f, -5f, new Color(0.5f, 0.95f, 0.88f), 1.7f), (78f, 8.5f, 4f, new Color(0.55f, 0.95f, 0.9f), 1.4f), // gouffre
                         (118f, 9f, -5f, new Color(1f, 0.78f, 0.45f), 1.6f), (133f, 9f, 5f, new Color(1f, 0.78f, 0.45f), 1.6f),    // nid
                         (152f, 1f, -7f, new Color(1f, 0.38f, 0.2f), 2.6f), (161f, 1f, 7f, new Color(1f, 0.38f, 0.2f), 2.6f),      // braise
                         (174f, 9f, 0f, new Color(1f, 0.62f, 0.55f), 1.2f), (191f, 12f, 0f, new Color(0.9f, 0.9f, 1f), 1.5f),      // lune
                     })
                Niveau03Builder.PointLight($"Lueur_Galerie_{z:0}", root, new Vector3(x, y, z), tint, power, 17f);
            var volume = new GameObject("PostTraitement", typeof(Volume)).GetComponent<Volume>();
            volume.transform.SetParent(level);
            volume.isGlobal = true;
            volume.sharedProfile = Profile("PP_Niveau03_Lumiere", 0.7f, 14f, 6f, 0.28f, -3f, 0.15f);   // nuit de cristal, lueurs franches
            GraphicsBuilder.Atmosphere(volume.sharedProfile, GraphicsBuilder.Cave);               // ombres indigo, lueurs lavande
            var colors = new GameObject("PostTraitement_Couleurs", typeof(Volume)).GetComponent<Volume>();
            colors.transform.SetParent(level);
            colors.isGlobal = true;
            colors.priority = 1f;
            colors.weight = 0f;
            colors.sharedProfile = Profile("PP_Niveau03_Lumiere_Finale", 1.1f, 14f, 40f, 0.12f);
        }

        // ------------------------------------------------------------------ outils

        static T Zone3<T>(string name, int index, string title, string objective, Vector3 focus, SpawnGroup checkpoint) where T : PuzzleZone
        {
            var z = Zone<T>(name, index, title, objective);
            z.transform.position = focus;
            z.checkpoint = checkpoint;
            if (checkpoint) checkpoint.transform.SetParent(z.transform, true);
            return z;
        }

        static void Exit(PuzzleZone z, float lineZ, Vector3 gather, float y = 0f)
        {
            z.exitLine = Line("Sortie", z.transform, new Vector3(0f, y, lineZ), Vector3.forward);
            z.exitPoint = Empty("Rassemblement", z.transform, gather).transform;
        }

        static HintDirector Hints(PuzzleZone z)
        {
            var h = z.gameObject.AddComponent<HintDirector>();
            h.levelTimes = new[] { 0f, 30f, 60f };
            h.levelFailures = new[] { 0, 1, 3 };
            return h;
        }

        /// <summary>Copie d'une pièce modelée à l'origine dans Blender (INT_A*), posée dans le monde.</summary>
        static Transform Piece(string name, Transform parent, Vector3 pos, float yaw = 0f, float scale = 1f)
        {
            var model = I(name);
            if (!model) throw new InvalidOperationException("Pièce Blender introuvable : " + name);
            var go = Object.Instantiate(model.gameObject);
            go.name = name.Substring(4);
            go.SetActive(true);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * model.rotation;
            go.transform.localScale = model.lossyScale * scale;
            go.transform.position = pos;
            go.transform.SetParent(parent, true);
            return go.transform;
        }

        /// <summary>Maillage d'une pièce, redressé dans le repère d'Unity (pour les objets montés en jeu).</summary>
        static Mesh PieceMesh(string name)
        {
            var model = I(name);
            var source = model.GetComponentInChildren<MeshFilter>(true);
            var m = Object.Instantiate(source.sharedMesh);
            var turn = Matrix4x4.TRS(Vector3.zero, source.transform.rotation, source.transform.lossyScale);
            m.vertices = m.vertices.Select(v => turn.MultiplyPoint3x4(v)).ToArray();
            m.RecalculateNormals();
            m.RecalculateBounds();
            return SaveMesh(m, name + "_Maillage");
        }

        /// <summary>Corps solide d'un mécanisme (hors du NavMesh) et son obstacle pour les bots.</summary>
        static (Collider, UnityEngine.AI.NavMeshObstacle) Solid(GameObject go, float radius, float height)
        {
            go.layer = gameplayLayer;
            var c = go.AddComponent<CapsuleCollider>();
            c.radius = radius;
            c.height = Mathf.Max(height, radius * 2f);
            c.center = Vector3.up * height * 0.5f;
            var o = go.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            o.shape = UnityEngine.AI.NavMeshObstacleShape.Capsule;
            o.radius = radius;
            o.height = height;
            o.center = Vector3.up * height * 0.5f;
            o.carving = true;
            return (c, o);
        }

        /// <summary>Dalle de mécanisme blanc doré : n'importe qui peut la tenir.</summary>
        static PressurePlate HeldSlab(string name, Transform parent, Vector3 pos)
        {
            var root = Empty(name, parent, pos);
            var plate = root.AddComponent<PressurePlate>();
            plate.size = new Vector2(1.7f, 1.7f);
            plate.activeColor = new Color(1f, 0.9f, 0.62f);
            var top = Piece("INT_A_Dalle_Tenue", root.transform, pos);
            plate.plateTop = top;
            plate.glow = top.GetComponentInChildren<Renderer>();
            return plate;
        }

        static CaveHazard Hazard(string name, CaveHazard.Kind kind, PuzzleZone zone, Transform parent, Vector3 pos, float phase)
        {
            var h = Empty(name, parent, pos).AddComponent<CaveHazard>();
            h.kind = kind;
            h.zone = zone;
            h.phase = phase;
            if (kind == CaveHazard.Kind.Needle) h.needle = Piece("INT_A4_Aiguille", h.transform, pos + Vector3.up * 6.5f);
            else Piece("INT_A6_Event", h.transform, pos);
            return h;
        }

        static void PlaceLightVein(IReadOnlyList<PuzzleZone> zones)
        {
            var paths = new[]
            {
                new[] { W(0f, -8f), W(0f, 13.4f) }, new[] { W(0f, 22f), W(0f, 40f) }, new[] { W(0f, 48f), W(0f, 55f) },
                new[] { W(0f, 74.5f, 3.2f), W(0f, 84f, 3.2f) }, new[] { W(0f, 110f, 4f), W(0f, 143f, 4f) },
                new[] { W(0f, 146f, 4f), W(0f, 150f, 4f) }, new[] { W(0f, 165f, 4f), W(0f, 186f, 4f) },
            };
            // la portion d'un palier s'allume quand l'équipe l'a réussi ; la dernière, vers le cœur, avec le pont vivant
            var vein = new GameObject("Veine_De_Lumiere").AddComponent<LightVein>();
            vein.transform.SetParent(gameplay, true);
            vein.reaches = paths.Select((p, i) => new LightVein.Reach { zone = zones[Mathf.Min(i, zones.Count - 2)], points = p }).ToArray();
        }

        static Bounds Bounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(t.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // ------------------------------------------------------------------ palier 1 : le pont de cristal (gouffre z 14 → 21)

        static PuzzleZone Palier1(GameObject interGo)
        {
            var z = Zone3<Palier1PontCristal>("PontDeCristal", 1, "Le pont de cristal",
                "Une de ces roches cache la dalle du pont. Trouvez-la, brisez-la, puis tenez la dalle pendant que les autres passent.",
                W(0f, 16f), SpawnFromFbx(interGo, "SPAWN_Z1_", "Palier1"));
            var spots = new[] { (-5.2f, 10.6f), (5.2f, 10.6f), (0f, 8.8f) };
            z.gangues = spots.Select((p, i) =>
            {
                var root = Empty("Gangue_" + (i + 1), z.transform, WG(p.Item1, p.Item2, 0f));
                var g = root.AddComponent<Gangue>();
                g.shell = Piece("INT_A1_Gangue", root.transform, root.transform.position, 40f + 115f * i);
                (g.body, g.obstacle) = Solid(root, 1.15f, 1.7f);
                g.plate = HeldSlab("Dalle_Cachee_" + (i + 1), z.transform, root.transform.position);
                return g;
            }).ToArray();
            var far = HeldSlab("Dalle_Relais", z.transform, WG(4f, 23.6f, 0f));
            var root = Empty("Pont_De_Cristal", z.transform, W(0f, 17.5f));
            var bridgeMesh = I("INT_Z1_PontCristal");
            bridgeMesh.SetParent(root.transform, true);
            var deck = Box("Tablier", root.transform, W(0f, 17.5f, -0.25f), new Vector3(3.4f, 0.5f, 9.2f), null, ground);
            Object.DestroyImmediate(deck.GetComponent<MeshRenderer>());
            var ghost = Box("Pont_Fantome", root.transform, W(0f, 17.5f, -0.02f), new Vector3(3.2f, 0.03f, 8.6f), Niveau03Builder.Glow("M3L_Pont_Fantome", new Color(0.8f, 0.92f, 1f), 0.35f, 0.12f), 0, false);
            var bridge = root.AddComponent<HeldBridge>();
            bridge.plates = new[] { far };                               // la dalle de la première rive s'y ajoute en jeu
            bridge.colliders = new[] { deck.GetComponent<Collider>() };
            bridge.solid = bridgeMesh.GetComponentsInChildren<Renderer>();
            bridge.ghost = ghost;
            z.bridge = bridge;
            z.farPlate = far;
            z.bridgeStart = Empty("Entree_Pont", z.transform, WG(0f, 13.3f, 0f)).transform;
            z.bridgeEnd = Empty("Sortie_Pont", z.transform, WG(0f, 21.7f, 0f)).transform;
            var h = Empty("Indice_Gangue", z.transform, W(0f, 8f, 1f)).AddComponent<RevealHint>();
            h.director = Hints(z);
            h.color = Violet;
            z.hint = h;
            Exit(z, 22.8f, WG(0f, 26.5f, 0f));
            return z;
        }

        // ------------------------------------------------------------------ palier 2 : le cristal bloquant (couloir z 40 → 47)

        static PuzzleZone Palier2()
        {
            var z = Zone3<Palier2CristalBloquant>("CristalBloquant", 2, "Le cristal bloquant",
                "Les orgues jouent une suite de couleurs : répondez dans l'ordre, puis tous ensemble. Caléo brise alors le cristal.", W(0f, 40f),
                Spawns("Palier2", gameplay, WG(-3f, 27.5f, 0f), WG(-1f, 27.5f, 0f), WG(1f, 27.5f, 0f), WG(3f, 27.5f, 0f)));
            var root = Empty("Cristal_Bloquant", z.transform, W(0f, 41.6f));
            root.layer = gameplayLayer;
            var visual = I("INT_Z1_CristalBloquant");
            var colT = C("COL_INT_Z1_CristalBloquant");
            var b = Bounds(visual);
            visual.SetParent(root.transform, true);
            var amber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Chameleo/Art/Niveau03_Lumiere/Materials/M_Cristal_Orgue_Orange.mat");
            if (amber)                                                   // vraiment orange, comme Caléo : l'ancien, trop lumineux, virait au jaune
                foreach (var r in visual.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => amber).ToArray();
            var mc = colT.GetComponent<MeshCollider>();
            mc.convex = true;
            colT.SetParent(root.transform, true);
            var crystal = root.AddComponent<BreakableCrystal>();
            crystal.mainCollider = mc;
            crystal.color = Orange;
            z.wall = crystal;
            Niveau03Builder.PointLight("Lueur_Cristal", z.transform, new Vector3(0f, 2.5f, b.min.z - 1.5f), Orange, 0.8f, 7f);
            // orgues : une par caméléon, deux de chaque côté de l'allée, à hauteur de sa dalle
            var organs = new List<Transform>();
            var places = new[] { (-6.6f, 36.6f, 62f), (6.6f, 36.6f, -62f), (-5.4f, 39.2f, 28f), (5.4f, 39.2f, -28f) };
            string[] colours = { "Orange", "Bleu", "Vert", "Violet" };
            for (int i = 0; i < 4; i++)
            {
                var at = WG(places[i].Item1, places[i].Item2, 0f);
                var stand = Empty("Orgue_" + colours[i], z.transform, at);
                Piece("INT_A2_Socle_" + colours[i], stand.transform, at, places[i].Item3);
                Solid(stand, 1.1f, 2.6f);
                organs.Add(Piece("INT_A2_Orgue_" + colours[i], stand.transform, at, places[i].Item3));
            }
            z.organs = organs.ToArray();
            z.slab = PieceMesh("INT_A2_Dalle");
            z.caleoStand = Empty("Place_Caleo", z.transform, WG(0f, b.min.z - 0.75f, 0f)).transform;
            z.waitPoint = Empty("Attente", z.transform, WG(0f, b.min.z - 4f, 0f)).transform;
            Exit(z, b.max.z + 1.2f, WG(0f, 49f, 0f));
            return z;
        }

        // ------------------------------------------------------------------ palier 3 : la stalactite (gouffre z 56 → 67) puis la corniche haute

        static PuzzleZone Palier3(GameObject interGo)
        {
            var z = Zone3<Palier3Stalactites>("Stalactite", 3, "La stalactite",
                "Un des deux piliers est creux : Caléa sent lequel. Passez à la langue, puis Caléane révèle le dernier anneau, caché dans le noir.",
                W(0f, 63f), SpawnFromFbx(interGo, "SPAWN_Z2_", "Palier3"));
            // Gouffre de 11 m : deux piliers jumeaux au milieu (l'un, tiré au sort en jeu, est creux) et deux tractions à la langue par côté.
            var crackMat = ChameleoSetup.SaveMaterial("M3L_Fissure_Pilier", CollapsingTile.CrackRest, 0.1f, true);
            crackMat.EnableKeyword("_EMISSION");
            var outbound = new List<Crossing>();
            var inbound = new List<Crossing>();
            var tiles = new List<CollapsingTile>();
            foreach (float side in new[] { -1f, 1f })
            {
                string n = side < 0f ? "Gauche" : "Droit";
                var top_ = new Vector3(2.8f * side, 0.3f, 61.5f);
                var tile = Empty("Pilier_" + n, z.transform, top_).AddComponent<CollapsingTile>();
                tile.size = new Vector2(2.5f, 2.5f);
                tile.warnTime = 1.3f;                                       // le temps d'une langue vers l'autre rive
                tile.downTime = 6f;
                tile.dropDepth = 14f;
                var slab = Empty("Colonne", tile.transform, top_);
                slab.layer = ground;
                Piece("INT_A3_Fut", slab.transform, top_);
                Piece("INT_A3_Chapeau", slab.transform, top_);
                var body = slab.AddComponent<BoxCollider>();
                body.center = Vector3.down * 1f;
                body.size = new Vector3(2.45f, 2f, 2.45f);
                tile.slab = slab.transform;
                tile.solid = body;
                var cracks = new GameObject("Fissures", typeof(MeshFilter), typeof(MeshRenderer));
                cracks.transform.SetParent(slab.transform, false);
                cracks.transform.localPosition = Vector3.up * 0.015f;
                cracks.GetComponent<MeshFilter>().sharedMesh = SalleTemoinMeshes.Cracks(side < 0f ? 5 : 9, 1.15f, prefix: "Fissures_Pilier_");
                tile.cracks = cracks.GetComponent<MeshRenderer>();
                tile.cracks.sharedMaterial = crackMat;
                tile.cracks.shadowCastingMode = ShadowCastingMode.Off;
                tile.cracks.enabled = false;
                tiles.Add(tile);
                var onPillar = Empty("Sommet_" + n, z.transform, top_).transform;
                var low = Empty("Reception_" + n, z.transform, WG(1.6f * side, 68.7f, -0.6f)).transform;
                outbound.Add(new Crossing
                {
                    takeoff = Empty("Elan_Gouffre_" + n, z.transform, WG(1.9f * side, 55.6f, 0f)).transform, landing = onPillar, grapple = true,
                    anchors = new[] { Niveau03Builder.Anchor("Accroche_Aller_" + n, z.transform, W(2.8f * side, 59.6f, 3.8f), TongueTargetKind.Grapple, Vector3.forward, onPillar, 4f) },
                });
                inbound.Add(new Crossing
                {
                    takeoff = Empty("Elan_Pilier_" + n, z.transform, new Vector3(2.8f * side, 0.3f, 62.2f)).transform, landing = low, grapple = true,
                    anchors = new[] { Niveau03Builder.Anchor("Accroche_Retour_" + n, z.transform, W(2.2f * side, 66.3f, 3.4f), TongueTargetKind.Grapple, Vector3.forward, low, 4f) },
                });
            }
            z.pillars = tiles.ToArray();
            z.edge = Empty("Bord_Du_Gouffre", z.transform, WG(0f, 54.6f, 0f)).transform;
            var top = Empty("Arrivee_Corniche_Haute", z.transform, WG(0f, 74.3f, 3.2f)).transform;
            var hoist = new Crossing
            {
                takeoff = Empty("Pied_De_La_Paroi", z.transform, WG(0f, 70.9f, -0.6f)).transform,
                landing = top,
                grapple = true,
                anchors = new[] { Niveau03Builder.Anchor("Anneau_Corniche", z.transform, W(0f, 72.2f, 4.5f), TongueTargetKind.Grapple, Vector3.forward, top, 1.2f) },
            };
            z.crossings = outbound.Concat(inbound).Append(hoist).ToArray();
            z.ring = hoist.anchors[0];
            z.ringRenderers = new[] { "Anneau", "Cristal_Pointe" }.Select(n => z.ring.transform.Find(n).GetComponent<Renderer>()).ToArray();
            z.waitPoint = Empty("Attente_Anneau", z.transform, WG(0f, 69.4f, -0.6f)).transform;
            z.ringHint = Empty("Indice_Anneau", z.transform, z.ring.transform.position).AddComponent<RevealHint>();
            z.ringHint.director = Hints(z);
            z.ringHint.color = new Color(0.8f, 0.55f, 1f);
            Exit(z, 75.8f, WG(0f, 80f, 3.2f), 3.2f);
            return z;
        }

        // ------------------------------------------------------------------ palier 4 : le sentier obscur (z 84 → 109)

        static PuzzleZone Palier4()
        {
            var z = Zone3<SentierObscur>("Sentier", 4, "Le sentier obscur",
                "Un sentier endormi au-dessus du vide, sous des aiguilles qui tombent : Caléa éveille le chemin, Caléon protège.", W(0f, 96f, 3.6f),
                Spawns("Palier4", gameplay, WG(-1.5f, 81f, 3.2f), WG(-0.5f, 81f, 3.2f), WG(0.5f, 81f, 3.2f), WG(1.5f, 81f, 3.2f)));
            var pts = new[] { (0f, 84f, 3.2f), (0f, 86.5f, 3.25f), (6f, 90.5f, 3.4f), (2f, 96.5f, 3.6f), (-4f, 102.5f, 3.8f), (0f, 109.5f, 4f), (0f, 112f, 4f) };
            z.route = pts.Select((p, i) => Empty($"Etape_{i}", z.transform, WG(p.Item1, p.Item2, p.Item3)).transform).ToArray();
            var falls = new[] { (3f, 88.5f, 3.33f, 0f), (4f, 93.5f, 3.5f, 2.3f), (-1f, 99.5f, 3.7f, 4.4f), (-2f, 106f, 3.9f, 1.2f) };
            z.needles = falls.Select((f, i) => Hazard("Aiguille_" + (i + 1), CaveHazard.Kind.Needle, z, z.transform, WG(f.Item1, f.Item2, f.Item3), f.Item4)).ToArray();
            Exit(z, 110.6f, WG(0f, 113.5f, 4f), 4f);
            return z;
        }

        // ------------------------------------------------------------------ palier 5 : le nid de la Lucioche (caverne z 108 → 150)

        static PuzzleZone Palier5(GameObject interGo)
        {
            var z = Zone3<NidLucioche>("NidLucioche", 5, "Le nid de la Lucioche",
                "On a volé sa lumière à la Lucioche, et elle attaque. Arrêtez-la sous le dôme, brisez les bons cocons et rendez-lui ses trois éclats.",
                W(0f, 127f, 4f), SpawnFromFbx(interGo, "SPAWN_Z3_", "Palier5"));
            var root = Empty("Lucioche", z.transform, W(0f, 118.5f, 8.8f));
            var creature = root.AddComponent<LuciocheDuNid>();
            creature.rig = root.AddComponent<LuciocheRig>();
            creature.niches = new[] { "Orange", "Bleu", "Vert", "Violet" }.Select(color =>
            {
                var niche = I("INT_Z3_Niche_" + color).position;
                return Empty("Niche_" + color, z.transform, WG(niche.x - Mathf.Sign(niche.x) * 0.9f, niche.z, 4f)).transform;
            }).ToArray();
            z.lucioche = creature;
            var spots = new[] { (-5.2f, 118.5f), (5.2f, 118.5f), (-5.4f, 127.5f), (5.4f, 127.5f), (-5f, 136.5f), (5f, 136.5f) };
            z.cocoons = spots.Select((p, i) =>
            {
                var at = WG(p.Item1, p.Item2, 4f);
                var c = Empty($"Cocon_{i / 2 + 1}_{(i % 2 == 0 ? "Gauche" : "Droit")}", z.transform, at).AddComponent<Cocoon>();
                c.shell = Piece("INT_A5_Cocon_Coque", c.transform, at, 47f * i);
                c.heart = Piece("INT_A5_Cocon_Coeur", c.transform, at);
                (c.body, c.obstacle) = Solid(c.gameObject, 1f, 1.8f);
                return c;
            }).ToArray();
            z.hint = Empty("Indice_Cocon", z.transform, W(0f, 118.5f, 5f)).AddComponent<RevealHint>();
            z.hint.color = Violet;
            var curtain = Empty("Rideau_De_Cristal", z.transform, WG(0f, 145.2f, 4f));
            Piece("INT_A5_Rideau", curtain.transform, curtain.transform.position);
            z.curtain = curtain.transform;
            var wall = Empty("Rideau_Solide", z.transform, curtain.transform.position);
            wall.layer = gameplayLayer;
            var box = wall.AddComponent<BoxCollider>();
            box.center = Vector3.up * 2f;
            box.size = new Vector3(25f, 6f, 1f);
            z.curtainBody = box;
            Exit(z, 146.4f, WG(0f, 148.3f, 4f), 4f);
            return z;
        }

        // ------------------------------------------------------------------ palier 6 : le pont vivant (abîme z 150 → 164)

        static PuzzleZone Palier6(GameObject interGo)
        {
            var z = Zone3<Palier6PontPierre>("PontVivant", 6, "Le pont vivant",
                "Caléane révèle le levier, Caléo remonte le pont, Caléa guette les jets de braise et Caléon protège la traversée.",
                W(0f, 157f, 4f), SpawnFromFbx(interGo, "SPAWN_Z4_", "Palier6"));
            var root = Empty("Pont_De_Pierre", z.transform, W(0f, 157f, 4f));
            var stone = I("INT_Z4_PontPierre");
            stone.position += Vector3.up * 12f;                     // pose levée : le pont redescend au fond au lancement, Caléo le remonte
            stone.SetParent(root.transform, true);
            var deck = Box("Tablier", root.transform, W(0f, 157f, 3.75f), new Vector3(3.4f, 0.5f, 15.6f), null, ground);
            Object.DestroyImmediate(deck.GetComponent<MeshRenderer>());
            var leverT = I("INT_Z4_LevierCristal");
            var leverRoot = Empty("Levier_Cristal", z.transform, WG(4.4f, 147.6f, 4f));
            leverRoot.layer = gameplayLayer;
            var lb = Bounds(leverT);
            leverT.SetParent(leverRoot.transform, true);
            leverT.position += leverRoot.transform.position - new Vector3(lb.center.x, lb.min.y, lb.center.z);
            var leverCol = leverRoot.AddComponent<BoxCollider>();
            leverCol.center = new Vector3(0f, 0.9f, 0f);
            leverCol.size = new Vector3(1.1f, 1.8f, 1.1f);
            var bridge = root.AddComponent<WinchBridge>();
            bridge.winch = leverCol;
            bridge.bridge = root.transform;
            bridge.deck = new[] { deck.GetComponent<Collider>() };
            bridge.slack = new Vector3(0f, -12f, 0f);
            bridge.riseTime = 2.6f;
            z.bridge = bridge;
            z.crossings = new Crossing[0];
            z.caleoStand = Empty("Place_Caleo", z.transform, WG(4.4f, 146.5f, 4f)).transform;
            z.waitPoint = Empty("Attente", z.transform, WG(-1.5f, 145.6f, 4f)).transform;
            var h = Empty("Indice_Levier", leverRoot.transform, leverRoot.transform.position + Vector3.up * 1.4f).AddComponent<RevealHint>();
            h.director = Hints(z);
            h.color = new Color(0.8f, 0.55f, 1f);
            h.glowRenderers = leverT.GetComponentsInChildren<Renderer>();
            z.leverHint = h;
            z.bridgeHead = Empty("Tete_De_Pont", z.transform, WG(0f, 148.4f, 4f)).transform;
            z.vents = new[] { (154.3f, 0f), (159.7f, 3f) }
                .Select((v, i) => Hazard("Event_" + (i + 1), CaveHazard.Kind.Geyser, z, root.transform, new Vector3(0f, 4.02f, v.Item1), v.Item2)).ToArray();
            Exit(z, 165.8f, WG(0f, 170.5f, 4f), 4f);
            return z;
        }

        // ------------------------------------------------------------------ final : fusion de lumière (plateau Ø 22 m, centre z 191)

        static PuzzleZone Final(GameObject interGo)
        {
            var z = Zone3<FusionLumiere>("FusionDeLumiere", 7, "Fusion de lumière",
                "Réunissez les quatre caméléons autour du cœur de lumière : chacun sur le socle de sa couleur.",
                W(0f, 191f, 4f), SpawnFromFbx(interGo, "SPAWN_Z5_", "Palier7"));
            z.staging = RainbowFinale.Staging.Cave;                     // mise en scène propre à la map (refonte)
            var heart = I("INT_Z5_Coeur");
            z.source = heart;
            z.sourceRenderers = heart.GetComponentsInChildren<Renderer>();
            var colored = ChameleoSetup.SaveMaterial("M_Coeur_Lumiere_Colore", new Color(0.48f, 0.78f, 1f), 0.9f);
            colored.EnableKeyword("_EMISSION");
            colored.SetColor("_EmissionColor", new Color(0.9f, 0.6f, 1.3f) * 0.35f);   // finition : un cœur coloré, pas un disque blanc saturé
            z.coloredMaterial = colored;
            string[] names = { "Orange", "Bleu", "Vert", "Violet" };
            Color[] colors = { Orange, Bleu, Vert, Violet };
            z.socles = new Transform[4];
            var lights = new List<Light>();
            for (int i = 0; i < 4; i++)
            {
                var socle = I("INT_Z5_Socle_" + names[i]);
                z.socles[i] = Empty("Place_" + names[i], z.transform, Niveau04Builder.G(socle.position.x, socle.position.z, 4.4f)).transform;
                lights.Add(Niveau03Builder.PointLight("Lumiere_Finale_" + names[i], z.transform, z.socles[i].position + Vector3.up * 2.5f, colors[i], 1.5f, 9f));
            }
            z.finaleLights = lights.ToArray();
            var rainbow = new GameObject("Arc_En_Ciel", typeof(MeshFilter), typeof(MeshRenderer));
            rainbow.transform.SetParent(z.transform);
            rainbow.transform.position = W(0f, 203f, 3f);
            rainbow.GetComponent<MeshFilter>().sharedMesh = SaveMesh(ProceduralMeshes.Rainbow(9f, 2f, 64), "Arc_En_Ciel_Grotte_Lumiere");
            string rainbowPath = GenDir + "/M_Arc_En_Ciel_Grotte_Lumiere.mat";
            AssetDatabase.DeleteAsset(rainbowPath);
            var rainbowMat = new Material(MaterialLibrary.VertexColor(true));
            AssetDatabase.CreateAsset(rainbowMat, rainbowPath);
            rainbow.GetComponent<MeshRenderer>().sharedMaterial = rainbowMat;
            rainbow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            z.rainbow = rainbow.transform;
            z.rainbowRise = 7f;
            z.colorVolume = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.name == "PostTraitement_Couleurs");
            return z;
        }
    }
}
