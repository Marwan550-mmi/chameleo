using System.Collections.Generic;
using System.Linq;
using Chameleo.Level01;
using Chameleo.Level02;
using Chameleo.Level03;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Construit la map 1 « La grande forêt » sur l'export de la reprise Blender (blender/levels/niveau_01_reprise.blend,
    /// exports blender/exports/niveau_01_reprise) et la fiche « Découverte · Coopération » : pierres de couleur, branche et pont-levis,
    /// esprit de la forêt et buissons de camouflage, trois leviers et ravin, cœur de la forêt. Premier monde : chaque palier apprend
    /// un geste, expliqué par Caléa. Dans Blender la progression va vers +X ; ici le niveau est tourné pour aller vers +Z comme les
    /// autres maps (mêmes composants) : Blender (x, y, z) → Unity (−y, z, x). La caméra reste celle de la référence Blender, de côté.
    /// </summary>
    public static partial class Niveau01Builder
    {
        public const string SceneName = "Niveau01_GrandeForet";
        public const string ScenePath = ChameleoSetup.ScenesDir + "/" + SceneName + ".unity";
        const string ArtDir = ChameleoSetup.Root + "/Art/Niveau01_Foret";
        const string GenDir = ArtDir + "/Genere";
        const string Prefix = "niveau_01_refonte";                 // décor et éléments interactifs de la refonte 3D (texturés)
        const string ValidatedPrefix = "niveau_01_reprise";        // collisions et lumières validées de la reprise, inchangées
        static Dictionary<string, Transform> inter, cols;
        static GameObject[] reflectionRoots;
        static readonly Color Orange = new Color(1f, 0.55f, 0.15f), Bleu = new Color(0.25f, 0.55f, 1f), Vert = new Color(0.3f, 0.85f, 0.35f),
                              Violet = new Color(0.7f, 0.42f, 1f), Or = new Color(1f, 0.82f, 0.35f);

        static Vector3 W(float bx, float by, float bz = 0f) => new Vector3(-by, bz, bx);

        /// <summary>Décalage de la caméra de groupe : celui du Blender de référence, (0, −13, +15) côté Blender.</summary>
        internal static readonly Vector3 CameraOffset = W(0f, -13f, 15f);
        static Vector3 WG(float bx, float by, float level = 0f) => Niveau04Builder.G(-by, bx, level);

        [MenuItem("Chaméléo/3 a. Construire la map 1")]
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
            foreach (var go in new[] { env, col, interGo }) go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            SetupCollisions(col, false);
            CollectMaterials(env, interGo);
            var anim = new GameObject("Animations_Eau").transform;
            anim.SetParent(level);
            TuneMaterials(anim);
            TuneForest();
            ForestPalette();
            GraphicsBuilder.Surfaces(mats.Values);                    // refonte : roche, herbe, écorce, mousse texturées
            // L'eau de la map 1 reste celle de référence (TuneMaterials, versionnée sur GitHub) : pas de rides de détail ici.
            inter = interGo.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            cols = col.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            foreach (var t in inter.Values)
                if (t.name.StartsWith("TRIGGER_") || t.name.StartsWith("PATH_") || t.name.StartsWith("PLACEHOLDER_") || t.name == "INT_Z3_TrajetEsprit" || t.name == "INT_Z3_Alerte")
                    t.gameObject.SetActive(false);
            var noCollision = new[] { "COL_INT_Z2_Pont", "COL_INT_Z4_Pont", "COL_INT_Z2_Branche", "COL_INT_Z3_Esprit", "COL_INT_Z3_Alerte", "COL_INT_Z3_TrajetEsprit" };
            foreach (var t in cols.Values)
                if (t.name.StartsWith("COL_PLACEHOLDER_") || t.name.StartsWith("COL_TRIGGER_") || noCollision.Contains(t.name))
                    t.gameObject.SetActive(false);
            CollapseFootbridge(env);                                  // le gué invisible remplace la passerelle du ruisseau
            FinishEnvironment(env);
            PlaceStreams();                                           // ruisseaux colorés, sources et petites cascades (décor seul)
            Physics.SyncTransforms();
            reflectionRoots = new[] { env, interGo };
            var check = I("INT_Z1_Plateforme_Bleu");
            Debug.Log($"NIVEAU01_AXES pierre bleue {(check ? check.position.ToString() : "?")} (attendu ≈ (-1.8, 0, 0.8))");

            SetupLighting1();
            var rig = SetupCamera(env.transform);
            // la caméra de la référence Blender (« caméra de côté », niveau_01_NOTES.md) : le parcours défile de gauche à droite et le
            // décor (cascades, falaises, arbres) est composé et vérifié sans personnage masqué pour cet angle, pas dans l'axe du parcours
            rig.offset = CameraOffset;
            AddAmbience(rig, AmbientParticles.Preset.Pollen);
            gameplay = new GameObject("Gameplay").transform;
            gameplay.SetParent(level);
            Niveau03Builder.crystalMesh = SaveMesh(Niveau03Builder.CrystalMesh(), "Cristal_Prisme_M1");
            Niveau03Builder.coneMesh = SaveMesh(Niveau03Builder.ConeMesh(0.5f, 1f, 7), "Cone_M1");
            Niveau03Builder.ringMesh = SaveMesh(Torus(0.32f, 0.07f), "Anneau_Accroche_M1");

            // deux épreuves coopératives posées sur les passages obligés du parcours : le couloir après le ruisseau, le ruisseau avant les leviers
            var zones = new List<PuzzleZone> { Palier1(interGo), PorteRonces(), Palier2(interGo), Palier3(interGo), Gue(), Palier4(interGo), Palier5(interGo), Final(interGo) };
            Physics.SyncTransforms();
            BeaconLevers(zones);                                          // leviers balisés de lumière
            PlaceFloorSigns(zones);                                       // couleurs des pouvoirs attendus, au sol, à l'entrée des épreuves
            foreach (var v in new[] { "TRIGGER_Z1_Ruisseau", "TRIGGER_Z2_Vide", "TRIGGER_Z3_Ruisseau", "TRIGGER_Z4_Ravin", "TRIGGER_Z5_Gorge" })
                if (inter.TryGetValue(v, out var tv)) Niveau04Builder.VoidAt(v, tv);
            var floorVoid = Empty("Vide_Sous_La_Foret", gameplay, new Vector3(0f, -4.6f, 58f)).AddComponent<VoidVolume>();
            floorVoid.size = new Vector3(140f, 3f, 200f);
            var director = new GameObject("LevelDirector").AddComponent<LevelDirector>();
            director.levelTitle = "Map 1 — La grande forêt";
            director.nextScene = "Niveau02_ChutesEmeraude";
            director.zones = zones.ToArray();
            director.coopSpread = 9.5f;                          // rayon coopératif : plateaux étroits mais ouverts
            director.startSpawn = SpawnFromFbx(interGo, "SPAWN_0", "Depart");
            director.ambience = Ambience.Forest;
            new GameObject("HUD").AddComponent<HUD>();
            TrailSignsBuilder.Place(director.zones);
            BakeNavMesh(director.zones);
            SecretsBuilder.Place(director.zones);                     // trois éclats de couleur, dans des recoins atteignables
            Niveau04Builder.SnapPointsToNavMesh();
            Niveau04Builder.EnsureReachable((RainbowFinale)zones[zones.Count - 1]);
            KeepGlowing();
            EditorSceneManager.SaveScene(scene, ScenePath);
            SaveNavMesh("NavMesh_Niveau01");
            AssetDatabase.SaveAssets();
            // Reflets calculés en dernier, sur la scène et les matériaux enregistrés : un calcul fait en cours de construction a donné
            // une carte saturée (rouge à 65 504 sur des milliers de pixels) qui teintait toute la map en orangé.
            GraphicsBuilder.ReflectionProbe(level, W(58f, 0f, 2f), new Vector3(70f, 40f, 170f), GenDir + "/Reflets_Niveau01.exr", 0.6f, reflectionRoots);
            Captures(rig, zones, "n1", W(40f, -70f, 75f), W(60f, 0f, 0f));
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("NIVEAU01_BUILD_DONE");
        }

        /// <summary>Matériaux jamais modifiés par la reconstruction de la map 1 (liste des fichiers exclus des commits).</summary>
        static readonly string[] UntouchedMaterials =
            { "M_Eau", "M_Cascade", "M_Ecume", "M_Water", "M_Puddle", "M_Pont_Cristal", "M_Predateur", "M_Cone_Serpent", "M_Arc_En_Ciel" };

        /// <summary>
        /// Éléments lumineux de la map 1 (anneaux dorés de la langue, glyphes de la porte et de la roue, rune du gué, veines de lumière,
        /// bourgeons de ronce, yeux du gardien, cœur coloré) : toute couleur d'émission va avec le mot-clé _EMISSION et l'éclairage
        /// « émissif temps réel ». Un matériau neuf porte le drapeau « émission noire » : à la revalidation des matériaux, URP en
        /// déduisait l'absence d'émission et retirait le mot-clé — ces repères ne brillaient plus dans la build.
        /// </summary>
        static void KeepGlowing()
        {
            var done = new HashSet<Material>();
            var used = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).SelectMany(r => r.sharedMaterials)
                .Concat(Object.FindObjectsByType<RainbowFinale>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(f => f.coloredMaterial));
            foreach (var m in used)
                {
                    if (!m || !done.Add(m) || !m.HasProperty("_EmissionColor") || !AssetDatabase.Contains(m)) continue;
                    if (UntouchedMaterials.Any(p => m.name.StartsWith(p))) continue;
                    if (m.GetColor("_EmissionColor").maxColorComponent <= 0f) continue;
                    bool glowing = m.IsKeywordEnabled("_EMISSION") && (m.globalIlluminationFlags & MaterialGlobalIlluminationFlags.EmissiveIsBlack) == 0;
                    if (glowing) continue;
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    EditorUtility.SetDirty(m);
                    Debug.Log($"NIVEAU01_EMISSION {m.name} : lueur rétablie");
                }
        }

        static Transform I(string name) => inter.TryGetValue(name, out var t) ? t : null;
        static Transform C(string name) => cols.TryGetValue(name, out var t) ? t : null;

        // ------------------------------------------------------------------ matériaux et lumière

        /// <summary>
        /// Palette de la refonte (décembre 2026) : verts plus profonds et naturels (les textures ajoutent déjà la nuance), lit de
        /// rivière sombre sous l'eau de référence. Couleurs absolues : la reconstruction ne les décale jamais.
        /// </summary>
        static void ForestPalette()
        {
            var palette = new Dictionary<string, Color>
            {
                ["M_Herbe"] = new Color(0.42f, 0.67f, 0.28f), ["M_Herbe_Claire"] = new Color(0.54f, 0.75f, 0.33f),
                ["M_Herbe_Sombre"] = new Color(0.31f, 0.56f, 0.24f), ["M_Mousse"] = new Color(0.43f, 0.66f, 0.27f),
                ["M_Feuillage_C"] = new Color(0.48f, 0.71f, 0.25f), ["M_Fougere"] = new Color(0.27f, 0.6f, 0.27f),
                ["M_Lit_Riviere"] = new Color(0.05f, 0.15f, 0.17f),           // fond sombre : l'eau claire paraît profonde
            };
            foreach (var kv in palette)
                if (mats.TryGetValue(kv.Key, out var m) && m && m.HasProperty("_BaseColor"))
                {
                    m.SetColor("_BaseColor", kv.Value);
                    EditorUtility.SetDirty(m);
                }
        }

        /// <summary>Réglages propres à la forêt : rais de lumière très légers et lumineux, herbe mate.</summary>
        static void TuneForest()
        {
            foreach (var kv in mats.ToList())
            {
                var m = kv.Value;
                if (!m || !m.HasProperty("_BaseColor")) continue;
                if (kv.Key == "M_Brume_Rayon")
                {
                    var c = m.GetColor("_BaseColor");
                    c.a = 0.045f;                                                    // vus du dessus, les rais restent un voile, pas des colonnes
                    m.SetColor("_BaseColor", c);
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(1f, 0.92f, 0.72f) * 0.12f);
                    m.SetFloat("_Smoothness", 0f);
                }
                else if (kv.Key == "M_Brume_Vallee")
                {
                    // brume du ravin : voile bleu-vert de la couleur du brouillard, pas une nappe crème qui ressemble à un fond vide
                    m.SetColor("_BaseColor", new Color(0.66f, 0.82f, 0.8f, 0.035f));    // refonte : l'eau profonde se voit à travers
                    m.SetColor("_EmissionColor", Color.black);
                }
                else if (kv.Key == "M_Esprit")
                {
                    // l'esprit qui plonge reste lisible sans voiler les caméléons (finition de décembre 2026)
                    var c = m.GetColor("_BaseColor");
                    c.a = 0.26f;
                    m.SetColor("_BaseColor", c);
                    m.SetColor("_EmissionColor", new Color(0.61f, 0.36f, 1f) * 0.45f);
                }
                else if (kv.Key.StartsWith("M_Herbe") || kv.Key == "M_Terre_Chemin" || kv.Key == "M_Mousse") m.SetFloat("_Smoothness", 0.08f);
                else if (kv.Key.StartsWith("M_Fleur") || kv.Key == "M_Champignon_Rouge") m.SetFloat("_Smoothness", 0.3f);
                EditorUtility.SetDirty(m);
            }
            foreach (var r in level.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterials.Any(x => x && x.name == "M_Brume_Rayon")) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void SetupLighting1()
        {
            var sun = ChameleoSetup.CreateSun(new Vector3(41f, -32f, 0f), 1.6f);              // refonte : soleil plus franc, ombres qui creusent
            sun.color = new Color(1f, 0.92f, 0.78f);
            sun.transform.SetParent(level);
            var fill = new GameObject("Ciel", typeof(Light)).GetComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.6f, 0.75f, 1f);
            fill.intensity = 0.3f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(30f, 150f, 0f);
            fill.transform.SetParent(level);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.7f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.5f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.21f, 0.14f);
            GraphicsBuilder.Fog(new Color(0.72f, 0.85f, 0.8f), 0.0045f);   // profondeur : le lointain se fond dans l'air de la vallée
            string skyPath = GenDir + "/Ciel_Niveau01.mat";
            AssetDatabase.DeleteAsset(skyPath);
            var sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetColor("_SkyTint", new Color(0.5f, 0.74f, 0.84f));
            sky.SetColor("_GroundColor", new Color(0.36f, 0.48f, 0.38f));
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetFloat("_Exposure", 1.18f);
            AssetDatabase.CreateAsset(sky, skyPath);
            RenderSettings.skybox = sky;
            var volume = new GameObject("PostTraitement", typeof(Volume)).GetComponent<Volume>();
            volume.transform.SetParent(level);
            volume.isGlobal = true;
            volume.sharedProfile = Profile("PP_Niveau01", 0.75f, 16f, 4f, 0.22f, 6f);          // matin dans la forêt, verts tendres
            GraphicsBuilder.Atmosphere(volume.sharedProfile, GraphicsBuilder.Forest);            // ombres bleu-vert, lumières dorées
            var colors = new GameObject("PostTraitement_Couleurs", typeof(Volume)).GetComponent<Volume>();
            colors.transform.SetParent(level);
            colors.isGlobal = true;
            colors.priority = 1f;
            colors.weight = 0f;
            colors.sharedProfile = Profile("PP_Niveau01_Finale", 1.1f, 14f, 38f, 0.1f);
            var root = Empty("Lumieres_Lanternes", level, Vector3.zero).transform;
            foreach (var l in Niveau03LumiereBuilder.ReadLights($"{ArtDir}/{ValidatedPrefix}_lumieres.json"))
                if (l.type == "POINT" && l.nom.Contains("Lanterne"))
                    Niveau03Builder.PointLight(l.nom, root, W(l.x, l.y, l.z), l.Color, 1.4f, 7f);
        }

        // ------------------------------------------------------------------ outils

        static T Zone1<T>(string name, int index, string title, string objective, Vector3 focus, GameObject interGo, string spawnPrefix) where T : PuzzleZone
        {
            var z = Zone<T>(name, index, title, objective);
            z.transform.position = focus;
            z.checkpoint = SpawnFromFbx(interGo, spawnPrefix, "Palier" + index);
            return z;
        }

        static void Exit(PuzzleZone z, float lineBx, Vector3 gather)
        {
            z.exitLine = Line("Sortie", z.transform, W(lineBx, 0f), Vector3.forward);
            z.exitPoint = Empty("Rassemblement", z.transform, gather).transform;
        }

        static HintDirector Hints(PuzzleZone z)
        {
            var h = z.gameObject.AddComponent<HintDirector>();
            h.levelTimes = new[] { 0f, 30f, 60f };
            h.levelFailures = new[] { 0, 1, 3 };
            return h;
        }

        static RevealHint Reveal(PuzzleZone z, HintDirector director, Transform target, Color color, params Renderer[] glow)
        {
            var h = Empty("Indice_" + target.name, z.transform, target.position + Vector3.up * 1.2f).AddComponent<RevealHint>();
            h.director = director;
            h.color = color;
            h.glowRenderers = glow;
            return h;
        }

        /// <summary>Anneau doré (accroche de la langue), suspendu par une petite liane quand il pend d'une branche.</summary>
        static TongueAnchor Ring(string name, Transform parent, Vector3 pos, TongueTargetKind kind, Vector3 dir, Transform landing, float vine)
        {
            var a = Empty(name, parent, pos);
            var ring = new GameObject("Anneau", typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(a.transform, false);
            ring.GetComponent<MeshFilter>().sharedMesh = Niveau03Builder.ringMesh;
            ring.GetComponent<MeshRenderer>().sharedMaterial = Niveau03Builder.Glow("M1_Anneau_Dore", Or, 1.3f);
            ring.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up));
            if (vine > 0f)
                Prim(PrimitiveType.Cylinder, "Liane", a.transform, pos + Vector3.up * (0.3f + vine * 0.5f), new Vector3(0.07f, vine * 0.5f, 0.07f),
                     Mat("M_Tige", new Color(0.3f, 0.55f, 0.25f)), 0, false);
            var anchor = a.AddComponent<TongueAnchor>();
            anchor.kind = kind;
            anchor.swingDirection = dir;
            anchor.landingPoint = landing;
            anchor.highlight = ring.GetComponent<MeshRenderer>();
            return anchor;
        }

        /// <summary>Pont-levis : la pièce Blender pivote autour de sa charnière vers le début du palier ; un tablier invisible porte
        /// les caméléons une fois le pont abaissé. Le sens de rotation est choisi d'après la géométrie réelle.</summary>
        static Drawbridge MakeDrawbridge(PuzzleZone z, string interName, float fromBx, float toBx)
        {
            var leaf = I(interName);
            var up = leaf.rotation;
            var raised = Bounds(leaf);                                         // pont dressé : la pose de la référence Blender
            Vector3 best = new Vector3(-90f, 0f, 0f);
            float bestScore = float.MaxValue;
            foreach (var e in new[] { new Vector3(-90f, 0f, 0f), new Vector3(90f, 0f, 0f) })
            {
                leaf.rotation = Quaternion.Euler(e) * up;
                var b = Bounds(leaf);
                float score = Mathf.Abs(b.center.z - (fromBx + toBx) * 0.5f) + Mathf.Abs(b.center.y);
                if (score < bestScore) { bestScore = score; best = e; }
            }
            leaf.rotation = Quaternion.Euler(best) * up;
            var lowered = Bounds(leaf);
            leaf.rotation = up;
            // planches au ras de la charnière (Blender : x 33,84 → 34 sur le pont dressé) ; seules les cordes dépassent quand il est abaissé
            float top = leaf.position.y + 0.03f;
            Debug.Log($"NIVEAU01_PONT_LEVIS {interName} rotation {best} abaissé {lowered.center} / {lowered.size} (dessus {top:0.00})");
            var deckGo = new GameObject("Tablier_" + interName, typeof(BoxCollider));
            deckGo.layer = ground;
            deckGo.transform.SetParent(z.transform);
            deckGo.transform.position = new Vector3(lowered.center.x, top - 0.2f, (fromBx + toBx) * 0.5f);
            deckGo.GetComponent<BoxCollider>().size = new Vector3(Mathf.Max(2.4f, lowered.size.x * 0.9f), 0.4f, toBx - fromBx + 0.8f);
            var bridge = leaf.gameObject.AddComponent<Drawbridge>();
            bridge.leaf = leaf;
            bridge.lowerEuler = best;
            bridge.deck = deckGo.GetComponent<BoxCollider>();
            // dressé, le pont se tient au bord de la rive d'arrivée, en travers du sentier : un mur invisible à sa mesure (sans lui, on
            // le traversait), ôté dès qu'il bascule. Hors NavMesh : celui-ci reste celui du pont abaissé, que les bots empruntent ensuite.
            var blockGo = new GameObject("Pont_Dresse_" + interName, typeof(BoxCollider)) { layer = ground };
            blockGo.transform.SetParent(z.transform);
            blockGo.transform.position = raised.center;
            blockGo.GetComponent<BoxCollider>().size = raised.size;
            blockGo.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            bridge.raisedBlock = blockGo.GetComponent<BoxCollider>();
            return bridge;
        }

        static Bounds Bounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(t.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // ------------------------------------------------------------------ palier 1 : les pierres de couleur (ruisseau x −2 → 8,2)

        static PuzzleZone Palier1(GameObject interGo)
        {
            var z = Zone1<Palier1Couleurs>("Pierres", 1, "Les pierres de couleur",
                "Deux pierres de couleur tiennent : la violette, que Caléane révèle, puis l'orange, que Caléo stabilise. Les pierres nues et fissurées sont des pièges que Caléa repère.",
                W(3f, 0f), interGo, "SPAWN_Z1_");
            var hints = Hints(z);
            var crackMat = Mat("M1_Fissure_Pierre", CollapsingTile.CrackRest);
            // code couleur des pouvoirs (premier palier du jeu : on l'apprend ici) : la pierre révélée par Caléane est violette,
            // celle que Caléo stabilise orange. Les pièges sont colorés eux aussi, une violette et une orange (retour de la
            // professeure, décembre 2026 : garder une part de réflexion) : seules de fines fissures les trahissent, le prisme de
            // Caléane n'allume que les bonnes pierres et Caléa entoure les pièges de bleu. Un piège cède dès qu'on s'y pose.
            SinkingPlatform Stone(string name, string topMaterial, Color tint, bool trap, bool needsCaleo, int seed)
            {
                var vis = I("INT_Z1_Plateforme_" + name);
                var surface = C("COL_INT_Z1_Plateforme_" + name);
                if (mats.TryGetValue(topMaterial, out var top) && top)
                    foreach (var r in vis.GetComponentsInChildren<Renderer>())
                        r.sharedMaterials = r.sharedMaterials.Select(m => m && m.name.StartsWith("M_Hex_") && m.name != "M_Hex_Pierre" ? top : m).ToArray();
                var p = vis.gameObject.AddComponent<SinkingPlatform>();
                p.surface = surface ? surface.GetComponent<Collider>() : null;
                p.visual = vis;
                p.trap = trap;
                p.needsCaleo = needsCaleo;
                p.color = tint;
                if (trap)
                {
                    if (surface)
                    {
                        surface.gameObject.AddComponent<UnsafeGround>();
                        var b = surface.GetComponent<Collider>().bounds;
                        var cracks = SalleTemoinMeshes.Show("Fissures", vis, SalleTemoinMeshes.Cracks(seed, 1.15f), crackMat,
                                                            new Vector3(b.center.x, b.max.y + 0.03f, b.center.z), Quaternion.identity, Vector3.one);
                        cracks.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    }
                    var d = Empty("Danger_" + vis.name, z.transform, vis.position + Vector3.up * 0.6f).AddComponent<DangerMarker>();
                    d.label = "Pierre piège";
                    d.radius = 1.7f;
                }
                else Reveal(z, hints, vis, Color.Lerp(tint, Color.white, 0.35f), vis.GetComponentsInChildren<Renderer>());
                return p;
            }
            var first = Stone("Bleu", "M_Hex_Violet", Violet, false, false, 0);
            var orange = Stone("Orange", "M_Hex_Orange", Orange, false, true, 0);
            Stone("Vert", "M_Hex_Orange", Orange, true, false, 5).delay = 0f;
            Stone("Violet", "M_Hex_Violet", Violet, true, false, 11).delay = 0f;
            z.path = new[] { first, orange };
            z.startTakeoff = Empty("Elan_Pierres", z.transform, WG(-2.45f, 1.8f)).transform;
            z.landing = Empty("Rive_Arrivee", z.transform, WG(8.75f, 1.8f)).transform;
            Exit(z, 10.4f, WG(13f, 0f));
            return z;
        }

        // ------------------------------------------------------------------ palier 2 : la branche (trou x 30 → 34) et le pont-levis

        static PuzzleZone Palier2(GameObject interGo)
        {
            var z = Zone1<Palier2Branche>("Branche", 3, "La branche",
                "Un trou coupe le sentier : balancez-vous à la langue sous la branche, puis tirez le levier du pont-levis.",
                W(32f, 0f), interGo, "SPAWN_Z2_");
            // le pont-levis dressé se tient sur la rive d'arrivée, dans l'axe du sentier : le balancement le longe, il ne le traverse plus
            var swing = SideSwing(Bounds(I("INT_Z2_Pont")), I("INT_Z2_Branche"), WG(35.1f, 0f).z);
            var landing = Empty("Reception_Branche", z.transform, swing.landing).transform;
            z.crossings = new[]
            {
                new Crossing
                {
                    takeoff = Line("Elan_Branche", z.transform, swing.takeoff, swing.dir),
                    landing = landing,
                    anchors = new[] { Ring("Accroche_Branche", z.transform, swing.anchor, TongueTargetKind.Swing, swing.dir, null, 0.6f) },
                },
            };
            var lever = I("INT_Z2_Levier").gameObject.AddComponent<Lever>();
            lever.heavy = false;
            MoveBranchLever(lever);                                        // décembre 2026 : juste après le pont, côté caméra
            z.lever = lever;
            z.leverStand = Empty("Place_Levier", z.transform, WG(36.4f, -0.8f)).transform;  // levier à 2 m (langue : 6 m), au plus près du groupe : le cadre le tient
            z.bridge = MakeDrawbridge(z, "INT_Z2_Pont", 30f, 34f);
            z.bridgeStart = Empty("Debut_Pont", z.transform, WG(29.6f, 0f)).transform;
            z.bridgeEnd = Empty("Fin_Pont", z.transform, WG(34.3f, 0f)).transform;
            z.waitPoint = Empty("Attente", z.transform, WG(37.6f, -1.6f)).transform;
            Exit(z, 36.2f, WG(42f, 0f));
            return z;
        }

        /// <summary>
        /// Balancement de « La branche » le long du pont-levis dressé (2,7 m de large, 4,4 m de haut, sur la rive d'arrivée) : dans
        /// l'axe du sentier, le premier caméléon passait à travers. L'accroche glisse le long de la vraie branche (sa collision Blender),
        /// côté arbre, jusqu'à ce que la trajectoire accroche → arrivée longe le pont à au moins <paramref name="clearance"/> m (rayon d'un
        /// caméléon et une marge) ; l'élan est pris 2,5 m en arrière dans le même axe. Repli sur l'axe du sentier si rien ne convient.
        /// </summary>
        static (Vector3 takeoff, Vector3 anchor, Vector3 landing, Vector3 dir) SideSwing(Bounds leaf, Transform branch, float landingZ, float clearance = 0.6f)
        {
            var landing = Niveau04Builder.G(leaf.min.x - 1.5f, landingZ, 0f);
            for (float x = leaf.center.x; x >= leaf.min.x - 2f; x -= 0.1f)
            {
                if (!BranchUnderside(branch, x, out var under)) continue;
                var anchor = under - Vector3.up * 0.15f;                        // l'anneau pend juste sous l'écorce
                var flat = landing - anchor;
                flat.y = 0f;
                var dir = flat.normalized;
                float guardZ = leaf.min.z - clearance;                          // devant le pont ; au-delà, la trajectoire s'en écarte encore
                if (dir.z < 0.2f || anchor.z >= guardZ) continue;
                float margin = leaf.min.x - clearance - (anchor.x + dir.x * (guardZ - anchor.z) / dir.z);
                if (margin < 0f) continue;
                var takeoff = Niveau04Builder.G(anchor.x - dir.x * 2.5f, anchor.z - dir.z * 2.5f, 0f);
                Debug.Log($"NIVEAU01_BRANCHE accroche {anchor} élan {takeoff} arrivée {landing} : {clearance + margin:0.00} m entre la trajectoire et le pont dressé, {flat.magnitude:0.0} m de l'accroche à l'arrivée");
                return (takeoff, anchor, landing, dir);
            }
            Debug.LogError("NIVEAU01_BRANCHE aucune accroche de la branche ne contourne le pont dressé : balancement dans l'axe du sentier");
            return (WG(29.5f, 0f), W(32f, 0f, 4.7f), WG(35.8f, 0f), Vector3.forward);
        }

        /// <summary>Dessous de la branche à l'abscisse x, lu sur les sommets de son maillage (sa collision Blender n'est pas importée) :
        /// plus bas point en y, centre de la section en z.</summary>
        static bool BranchUnderside(Transform branch, float x, out Vector3 under)
        {
            under = default;
            if (!branch) return false;
            float minY = float.MaxValue, zSum = 0f;
            int n = 0;
            foreach (var mf in branch.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                var m = mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var w = m.MultiplyPoint3x4(v);
                    if (Mathf.Abs(w.x - x) > 0.15f) continue;
                    minY = Mathf.Min(minY, w.y);
                    zSum += w.z;
                    n++;
                }
            }
            if (n == 0) return false;
            under = new Vector3(x, minY, zSum / n);
            return true;
        }

        // ------------------------------------------------------------------ palier 3 : l'esprit de la forêt (clairière x 43 → 61)

        static PuzzleZone Palier3(GameObject interGo)
        {
            var z = Zone1<ShelterCrossing>("Esprit", 4, "L'esprit de la forêt",
                "Un esprit invisible plonge sur ce qui bouge : camouflez-vous dans les buissons de couleur quand son ombre apparaît.",
                W(51f, 0f), interGo, "SPAWN_Z3_");
            var shelters = new List<Transform>();
            foreach (var (color, tint) in new[] { ("Orange", Orange), ("Bleu", Bleu), ("Vert", Vert), ("Violet", Violet) })
            {
                var zoneT = I("INT_Z3_Zone_" + color);
                if (!zoneT) continue;
                // repère de gameplay masqué au rendu dans Blender (hide_render) : le massif de feuillage coloré et sa lueur suffisent,
                // plus de carré plat de couleur vive au sol
                foreach (var r in zoneT.GetComponentsInChildren<Renderer>()) r.enabled = false;
                var s = Empty("Abri_" + color, z.transform, Niveau04Builder.G(zoneT.position.x, zoneT.position.z, 0f)).transform;
                shelters.Add(s);
                Niveau03Builder.PointLight("Lueur_" + color, s, s.position + Vector3.up * 1.4f, tint, 0.9f, 4.5f);
            }
            AddBushes(z.transform, shelters);                              // un buisson par couleur de caméléon, et des buissons verts
            z.predator = BuildSpirit(z.transform, shelters.ToArray());
            z.predator.activeDuring = z;                                   // l'esprit ne chasse que dans sa clairière : pas au bord du gué
            Transform S(string color) => shelters.First(s => s.name == "Abri_" + color);
            z.route = new[] { S("Bleu"), S("Vert"), Empty("Sortie_Clairiere", z.transform, WG(59.4f, 0f)).transform };
            Exit(z, 58.8f, WG(59.4f, 0f));                          // rassemblement à 1,8 m du bord de la gorge : la passerelle est tombée
            return z;
        }

        static DivingPredator BuildSpirit(Transform parent, Transform[] shelters)
        {
            var root = Empty("Esprit_De_La_Foret", parent, W(51f, 0f, 9f));
            var body = Empty("Corps", root.transform, root.transform.position).transform;
            var mesh = I("INT_Z3_Esprit");
            if (mesh)
            {
                var b = Bounds(mesh);
                mesh.SetParent(body, true);
                mesh.position += body.position - b.center;
                foreach (var r in mesh.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            Niveau03Builder.PointLight("Lueur_Esprit", body, body.position, new Color(0.8f, 0.7f, 1f), 1.4f, 5f);
            var p = root.AddComponent<DivingPredator>();
            p.body = body;
            p.areaCenter = W(51f, 0f);
            p.areaRadius = 12f;
            p.impactRadius = 2.2f;
            p.shelterRadius = 2.5f;
            p.shelters = shelters;
            p.period = 9f;
            p.warning = 2.4f;
            p.diveTime = 0.7f;
            p.phase = 2.5f;
            p.orbitRadius = 5f;
            p.dangerName = "L'esprit de la forêt";
            p.warningText = "L'esprit plonge !";
            p.defaultImpact = Empty("Impact_Par_Defaut", root.transform, WG(51f, 0f)).transform;
            // retour de la professeure (décembre 2026) : trop peu visible, trop facile à éviter. Il tourne bas au-dessus de l'équipe,
            // plus gros, se met au-dessus de sa proie et la suit pendant l'alerte, en vert (le dôme de Caléon protège), cercle d'impact
            // au sol ; il plonge plus souvent et la cible n'est verrouillée qu'au dernier moment.
            body.localScale = Vector3.one * 1.6f;
            p.followTeam = true;
            p.hoverHeight = 4.2f;
            p.orbitRadius = 2.6f;
            p.homing = true;
            p.lockBefore = 0.45f;
            p.homingSpeed = 4.6f;
            p.threatColor = Vert;
            p.period = 7.5f;
            p.warning = 2.2f;
            p.impactRadius = 2.5f;
            return p;
        }

        // ------------------------------------------------------------------ palier 4 : les trois leviers (ravin x 76 → 81)

        static PuzzleZone Palier4(GameObject interGo)
        {
            var z = Zone1<Palier4Leviers>("Leviers", 6, "Les trois leviers",
                "Caléo se hisse à la langue de l'autre côté du ravin ; Caléane révèle les signes ; Caléo tire le levier qui porte celui du pont et le pont-levis s'abaisse.",
                W(80f, 0f), interGo, "SPAWN_Z4_");
            var hints = Hints(z);
            var top = Empty("Arrivee_Poteau", z.transform, WG(82.5f, 2.6f)).transform;
            Prim(PrimitiveType.Cylinder, "Poteau_Anneau", z.transform, W(81.15f, 2.6f, 1.1f), new Vector3(0.32f, 1.1f, 0.32f),
                 Mat("M_Bois_Sombre", new Color(0.35f, 0.24f, 0.14f)), ground, true);
            z.crossings = new[]
            {
                new Crossing
                {
                    takeoff = Empty("Elan_Ravin", z.transform, WG(75.85f, 2.6f)).transform,   // anneau à 5,6 m (portée de la langue : 6 m)
                    landing = top,
                    grapple = true,
                    anchors = new[] { Ring("Anneau_Poteau", z.transform, W(81.15f, 2.6f, 2.35f), TongueTargetKind.Grapple, Vector3.forward, top, 0f) },
                },
            };
            Lever MakeLever(string n, bool good)
            {
                var t = I(n);
                var l = t.gameObject.AddComponent<Lever>();
                l.heavy = true;
                // plus d'indice doré sur le bon levier : les couleurs du prisme de Caléane (Palier4Leviers) le remplacent
                return l;
            }
            z.good = MakeLever("INT_Z4_Levier_01", true);
            z.decoys = new[] { MakeLever("INT_Z4_Levier_02", false), MakeLever("INT_Z4_Levier_03", false) };
            z.caleoStand = Empty("Place_Caleo", z.transform, WG(82.15f, 2.2f)).transform;
            z.bridge = MakeDrawbridge(z, "INT_Z4_Pont", 76f, 81f);
            z.bridgeStart = Empty("Debut_Pont", z.transform, WG(75.6f, 0f)).transform;
            z.bridgeEnd = Empty("Fin_Pont", z.transform, WG(81.3f, 0f)).transform;
            z.waitPoint = Empty("Attente", z.transform, WG(73.6f, -1.2f)).transform;
            Exit(z, 84.2f, WG(92f, 0f));
            return z;
        }

        // ------------------------------------------------------------------ palier 5 : le gardien du pont (pont de planches x 99,6 → 111,4)

        /// <summary>
        /// Le menhir 07 du cercle (décor Blender, à droite de l'entrée de la clairière) est un gardien de pierre : il tire sur le pont
        /// de planches. Un barrage de pierres dressées ferme le bout du pont, une rune cachée y est gravée. Caléa repère le gardien,
        /// Caléon couvre la traversée, Caléane révèle la rune, Caléo la brise ; le gardien s'endort.
        /// </summary>
        static PuzzleZone Palier5(GameObject interGo)
        {
            var z = Zone1<Palier5Gardien>("GardienPont", 7, "Le gardien du pont",
                "Un gardien de pierre tire sur le pont : protégez-vous, trouvez la rune du barrage et brisez-la.", W(105.5f, 0f), interGo, "SPAWN_Z5_");
            var menhir = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Z5_Menhir_07");
            var mb = menhir ? Bounds(menhir) : new Bounds(W(113f, -4.9f, 1.3f), new Vector3(1.2f, 2.6f, 1.2f));
            var stone = menhir ? menhir.GetComponentInChildren<Renderer>().sharedMaterial : Mat("M_Menhir", new Color(0.55f, 0.55f, 0.52f));
            z.guardian = Guardian(z.transform, mb);
            // il attaque : il s'allume du vert de Caléon (c'est son dôme qui protège l'équipe), ses graines aussi
            z.guardian.glow = Vert;
            z.guardian.threatColor = Vert;
            z.guardian.body = menhir ? menhir.GetComponentsInChildren<Renderer>() : new Renderer[0];
            Debug.Log($"NIVEAU01_GARDIEN menhir {(menhir ? "Z5_Menhir_07" : "absent : position de secours")} à {mb.center} (hauteur {mb.size.y:0.0} m)");

            var foot = WG(110.0f, 0f);
            var root = Empty("Barrage_Du_Gardien", z.transform, foot);
            root.layer = gameplayLayer;
            var shards = new List<Renderer>();
            float[] heights = { 1.7f, 2.3f, 1.9f, 2.6f, 2.0f, 2.4f, 1.8f };
            for (int i = 0; i < heights.Length; i++)
            {
                float x = -1.5f + i * 0.5f, h = heights[i];
                var shard = Niveau03Builder.MeshAt("Pierre_" + (i + 1), root.transform, Niveau03Builder.crystalMesh, stone,
                    foot + new Vector3(x, h * 0.5f - 0.05f, (i % 2) * 0.18f), new Vector3(0.55f, h, 0.5f), Quaternion.Euler((i % 2 == 0 ? -6f : 5f), i * 37f, (x < 0f ? 8f : -8f)), gameplayLayer);
                shards.Add(shard.GetComponent<Renderer>());
            }
            var colGo = new GameObject("Collision", typeof(BoxCollider));
            colGo.layer = gameplayLayer;
            colGo.transform.SetParent(root.transform, false);
            var box = colGo.GetComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.3f, 0.05f);
            box.size = new Vector3(3.6f, 2.6f, 0.8f);
            var barrier = root.AddComponent<BreakableCrystal>();
            barrier.mainCollider = box;
            barrier.color = Orange;                                       // barrière de pierre à briser : la Force de Caléo (orange)
            barrier.strength = 1;
            barrier.locked = true;
            z.barrier = barrier;
            var rune = Empty("Rune_Du_Sommeil", root.transform, foot + new Vector3(0f, 1.25f, -0.55f)).AddComponent<SleepRune>();
            z.rune = rune;

            z.head = Empty("Tete_Du_Pont", z.transform, WG(98.6f, 0f)).transform;
            z.domeStand = Empty("Place_Dome", z.transform, WG(100.4f, 0f)).transform;
            z.revealStand = Empty("Place_Revelation", z.transform, WG(101.9f, 0f)).transform;
            z.caleonStand = Empty("Place_Caleon", z.transform, WG(108.0f, 0f)).transform;
            z.caleoStand = Empty("Place_Caleo", z.transform, WG(109.0f, 0f)).transform;
            Exit(z, 111.9f, WG(114.2f, 0.8f));

            // plus de présentation d'épreuve sur la map 1 (retour de la professeure, décembre 2026) : ce qu'il faut actionner prend
            // la couleur du caméléon utile, sans retenir caméra ni commandes.
            return z;
        }

        /// <summary>Gardien posé sur le menhir : yeux sur la face tournée vers le pont, bouche entre les yeux, zone de garde = le pont.</summary>
        static StoneGuardian Guardian(Transform parent, Bounds menhir)
        {
            var go = Empty("Gardien_De_Pierre", parent, new Vector3(menhir.center.x, menhir.min.y, menhir.center.z));
            Vector3 toBridge = W(105f, 0f) - go.transform.position;
            toBridge.y = 0f;
            toBridge.Normalize();
            go.transform.rotation = Quaternion.LookRotation(toBridge);
            float face = Mathf.Min(menhir.extents.x, menhir.extents.z) * 0.9f, eyeY = menhir.max.y - 0.6f;
            var eyeMat = Niveau03Builder.Glow("M1_Yeux_Gardien", new Color(1f, 0.16f, 0.12f), 0.3f);   // rouge d'ennemi : pas l'orange de Caléo
            var eyes = new Renderer[2];
            for (int i = 0; i < 2; i++)
            {
                var e = Prim(PrimitiveType.Sphere, "Oeil_" + (i + 1), go.transform, Vector3.zero, new Vector3(0.2f, 0.13f, 0.1f), eyeMat, 0, false);
                e.transform.localPosition = new Vector3(i == 0 ? -0.2f : 0.2f, eyeY - menhir.min.y, face);
                e.transform.localRotation = Quaternion.identity;
                e.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                eyes[i] = e.GetComponent<Renderer>();
            }
            var muzzle = Empty("Bouche", go.transform, go.transform.position).transform;
            muzzle.localPosition = new Vector3(0f, eyeY - menhir.min.y - 0.35f, face + 0.15f);
            var g = go.AddComponent<StoneGuardian>();
            g.muzzle = muzzle;
            g.eyes = eyes;
            g.sendToCheckpoint = true;
            g.watchCenter = W(106.1f, 0f, 0.8f);
            g.watchSize = new Vector3(6f, 6f, 12.6f);                     // le pont seul (x 99,8 → 112,4) : la tête du pont reste sûre
            return g;
        }

        // ------------------------------------------------------------------ final : le cœur de la forêt (clairière x 110 → 126)

        static PuzzleZone Final(GameObject interGo)
        {
            var z = Zone1<RainbowFinale>("Coeur", 8, "Le cœur de la forêt",
                "Réunissez-vous autour du cœur de la forêt : chacun sur le socle de sa couleur.", W(118f, 0f), interGo, "SPAWN_Z5_");
            Object.DestroyImmediate(z.checkpoint.gameObject);                // reprise dans la clairière, après le pont du gardien
            z.checkpoint = Spawns("Palier8", gameplay, WG(113.2f, -2.4f), WG(113.2f, -0.8f), WG(113.2f, 0.8f), WG(113.2f, 2.4f));
            z.staging = RainbowFinale.Staging.Forest;                     // mise en scène propre à la map (refonte)
            var heart = I("INT_Z5_Coeur");
            z.source = heart;
            z.sourceRenderers = heart.GetComponentsInChildren<Renderer>();
            var colored = ChameleoSetup.SaveMaterial("M_Coeur_Foret_Colore", new Color(0.55f, 0.95f, 0.45f), 0.9f);
            colored.EnableKeyword("_EMISSION");
            colored.SetColor("_EmissionColor", new Color(0.9f, 1.2f, 0.6f) * 0.35f);   // finition : un cœur coloré, pas un disque blanc saturé
            z.coloredMaterial = colored;
            string[] names = { "Orange", "Bleu", "Vert", "Violet" };
            Color[] colors = { Orange, Bleu, Vert, Violet };
            z.socles = new Transform[4];
            var lights = new List<Light>();
            for (int i = 0; i < 4; i++)
            {
                var socle = I("INT_Z5_Socle_" + names[i]);
                z.socles[i] = Empty("Place_" + names[i], z.transform, Niveau04Builder.G(socle.position.x, socle.position.z, 0.4f)).transform;
                lights.Add(Niveau03Builder.PointLight("Lumiere_Finale_" + names[i], z.transform, z.socles[i].position + Vector3.up * 2.4f, colors[i], 1.3f, 8f));
            }
            z.finaleLights = lights.ToArray();
            var rainbow = new GameObject("Arc_En_Ciel", typeof(MeshFilter), typeof(MeshRenderer));
            rainbow.transform.SetParent(z.transform);
            Vector3 away = -new Vector3(CameraOffset.x, 0f, CameraOffset.z).normalized;   // derrière le cœur, vu de la caméra de groupe
            rainbow.transform.SetPositionAndRotation(W(118f, 0f, -1f) + away * 11f, Quaternion.LookRotation(away));
            rainbow.GetComponent<MeshFilter>().sharedMesh = SaveMesh(ProceduralMeshes.Rainbow(9f, 2f, 64), "Arc_En_Ciel_Foret");
            string rainbowPath = GenDir + "/M_Arc_En_Ciel_Foret.mat";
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
