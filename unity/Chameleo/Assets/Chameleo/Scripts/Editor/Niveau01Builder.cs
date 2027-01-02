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
            PlaceFalls(env.GetComponentsInChildren<Transform>(true).Concat(level.GetComponentsInChildren<Transform>(true)).Distinct().ToList());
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
            TrailSignsBuilder.Place(director.zones, true);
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
                    c.a = 0.0225f;                                                   // adoucis de moitié (choix de Radouan, 02/01/2027) ; vus du dessus, les rais restent un voile, pas des colonnes
                    m.SetColor("_BaseColor", c);
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(1f, 0.92f, 0.72f) * 0.06f);
                    m.SetFloat("_Smoothness", 0f);
                }
                else if (kv.Key == "M_Brume_Vallee")
                {
                    // brume du ravin : voile bleu-vert de la couleur du brouillard, pas une nappe crème qui ressemble à un fond vide
                    m.SetColor("_BaseColor", new Color(0.66f, 0.82f, 0.8f, 0.035f));    // refonte : l'eau profonde se voit à travers
                    m.SetColor("_EmissionColor", Color.black);
                }
                else if (kv.Key == "M_Esprit") LarvaSkin(m);
                else if (kv.Key.StartsWith("M_Herbe") || kv.Key == "M_Terre_Chemin" || kv.Key == "M_Mousse") m.SetFloat("_Smoothness", 0.08f);
                else if (kv.Key.StartsWith("M_Fleur") || kv.Key == "M_Champignon_Rouge") m.SetFloat("_Smoothness", 0.3f);
                EditorUtility.SetDirty(m);
            }
            EauTurquoise.Poser(mats, false);
            foreach (var r in level.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterials.Any(x => x && x.name == "M_Brume_Rayon"))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    // celui du Gardien tombait entre la caméra et l'équipe : il voilait les caméléons et la combinaison à lire
                    if (r.name == "REP_Rai_Lumiere_05") r.transform.position = W(101f, 6.5f, -0.2f);
                }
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

        // ------------------------------------------------------------------ palier 1 : les pierres du ruisseau (ruisseau x −2 → 8,2)

        /// <summary>Palier 1 : roche beige des quatre pierres, rouge sombre des fissures, lueur crème de la révélation. Aucune n'est la couleur d'un caméléon.</summary>
        static readonly Color RockTint = new Color(0.74f, 0.69f, 0.6f), TrapCrack = new Color(0.42f, 0.015f, 0.04f), RockGlow = new Color(1f, 0.95f, 0.82f);

        /// <summary>Dessus des quatre pierres : la texture des pierres d'origine, avec la teinte de roche (nouveau matériau, les anciens ne changent pas).</summary>
        static Material RockTop()
        {
            var m = ChameleoSetup.SaveMaterial("M1_Pierre_Ruisseau", RockTint, 0.18f);
            if (mats.TryGetValue("M_Hex_Violet", out var source) && source) m.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
            EditorUtility.SetDirty(m);
            return m;
        }

        static PuzzleZone Palier1(GameObject interGo)
        {
            var z = Zone1<Palier1Couleurs>("Pierres", 1, "Les pierres du ruisseau",
                "Deux pierres sont intactes : elles tiennent pour tout le monde, et Caléane les révèle. Les deux pierres fissurées sont des pièges, que Caléa repère.",
                W(3f, 0f), interGo, "SPAWN_Z1_");
            var hints = Hints(z);
            var crackMat = ChameleoSetup.SaveMaterial("M1_Fissure_Piege", TrapCrack, 0.1f);
            var rock = RockTop();
            // demande de décembre 2026 : les quatre pierres ont la même teinte de roche, qui n'est la couleur d'aucun caméléon (une couleur
            // laissait croire à un ordre entre eux). Seules les deux pierres pièges sont fissurées ; elles cèdent dès qu'on s'y pose.
            SinkingPlatform Stone(string name, bool trap, int seed)
            {
                var vis = I("INT_Z1_Plateforme_" + name);
                var surface = C("COL_INT_Z1_Plateforme_" + name);
                if (rock)
                    foreach (var r in vis.GetComponentsInChildren<Renderer>())
                        r.sharedMaterials = r.sharedMaterials.Select(m => m && m.name.StartsWith("M_Hex_") && m.name != "M_Hex_Pierre" ? rock : m).ToArray();
                var p = vis.gameObject.AddComponent<SinkingPlatform>();
                p.surface = surface ? surface.GetComponent<Collider>() : null;
                p.visual = vis;
                p.trap = trap;
                p.color = RockGlow;
                if (trap)
                {
                    if (surface)
                    {
                        surface.gameObject.AddComponent<UnsafeGround>();
                        var b = surface.GetComponent<Collider>().bounds;
                        var cracks = SalleTemoinMeshes.Show("Fissures", vis, SalleTemoinMeshes.Cracks(seed, 1.15f, 0.17f, 1.55f, "Fissures_Piege_"), crackMat,
                                                            new Vector3(b.center.x, b.max.y + 0.03f, b.center.z), Quaternion.identity, Vector3.one);
                        cracks.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    }
                    var d = Empty("Danger_" + vis.name, z.transform, vis.position + Vector3.up * 0.6f).AddComponent<DangerMarker>();
                    d.label = "Pierre piège";
                    d.radius = 1.7f;
                }
                else Reveal(z, hints, vis, RockGlow, vis.GetComponentsInChildren<Renderer>());
                return p;
            }
            var first = Stone("Bleu", false, 0);
            var second = Stone("Orange", false, 0);
            Stone("Vert", true, 5).delay = 0f;
            Stone("Violet", true, 11).delay = 0f;
            z.path = new[] { first, second };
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

        const string LarvaTexturePath = ChameleoSetup.Root + "/Art/Niveau01_Foret/Genere/T_Larve_Esprit_A.png";

        /// <summary>
        /// Peau de la larve volante qui plonge sur les buissons (retour de l'équipe, 18/12/2026) : blanc opaque, texturé, bien visible
        /// pendant tout son vol et son piqué — avant, un violet transparent à 26 % qu'on distinguait à peine du feuillage.
        /// </summary>
        static void LarvaSkin(Material m)
        {
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", 1f);
            m.SetFloat("_DstBlend", 0f);
            if (m.HasProperty("_SrcBlendAlpha")) { m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", 0f); }
            m.SetFloat("_ZWrite", 1f);
            m.SetOverrideTag("RenderType", "Opaque");
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.DisableKeyword("_ALPHAMODULATE_ON");
            m.renderQueue = (int)RenderQueue.Geometry;
            m.SetShaderPassEnabled("DepthOnly", true);
            m.SetShaderPassEnabled("ShadowCaster", true);
            m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            m.SetTexture("_BaseMap", LarvaTexture());
            m.SetFloat("_Smoothness", 0.42f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", new Color(1f, 0.98f, 0.94f) * 0.16f);     // un léger éclat : blanche même à l'ombre des arbres
        }

        /// <summary>Texture de la larve : blanc nacré, anneaux de segments plus sombres et grain fin (générée, toujours la même).</summary>
        static Texture2D LarvaTexture()
        {
            if (!System.IO.File.Exists(LarvaTexturePath))
            {
                const int Size = 256, Segments = 8;
                var tex = new Texture2D(Size, Size, TextureFormat.RGB24, false);
                var random = new System.Random(18122026);
                var pixels = new Color[Size * Size];
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float v = (float)y / Size, u = (float)x / Size;
                        float ring = Mathf.Pow(0.5f + 0.5f * Mathf.Cos((v + 0.03f * Mathf.Sin(u * Mathf.PI * 2f)) * Mathf.PI * 2f * Segments), 10f);
                        float blotch = Mathf.PerlinNoise(u * 6f + 3.1f, v * 6f + 7.7f) - 0.5f;
                        float grain = (float)random.NextDouble() - 0.5f;
                        float k = 1f - 0.16f * ring + 0.05f * blotch + 0.025f * grain;
                        pixels[y * Size + x] = new Color(0.98f * k, 0.97f * k, 0.94f * k);
                    }
                tex.SetPixels(pixels);
                System.IO.File.WriteAllBytes(LarvaTexturePath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(LarvaTexturePath);
            }
            if (AssetImporter.GetAtPath(LarvaTexturePath) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Repeat || !ti.mipmapEnabled))
            {
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 4;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(LarvaTexturePath);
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
            // décembre 2026 : l'esprit prend l'apparence animée de la lucioche (couleurs, textures et vol d'origine) ; le maillage Blender
            // reste dans la scène, affiché seulement si le modèle manquait
            var look = body.gameObject.AddComponent<LuciocheModel>();
            look.size = 1.3f;                                              // environ 2 m d'envergure à l'écran (corps à l'échelle 1,6)
            look.fallback = mesh ? mesh.gameObject : null;
            p.keepBodyColors = true;                                       // couleurs du modèle : la menace se lit à la lueur, la traînée et le cercle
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
            // troisième levier rapproché de 1,5 m : les trois et leurs symboles au sol tiennent dans la même image (31/12/2026)
            foreach (var part in new[] { I("INT_Z4_Levier_03"), C("COL_INT_Z4_Levier_03") }) if (part) part.position += Vector3.back * 1.5f;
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

        // ------------------------------------------------------------------ palier 7 : le réveil du gardien (salle x 89 → 97, pont x 99,6 → 111,4)

        /// <summary>
        /// Un géant de pierre endormi ferme l'entrée du pont. Caléa trouve le mécanisme caché, Caléane en révèle les symboles, les
        /// quatre recopient la combinaison sur les dalles, Caléo pousse le bloc dans l'encoche : le géant se réveille et lance des
        /// rochers ; le dôme de Caléon les arrête, le géant s'apaise et s'écarte (voir <see cref="Palier5Gardien"/>).
        /// </summary>
        static PuzzleZone Palier5(GameObject interGo)
        {
            // refonte de décembre 2026 : une petite salle devant le pont (x 89 → 97), un géant de pierre endormi en ferme le passage
            var z = Zone1<Palier5Gardien>("ReveilGardien", 7, "Le réveil du gardien",
                "Un gardien de pierre endormi bloque le passage : trouvez comment le réveiller… et protégez-vous !", W(94.5f, 0.3f), interGo, "SPAWN_Z5_");
            Object.DestroyImmediate(z.checkpoint.gameObject);                // reprise dans la salle, pas au milieu du pont
            z.checkpoint = Spawns("Palier7", gameplay, WG(89.6f, -1.8f), WG(89.6f, -0.6f), WG(89.6f, 0.6f), WG(89.6f, 1.8f));
            z.coopSpreadBonus = 2f;                                          // dalles, bloc et abri : l'équipe s'écarte un peu

            // le géant, face à l'équipe et un peu à la caméra (on voit ses yeux), en travers de l'entrée du pont
            Vector3 face = new Vector3(0.7f, 0f, -0.7f).normalized;
            var giantGo = Empty("Gardien_De_Pierre", z.transform, WG(99.3f, 0f));
            giantGo.transform.rotation = Quaternion.LookRotation(face);
            giantGo.layer = gameplayLayer;
            var guardian = giantGo.AddComponent<StoneGuardian>();
            guardian.volley = 3;
            guardian.interval = 3.4f;
            guardian.chargeTime = 1.6f;
            guardian.wakeDelay = 0.3f;
            guardian.arcHeight = 2.2f;
            guardian.shotSize = 0.6f;
            guardian.sendToCheckpoint = false;                              // un rocher repousse, il ne renvoie pas au point de contrôle
            guardian.glow = new Color(1f, 0.3f, 0.12f);
            guardian.watchCenter = W(93.5f, 0.3f, 1f);
            guardian.watchSize = new Vector3(9f, 6f, 12f);                  // toute la salle
            guardian.eyes = new Renderer[0];
            var giant = giantGo.AddComponent<StoneGiant>();
            giant.guardian = guardian;
            giant.size = 1.1f;
            giant.calmSpot = WG(97.9f, 2.9f);                               // à genoux au bord du chemin, côté falaise
            giant.calmFacing = new Vector3(1f, 0f, -0.3f);
            giant.blockWall = Wall("Passage_Ferme", z.transform, giantGo.transform.position + Vector3.up * 1.8f, giantGo.transform.rotation, new Vector3(11f, 3.6f, 1.6f));
            giant.calmBody = Wall("Gardien_Ecarte", z.transform, giant.calmSpot + Vector3.up * 1.6f, Quaternion.LookRotation(giant.calmFacing), new Vector3(2.4f, 3.2f, 1.8f));
            z.giant = giant;
            z.guardian = guardian;

            // mécanisme : quatre dalles (énigme à quatre), un bloc dans sa rainure, l'encoche, la combinaison au-dessus du gardien
            var mech = Empty("Mecanisme_Du_Gardien", z.transform, WG(93.5f, 1.5f)).AddComponent<GuardianMechanism>();
            mech.giant = giant;
            mech.dials = new RuneDial[4];
            for (int i = 0; i < 4; i++)
            {
                var dial = Empty("Dalle_" + (i + 1), mech.transform, WG(90.9f + 1.6f * i, 0.5f)).AddComponent<RuneDial>();
                dial.rank = i + 1;
                dial.radius = 0.65f;
                mech.dials[i] = dial;
            }
            var blockGo = Empty("Bloc_Du_Mecanisme", mech.transform, WG(92f, 2.5f));
            blockGo.layer = gameplayLayer;
            var box = blockGo.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.5f, 0f);
            box.size = Vector3.one;
            mech.block = box;
            mech.socket = Empty("Encoche", mech.transform, WG(95f, 2.5f)).transform;
            mech.display = Empty("Combinaison", mech.transform, WG(97.2f, -0.3f) + Vector3.up * 4.4f).transform;
            z.mechanism = mech;

            z.scoutStand = Empty("Place_Vigilance", z.transform, WG(92.6f, -0.9f)).transform;
            z.revealStand = Empty("Place_Revelation", z.transform, WG(92.9f, -1.3f)).transform;
            z.pushStand = Empty("Place_Poussee", z.transform, WG(90.95f, 2.5f)).transform;
            z.shelter = Empty("Abri_Dome", z.transform, WG(92.2f, -1.2f)).transform;
            Exit(z, 111.9f, WG(114.2f, 0.8f));
            Debug.Log($"NIVEAU01_GARDIEN géant à {giantGo.transform.position}, dalles x {mech.dials[0].transform.position.z:0.0} → {mech.dials[3].transform.position.z:0.0}, bloc {blockGo.transform.position} → encoche {mech.socket.position}");

            // plus de présentation d'épreuve sur la map 1 (retour de la professeure, décembre 2026) : ce qu'il faut actionner prend
            // la couleur du caméléon utile, sans retenir caméra ni commandes.
            return z;
        }

        /// <summary>Volume solide invisible (calque gameplay, hors NavMesh).</summary>
        static BoxCollider Wall(string name, Transform parent, Vector3 center, Quaternion rotation, Vector3 size)
        {
            var go = Empty(name, parent, center);
            go.transform.rotation = rotation;
            go.layer = gameplayLayer;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            return box;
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
