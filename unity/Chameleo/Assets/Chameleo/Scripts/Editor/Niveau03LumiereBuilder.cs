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
        const string Prefix = "niveau_03_refonte";                 // décor et éléments interactifs de la refonte 3D (texturés)
        const string ValidatedPrefix = "niveau_03_reprise";        // collisions et lumières validées de la reprise, inchangées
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
            var col = PlaceAt($"{ArtDir}/{ValidatedPrefix}_collisions.fbx");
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
                if (t.name.StartsWith("TRIGGER_") || t.name.StartsWith("PATH_") || t.name.StartsWith("PLACEHOLDER_") || t.name == "INT_Z3_TrajetPredateur"
                    || t.name == "INT_Z3_Alerte" || t.name == "INT_Z2_Stalactite_Accroche")
                    t.gameObject.SetActive(false);
            var noCollision = new[] { "COL_INT_Z1_PontCristal", "COL_INT_Z2_Stalactite", "COL_INT_Z2_Stalactite_Accroche", "COL_INT_Z3_Predateur",
                                      "COL_INT_Z3_Alerte", "COL_INT_Z3_TrajetPredateur", "COL_INT_Z4_PontPierre", "COL_INT_Z4_LevierCristal" };
            foreach (var t in cols.Values)
                if (t.name.StartsWith("COL_PLACEHOLDER_") || t.name.StartsWith("COL_TRIGGER_") || noCollision.Contains(t.name))
                    t.gameObject.SetActive(false);
            FinishEnvironment(env);
            Physics.SyncTransforms();
            var check = I("INT_Z1_Cristal_Violet");
            Debug.Log($"NIVEAU03L_AXES cristal violet {(check ? check.position.ToString() : "?")} (attendu ≈ (1.5, 0, 11.6))");

            SetupLighting3L();
            GraphicsBuilder.ReflectionProbe(level, new Vector3(0f, 2f, 100f), new Vector3(70f, 50f, 240f), GenDir + "/Reflets_Niveau03L.exr", 0.5f, env, interGo);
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
                else if (n == "M_Flaque") { m.SetFloat("_Smoothness", 0.96f); m.SetFloat("_Metallic", 0.2f); }
                else if (n.StartsWith("M_Sol_Grotte") || n == "M_Roche" || n == "M_Stalagmite" || n == "M_Caillou") m.SetFloat("_Smoothness", 0.14f);
                if (n == "M_Roche") m.SetColor("_BaseColor", new Color(0.2313725f, 0.2117647f, 0.3137254f));   // couleurs d'origine, valeurs absolues
                if (n == "M_Mousse") m.SetColor("_BaseColor", new Color(0.172549f, 0.2431372f, 0.290196f));
                else if (n == "M_Lumiere_Guide" || n == "M_Lumineux_Veine" || n == "M_Lumineux_Champignon")
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * (n == "M_Lumineux_Veine" ? 2.2f : 1.8f));
                }
                else if (n == "M_Pont_Cristal" || n == "M_Predateur" || n == "M_Rayon_Lumiere")
                {
                    var c = m.GetColor("_BaseColor");
                    c.a = n == "M_Pont_Cristal" ? 0.7f : n == "M_Predateur" ? 0.6f : 0.05f;     // rais : un voile, plus des pans blancs
                    m.SetColor("_BaseColor", c);
                    MaterialLibrary.MakeTransparent(m, false);
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", c * (n == "M_Predateur" ? 0.2f : n == "M_Rayon_Lumiere" ? 0.35f : 0.9f));
                }
                else if (n.StartsWith("M_Cristal_Sur"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * 0.7f);
                }
                EditorUtility.SetDirty(m);
            }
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
                var c = m.GetColor("_EmissionColor");
                if (c.maxColorComponent <= Strongest) continue;
                m.SetColor("_EmissionColor", c * (Strongest / c.maxColorComponent));
                EditorUtility.SetDirty(m);
            }
        }

        /// <summary>Repères au sol à l'entrée des épreuves : les pouvoirs attendus, dans l'ordre (mêmes pastilles que les maps 1 et 2).</summary>
        static void PlacePowerSigns(IEnumerable<PuzzleZone> zones)
        {
            var at = new Dictionary<int, Vector3> { [1] = WG(0f, 5.6f, 0f), [2] = WG(0f, 31f, 0f), [4] = WG(0f, 82.6f, 3.2f), [6] = WG(0.6f, 143.4f, 4f) };
            foreach (var zone in zones)
            {
                var steps = zone is IPowerRelay relay ? relay.RelaySteps : zone is ShelterCrossing ? new[] { CharacterId.Caleon } : null;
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

        static void SetupLighting3L()
        {
            var moon = ChameleoSetup.CreateSun(new Vector3(60f, -28f, 0f), 0.85f);
            moon.color = new Color(0.6f, 0.68f, 1f);
            moon.transform.SetParent(level);
            RenderSettings.sun = moon;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.44f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.26f, 0.27f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.06f, 0.1f);
            GraphicsBuilder.Fog(new Color(0.05f, 0.05f, 0.12f), 0.009f);    // l'abîme s'enfonce dans le noir bleuté
            var root = Empty("Lumieres_Grotte", level, Vector3.zero).transform;
            foreach (var l in ReadLights($"{ArtDir}/{ValidatedPrefix}_lumieres.json"))
            {
                if (l.type == "SUN") continue;
                Vector3 p = W(l.x, l.y, l.z);
                if (l.nom.StartsWith("LIGHT_Appoint")) Niveau03Builder.PointLight(l.nom, root, p, l.Color, 1.35f, 30f);          // appoints doux des salles
                else if (l.nom.StartsWith("LIGHT_Fond")) Niveau03Builder.PointLight(l.nom, root, p, l.Color, 3f, 22f);          // cristaux du fond
                else if (l.nom.Contains("Coeur")) Niveau03Builder.PointLight(l.nom, root, p, l.Color, 1.2f, 12f);
                else if (l.nom.Contains("Lanterne")) Niveau03Builder.PointLight(l.nom, root, p, l.Color, 1.6f, 7f);
                else Niveau03Builder.PointLight(l.nom, root, p, l.Color, 1.4f, 6.5f);
            }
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

        /// <summary>Plaque lumineuse posée devant un cristal du décor Blender : s'y tenir « tient » le cristal.</summary>
        static PressurePlate Plate(string name, Transform parent, Vector3 pos, Color color)
        {
            var root = Empty(name, parent, pos);
            var plate = root.AddComponent<PressurePlate>();
            plate.size = new Vector2(1.6f, 1.6f);
            plate.activeColor = color;
            Prim(PrimitiveType.Cylinder, "Socle", root.transform, pos + Vector3.up * 0.04f, new Vector3(1.8f, 0.04f, 1.8f), Mat("M_Dalle", new Color(0.4f, 0.4f, 0.48f)), 0, false);
            var top = Prim(PrimitiveType.Cylinder, "Dessus", root.transform, pos + Vector3.up * 0.09f, new Vector3(1.4f, 0.02f, 1.4f),
                           Niveau03Builder.Glow($"M3L_{name}", color * 0.6f, 0.35f), 0, false);
            plate.plateTop = top.transform;
            plate.glow = top.GetComponent<Renderer>();
            return plate;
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
                "Un seul cristal fait apparaître le pont au-dessus du gouffre : tenez-le pendant que les autres passent.",
                W(0f, 16f), SpawnFromFbx(interGo, "SPAWN_Z1_", "Palier1"));
            var decoys = new List<PressurePlate>();
            PressurePlate near = null;
            Renderer violet = null;
            foreach (var (color, tint) in new[] { ("Orange", Orange), ("Bleu", Bleu), ("Violet", Violet), ("Vert", Vert) })
            {
                var crystal = I("INT_Z1_Cristal_" + color);
                var plate = Plate("Plaque_" + color, z.transform, WG(crystal.position.x, crystal.position.z - 1.35f, 0f), tint);
                if (color == "Violet") { near = plate; violet = crystal.GetComponentInChildren<Renderer>(); }
                else decoys.Add(plate);
            }
            var relay = I("INT_Z1_CristalRelais");
            var far = Plate("Plaque_Relais", z.transform, WG(relay.position.x, relay.position.z - 1.35f, 0f), Violet);
            var root = Empty("Pont_De_Cristal", z.transform, W(0f, 17.5f));
            var bridgeMesh = I("INT_Z1_PontCristal");
            bridgeMesh.SetParent(root.transform, true);
            var deck = Box("Tablier", root.transform, W(0f, 17.5f, -0.25f), new Vector3(3.4f, 0.5f, 9.2f), null, ground);
            Object.DestroyImmediate(deck.GetComponent<MeshRenderer>());
            var ghost = Box("Pont_Fantome", root.transform, W(0f, 17.5f, -0.02f), new Vector3(3.2f, 0.03f, 8.6f), Niveau03Builder.Glow("M3L_Pont_Fantome", Violet, 0.4f, 0.12f), 0, false);
            var bridge = root.AddComponent<HeldBridge>();
            bridge.plates = new[] { near, far };
            bridge.colliders = new[] { deck.GetComponent<Collider>() };
            bridge.solid = bridgeMesh.GetComponentsInChildren<Renderer>();
            bridge.ghost = ghost;
            z.bridge = bridge;
            z.nearPlate = near;
            z.farPlate = far;
            z.decoys = decoys.ToArray();
            z.bridgeStart = Empty("Entree_Pont", z.transform, WG(0f, 13.3f, 0f)).transform;
            z.bridgeEnd = Empty("Sortie_Pont", z.transform, WG(0f, 21.7f, 0f)).transform;
            var h = Empty("Indice_Cristal_Violet", z.transform, near.transform.position + Vector3.up).AddComponent<RevealHint>();
            h.director = Hints(z);
            h.color = Violet;
            h.glowRenderers = new[] { violet, near.glow };
            Exit(z, 22.8f, WG(0f, 26.5f, 0f));
            return z;
        }

        // ------------------------------------------------------------------ palier 2 : le cristal bloquant (couloir z 40 → 47)

        static PuzzleZone Palier2()
        {
            var z = Zone3<Palier2CristalBloquant>("CristalBloquant", 2, "Le cristal bloquant",
                "Un amas de cristal ferme le couloir. Seul Caléo, le plus fort, peut le briser.", W(0f, 40f),
                Spawns("Palier2", gameplay, WG(-3f, 27.5f, 0f), WG(-1f, 27.5f, 0f), WG(1f, 27.5f, 0f), WG(3f, 27.5f, 0f)));
            var root = Empty("Cristal_Bloquant", z.transform, W(0f, 41.6f));
            root.layer = gameplayLayer;
            var visual = I("INT_Z1_CristalBloquant");
            var colT = C("COL_INT_Z1_CristalBloquant");
            var b = Bounds(visual);
            visual.SetParent(root.transform, true);
            var mc = colT.GetComponent<MeshCollider>();
            mc.convex = true;
            colT.SetParent(root.transform, true);
            var crystal = root.AddComponent<BreakableCrystal>();
            crystal.mainCollider = mc;
            crystal.color = Ambre;
            z.wall = crystal;
            Niveau03Builder.PointLight("Lueur_Cristal", z.transform, new Vector3(0f, 2.5f, b.min.z - 1.5f), Ambre, 2.2f, 8f);
            z.caleoStand = Empty("Place_Caleo", z.transform, WG(0f, b.min.z - 0.75f, 0f)).transform;
            z.waitPoint = Empty("Attente", z.transform, WG(0f, b.min.z - 4f, 0f)).transform;
            Exit(z, b.max.z + 1.2f, WG(0f, 49f, 0f));
            return z;
        }

        // ------------------------------------------------------------------ palier 3 : la stalactite (gouffre z 56 → 67) puis la corniche haute

        static PuzzleZone Palier3(GameObject interGo)
        {
            var z = Zone3<Palier3Stalactites>("Stalactite", 3, "La stalactite",
                "Hissez-vous à la langue de stalactite en stalactite au-dessus du gouffre. Le dernier anneau est caché dans le noir : Caléane le révèle.",
                W(0f, 63f), SpawnFromFbx(interGo, "SPAWN_Z2_", "Palier3"));
            // Gouffre de 11 m : un pilier de roche au milieu et deux tractions à la langue sous les stalactites (fiables pour tous,
            // bots compris) ; le balancement depuis ce bord butait contre l'arête de la corniche.
            var pillarTop = WG(0f, 61.5f, 0.3f);
            pillarTop.y = 0.3f;
            var pillar = Prim(PrimitiveType.Cylinder, "Pilier_Gouffre", z.transform, new Vector3(0f, -19.85f, 61.5f), new Vector3(2.6f, 20.15f, 2.6f),
                              Mat("M_Roche", new Color(0.23f, 0.21f, 0.31f)), ground, true);
            Niveau03Builder.Crystal("Cristaux_Pilier", pillar.transform, new Vector3(1.05f, 0.3f, 62.1f), Niveau03Builder.Glow("M3L_Cristal_Pilier", new Color(0.5f, 0.9f, 1f), 1.2f), 0.9f);
            var onPillar = Empty("Sommet_Pilier", z.transform, pillarTop).transform;
            var lowLanding = Empty("Reception_Corniche_Basse", z.transform, WG(0f, 68.7f, -0.6f)).transform;
            var toPillar = new Crossing
            {
                takeoff = Empty("Elan_Gouffre", z.transform, WG(0f, 55.75f, 0f)).transform, landing = onPillar, grapple = true,
                anchors = new[] { Niveau03Builder.Anchor("Accroche_Stalactite_1", z.transform, W(0f, 59.6f, 3.8f), TongueTargetKind.Grapple, Vector3.forward, onPillar, 4f) },
            };
            var fromPillar = new Crossing
            {
                takeoff = Empty("Elan_Pilier", z.transform, new Vector3(0f, 0.3f, 62.3f)).transform, landing = lowLanding, grapple = true,
                anchors = new[] { Niveau03Builder.Anchor("Accroche_Stalactite_2", z.transform, W(0f, 66.3f, 3.4f), TongueTargetKind.Grapple, Vector3.forward, lowLanding, 4f) },
            };
            var top = Empty("Arrivee_Corniche_Haute", z.transform, WG(0f, 74.3f, 3.2f)).transform;
            var hoist = new Crossing
            {
                takeoff = Empty("Pied_De_La_Paroi", z.transform, WG(0f, 70.9f, -0.6f)).transform,
                landing = top,
                grapple = true,
                anchors = new[] { Niveau03Builder.Anchor("Anneau_Corniche", z.transform, W(0f, 72.2f, 4.5f), TongueTargetKind.Grapple, Vector3.forward, top, 1.2f) },
            };
            z.crossings = new[] { toPillar, fromPillar, hoist };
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
                "Un sentier étroit au-dessus du vide, dans le noir : suivez les cristaux-guides.", W(0f, 96f, 3.6f),
                Spawns("Palier4", gameplay, WG(-1.5f, 81f, 3.2f), WG(-0.5f, 81f, 3.2f), WG(0.5f, 81f, 3.2f), WG(1.5f, 81f, 3.2f)));
            var pts = new[] { (0f, 84f, 3.2f), (0f, 86.5f, 3.25f), (6f, 90.5f, 3.4f), (2f, 96.5f, 3.6f), (-4f, 102.5f, 3.8f), (0f, 109.5f, 4f), (0f, 112f, 4f) };
            z.route = pts.Select((p, i) => Empty($"Etape_{i}", z.transform, WG(p.Item1, p.Item2, p.Item3)).transform).ToArray();
            Exit(z, 110.6f, WG(0f, 113.5f, 4f), 4f);
            return z;
        }

        // ------------------------------------------------------------------ palier 5 : la chose qui vit dans le noir (caverne z 108 → 150)

        static PuzzleZone Palier5(GameObject interGo)
        {
            var z = Zone3<ShelterCrossing>("ChoseDuNoir", 5, "La chose du noir",
                "Quelque chose rôde dans le noir. Avancez d'abri en abri et camouflez-vous contre les cristaux quand son ombre apparaît.",
                W(0f, 129f, 4f), SpawnFromFbx(interGo, "SPAWN_Z3_", "Palier5"));
            var shelters = new List<Transform>();
            foreach (var color in new[] { "Orange", "Bleu", "Vert", "Violet" })
            {
                var niche = I("INT_Z3_Niche_" + color);
                if (!niche) continue;
                float side = Mathf.Sign(niche.position.x);
                shelters.Add(Empty("Niche_" + color, z.transform, WG(niche.position.x - side * 0.9f, niche.position.z, 4f)).transform);
            }
            var extra = new[] { (-2.8f, 118.5f), (3.0f, 125f), (-3.0f, 131.5f), (2.6f, 140.5f) };
            var cluster = Niveau03Builder.Glow("M3L_Abri_Cristal", new Color(0.4f, 0.7f, 1f), 1.1f);
            for (int i = 0; i < extra.Length; i++)
            {
                var s = Empty($"Abri_{i + 1}", z.transform, WG(extra[i].Item1, extra[i].Item2, 4f)).transform;
                Niveau03Builder.Crystal("Amas", s, s.position + new Vector3(0.9f * Mathf.Sign(extra[i].Item1), 0f, 0.5f), cluster, 1.7f);
                Niveau03Builder.PointLight("Lueur", s, s.position + Vector3.up * 1.6f, new Color(0.35f, 0.65f, 1f), 1.4f, 4.5f);
                Prim(PrimitiveType.Cylinder, "Marque", s, s.position + Vector3.up * 0.02f, new Vector3(2.2f, 0.01f, 2.2f),
                     Niveau03Builder.Glow("M3L_Marque_Abri", new Color(0.35f, 0.65f, 1f), 0.5f, 0.3f), 0, false);
                shelters.Add(s);
            }
            z.predator = BuildCreature(z.transform, shelters.ToArray());
            z.predator.activeDuring = z;                                   // elle ne chasse que dans son palier : pas l'équipe qui attend au pont vivant
            Transform S(string n) => shelters.First(s => s.name == n);
            z.route = new[] { S("Abri_1"), S("Abri_2"), S("Abri_3"), S("Abri_4"), Empty("Sortie_Caverne", z.transform, WG(0f, 147.2f, 4f)).transform };
            Exit(z, 146.4f, WG(0f, 148.3f, 4f), 4f);
            return z;
        }

        static DivingPredator BuildCreature(Transform parent, Transform[] shelters)
        {
            var root = Empty("Chose_Du_Noir", parent, W(0f, 129f, 11f));
            var body = Empty("Corps", root.transform, root.transform.position).transform;
            var mesh = I("INT_Z3_Predateur");
            if (mesh)
            {
                var b = Bounds(mesh);
                mesh.SetParent(body, true);
                mesh.position += body.position - b.center;
                foreach (var r in mesh.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            Niveau03Builder.PointLight("Lueur_Yeux", body, body.position + Vector3.forward * 1.2f, new Color(1f, 0.3f, 0.3f), 1.2f, 3f);
            var p = root.AddComponent<DivingPredator>();
            p.body = body;
            p.areaCenter = W(0f, 129f, 4f);
            p.areaRadius = 21f;
            p.impactRadius = 2.3f;
            p.shelterRadius = 2.4f;
            p.shelters = shelters;
            p.period = 7.5f;
            p.warning = 1.9f;
            p.diveTime = 0.7f;
            p.phase = 2f;
            p.orbitRadius = 6f;
            p.dangerName = "La chose du noir";
            p.warningText = "La chose plonge !";
            p.defaultImpact = Empty("Impact_Par_Defaut", root.transform, WG(0f, 129f, 4f)).transform;
            return p;
        }

        // ------------------------------------------------------------------ palier 6 : le pont vivant (abîme z 150 → 164)

        static PuzzleZone Palier6(GameObject interGo)
        {
            var z = Zone3<Palier6PontPierre>("PontVivant", 6, "Le pont vivant",
                "Le pont de pierre dort au fond de l'abîme. Caléane révèle le levier de cristal caché dans le noir ; Caléo le tire et le pont remonte.",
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
            Exit(z, 165.8f, WG(0f, 170.5f, 4f), 4f);
            return z;
        }

        // ------------------------------------------------------------------ final : fusion de lumière (plateau Ø 22 m, centre z 191)

        static PuzzleZone Final(GameObject interGo)
        {
            var z = Zone3<RainbowFinale>("FusionDeLumiere", 7, "Fusion de lumière",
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
