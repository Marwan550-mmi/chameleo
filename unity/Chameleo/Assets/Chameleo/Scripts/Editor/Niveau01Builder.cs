using System.Collections.Generic;
using System.Linq;
using Chameleo.Level01;
using Chameleo.Level02;
using Chameleo.Level03;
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
    /// autres maps (même caméra, mêmes composants) : Blender (x, y, z) → Unity (−y, z, x).
    /// </summary>
    public static class Niveau01Builder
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
            GraphicsBuilder.Water(env.transform, 4.5f);
            inter = interGo.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            cols = col.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            foreach (var t in inter.Values)
                if (t.name.StartsWith("TRIGGER_") || t.name.StartsWith("PATH_") || t.name.StartsWith("PLACEHOLDER_") || t.name == "INT_Z3_TrajetEsprit" || t.name == "INT_Z3_Alerte")
                    t.gameObject.SetActive(false);
            var noCollision = new[] { "COL_INT_Z2_Pont", "COL_INT_Z4_Pont", "COL_INT_Z2_Branche", "COL_INT_Z3_Esprit", "COL_INT_Z3_Alerte", "COL_INT_Z3_TrajetEsprit" };
            foreach (var t in cols.Values)
                if (t.name.StartsWith("COL_PLACEHOLDER_") || t.name.StartsWith("COL_TRIGGER_") || noCollision.Contains(t.name))
                    t.gameObject.SetActive(false);
            FinishEnvironment(env);
            Physics.SyncTransforms();
            reflectionRoots = new[] { env, interGo };
            var check = I("INT_Z1_Plateforme_Bleu");
            Debug.Log($"NIVEAU01_AXES pierre bleue {(check ? check.position.ToString() : "?")} (attendu ≈ (-1.8, 0, 0.8))");

            SetupLighting1();
            GraphicsBuilder.ReflectionProbe(level, W(58f, 0f, 2f), new Vector3(70f, 40f, 170f), GenDir + "/Reflets_Niveau01.exr", 0.6f, reflectionRoots);
            var rig = SetupCamera(env.transform);
            rig.offset = new Vector3(0f, 14f, -11.5f);
            AddAmbience(rig, AmbientParticles.Preset.Pollen);
            gameplay = new GameObject("Gameplay").transform;
            gameplay.SetParent(level);
            Niveau03Builder.crystalMesh = SaveMesh(Niveau03Builder.CrystalMesh(), "Cristal_Prisme_M1");
            Niveau03Builder.coneMesh = SaveMesh(Niveau03Builder.ConeMesh(0.5f, 1f, 7), "Cone_M1");
            Niveau03Builder.ringMesh = SaveMesh(Torus(0.32f, 0.07f), "Anneau_Accroche_M1");

            var zones = new List<PuzzleZone> { Palier1(interGo), Palier2(interGo), Palier3(interGo), Palier4(interGo), Final(interGo) };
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
            EditorSceneManager.SaveScene(scene, ScenePath);
            SaveNavMesh("NavMesh_Niveau01");
            Captures(rig, zones, "n1", W(40f, -70f, 75f), W(60f, 0f, 0f));
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("NIVEAU01_BUILD_DONE");
        }

        static Transform I(string name) => inter.TryGetValue(name, out var t) ? t : null;
        static Transform C(string name) => cols.TryGetValue(name, out var t) ? t : null;

        // ------------------------------------------------------------------ matériaux et lumière

        /// <summary>
        /// Palette de la refonte (décembre 2026) : verts plus profonds et naturels (les textures ajoutent déjà la nuance), eau
        /// sarcelle profonde qui laisse voir les reflets. Couleurs absolues : la reconstruction ne les décale jamais.
        /// </summary>
        static void ForestPalette()
        {
            var palette = new Dictionary<string, Color>
            {
                ["M_Herbe"] = new Color(0.42f, 0.67f, 0.28f), ["M_Herbe_Claire"] = new Color(0.54f, 0.75f, 0.33f),
                ["M_Herbe_Sombre"] = new Color(0.31f, 0.56f, 0.24f), ["M_Mousse"] = new Color(0.43f, 0.66f, 0.27f),
                ["M_Feuillage_C"] = new Color(0.48f, 0.71f, 0.25f), ["M_Fougere"] = new Color(0.27f, 0.6f, 0.27f),
                ["M_Eau_Riviere"] = new Color(0.1f, 0.4f, 0.47f, 0.86f),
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
        static Drawbridge MakeDrawbridge(PuzzleZone z, string interName, float fromBx, float toBx, string message)
        {
            var leaf = I(interName);
            var up = leaf.rotation;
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
            bridge.message = message;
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
                "Quatre pierres de couleur au-dessus du ruisseau : seules la bleue puis l'orange tiennent. Caléo stabilise l'orange.",
                W(3f, 0f), interGo, "SPAWN_Z1_");
            var hints = Hints(z);
            SinkingPlatform Stone(string color, Color tint, bool trap, bool needsCaleo)
            {
                var vis = I("INT_Z1_Plateforme_" + color);
                var surface = C("COL_INT_Z1_Plateforme_" + color);
                var p = vis.gameObject.AddComponent<SinkingPlatform>();
                p.surface = surface ? surface.GetComponent<Collider>() : null;
                p.visual = vis;
                p.trap = trap;
                p.needsCaleo = needsCaleo;
                p.color = tint;
                if (trap)
                {
                    if (surface) surface.gameObject.AddComponent<UnsafeGround>();
                    var d = Empty("Danger_" + vis.name, z.transform, vis.position + Vector3.up * 0.6f).AddComponent<DangerMarker>();
                    d.label = "Pierre piège";
                    d.radius = 1.7f;
                }
                else Reveal(z, hints, vis, Color.Lerp(tint, Color.white, 0.35f), vis.GetComponentsInChildren<Renderer>());
                return p;
            }
            var blue = Stone("Bleu", Bleu, false, false);
            var orange = Stone("Orange", Orange, false, true);
            Stone("Vert", Vert, true, false);
            Stone("Violet", Violet, true, false);
            z.path = new[] { blue, orange };
            z.startTakeoff = Empty("Elan_Pierres", z.transform, WG(-2.45f, 1.8f)).transform;
            z.landing = Empty("Rive_Arrivee", z.transform, WG(8.75f, 1.8f)).transform;
            Exit(z, 10.4f, WG(13f, 0f));
            return z;
        }

        // ------------------------------------------------------------------ palier 2 : la branche (trou x 30 → 34) et le pont-levis

        static PuzzleZone Palier2(GameObject interGo)
        {
            var z = Zone1<Palier2Branche>("Branche", 2, "La branche",
                "Un trou coupe le sentier : balancez-vous à la langue sous la branche, puis tirez le levier du pont-levis.",
                W(32f, 0f), interGo, "SPAWN_Z2_");
            var landing = Empty("Reception_Branche", z.transform, WG(35.8f, 0f)).transform;
            z.crossings = new[]
            {
                new Crossing
                {
                    takeoff = Line("Elan_Branche", z.transform, WG(29.5f, 0f), Vector3.forward),
                    landing = landing,
                    anchors = new[] { Ring("Accroche_Branche", z.transform, W(32f, 0f, 4.7f), TongueTargetKind.Swing, Vector3.forward, null, 0.6f) },
                },
            };
            var lever = I("INT_Z2_Levier").gameObject.AddComponent<Lever>();
            lever.heavy = false;
            z.lever = lever;
            z.leverStand = Empty("Place_Levier", z.transform, WG(38.6f, 2.0f)).transform;
            z.bridge = MakeDrawbridge(z, "INT_Z2_Pont", 30f, 34f, "Le pont-levis s'abaisse : tout le monde peut passer !");
            z.bridgeStart = Empty("Debut_Pont", z.transform, WG(29.6f, 0f)).transform;
            z.bridgeEnd = Empty("Fin_Pont", z.transform, WG(34.3f, 0f)).transform;
            z.waitPoint = Empty("Attente", z.transform, WG(37.6f, -1.6f)).transform;
            Exit(z, 36.2f, WG(42f, 0f));
            return z;
        }

        // ------------------------------------------------------------------ palier 3 : l'esprit de la forêt (clairière x 43 → 61)

        static PuzzleZone Palier3(GameObject interGo)
        {
            var z = Zone1<ShelterCrossing>("Esprit", 3, "L'esprit de la forêt",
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
            z.predator = BuildSpirit(z.transform, shelters.ToArray());
            Transform S(string color) => shelters.First(s => s.name == "Abri_" + color);
            z.route = new[] { S("Bleu"), S("Vert"), Empty("Sortie_Clairiere", z.transform, WG(60.3f, 0f)).transform };
            Exit(z, 59.6f, WG(66.8f, 0f));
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
            return p;
        }

        // ------------------------------------------------------------------ palier 4 : les trois leviers (ravin x 76 → 81)

        static PuzzleZone Palier4(GameObject interGo)
        {
            var z = Zone1<Palier4Leviers>("Leviers", 4, "Les trois leviers",
                "Caléo se hisse à la langue de l'autre côté du ravin ; Caléane révèle le bon levier ; Caléo le tire et le pont-levis s'abaisse.",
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
                if (good) Reveal(z, hints, t, Or, t.GetComponentsInChildren<Renderer>());
                return l;
            }
            z.good = MakeLever("INT_Z4_Levier_01", true);
            z.decoys = new[] { MakeLever("INT_Z4_Levier_02", false), MakeLever("INT_Z4_Levier_03", false) };
            z.caleoStand = Empty("Place_Caleo", z.transform, WG(82.15f, 2.2f)).transform;
            z.bridge = MakeDrawbridge(z, "INT_Z4_Pont", 76f, 81f, "Caléo a trouvé le bon levier : le pont-levis s'abaisse !");
            z.bridgeStart = Empty("Debut_Pont", z.transform, WG(75.6f, 0f)).transform;
            z.bridgeEnd = Empty("Fin_Pont", z.transform, WG(81.3f, 0f)).transform;
            z.waitPoint = Empty("Attente", z.transform, WG(73.6f, -1.2f)).transform;
            Exit(z, 84.2f, WG(92f, 0f));
            return z;
        }

        // ------------------------------------------------------------------ final : le cœur de la forêt (clairière x 110 → 126)

        static PuzzleZone Final(GameObject interGo)
        {
            var z = Zone1<RainbowFinale>("Coeur", 5, "Le cœur de la forêt",
                "Réunissez-vous autour du cœur de la forêt : chacun sur le socle de sa couleur.", W(118f, 0f), interGo, "SPAWN_Z5_");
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
            rainbow.transform.position = W(129f, 0f, -1f);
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
