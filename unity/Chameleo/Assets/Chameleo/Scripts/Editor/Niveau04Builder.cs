using System.Collections.Generic;
using System.Linq;
using Chameleo.Level02;
using Chameleo.Level04;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Construit la map 4 « La canopée » sur l'export Blender (décor, collisions, éléments interactifs) et la fiche du niveau
    /// (blender/levels/niveau_04_NOTES.md) : feuilles-couleurs et branche de Caléo, catapulte et accroche dans le vent, rôdeur des
    /// nuages et abris, pont de corde tendu au treuil, finale sur la souche monumentale. Repères : Logs/reperes_niveau04.txt.
    /// </summary>
    public static class Niveau04Builder
    {
        const string RefontePrefix = "niveau_04_refonte";      // exports de la refonte 3D (blender/exports/niveau_04_refonte)
        public const string ScenePath = ChameleoSetup.ScenesDir + "/Niveau04_Canopee.unity";
        const string OldScenePath = ChameleoSetup.ScenesDir + "/Archive_Niveau04_Canopee.unity";
        const string ArtDir = ChameleoSetup.Root + "/Art/Niveau04";
        const string GenDir = ArtDir + "/Genere";
        static Dictionary<string, Transform> inter, cols;

        /// <summary>L'ancienne map 4 (avant la refonte du 23/12/2026 : CanopeeVivanteBuilder), gardée sans menu ni appel. Elle s'enregistre à part.</summary>
        public static void BuildAncienne()
        {
            ground = LayerMask.NameToLayer(Layers.GroundName);
            gameplayLayer = LayerMask.NameToLayer(Layers.GameplayName);
            water = LayerMask.NameToLayer(Layers.WaterName);
            genDir = GenDir;
            ChameleoSetup.EnsureFolder(GenDir);
            PrepareImportersAt(ArtDir, "niveau_04");
            PrepareImportersAt(ArtDir, RefontePrefix);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            level = new GameObject("Niveau04_Canopee").transform;
            var env = PlaceAt($"{ArtDir}/{RefontePrefix}_environment.fbx");     // décor de la refonte 3D (îles, nuages, lianes, textures)
            var col = PlaceAt($"{ArtDir}/niveau_04_collisions.fbx");             // collisions validées, inchangées
            var interGo = PlaceAt($"{ArtDir}/{RefontePrefix}_interactive.fbx");
            SetupCollisions(col, false);
            CollectMaterials(env, interGo);
            var anim = new GameObject("Animations_Eau").transform;
            anim.SetParent(level);
            TuneMaterials(anim);
            inter = interGo.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            cols = col.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            foreach (var t in inter.Values)
                if (t.name.StartsWith("TRIGGER_") || t.name.StartsWith("PATH_") || t.name.StartsWith("PLACEHOLDER_") || t.name == "INT_Z3_TrajetRapace" || t.name == "INT_Z3_Alerte")
                    t.gameObject.SetActive(false);
            FinishEnvironment(env);
            TuneCanopy(env);
            CanopyPalette();
            GraphicsBuilder.Surfaces(mats.Values);                    // refonte : écorce, feuillage, bois et nuages texturés
            // arbres géants : estompés précisément par la caméra de groupe (Niveau02Builder.MarkBigOccluders, appelé par SetupCamera)
            Physics.SyncTransforms();
            TournageBuilder.Lighting("niveau_04", true);
            GraphicsBuilder.Fog(new Color(0.96f, 0.76f, 0.6f), 0.0035f);     // refonte : profondeur dorée, moins délavée au loin
            var post = Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.name == "PostTraitement");
            if (post) GraphicsBuilder.Atmosphere(post.sharedProfile, GraphicsBuilder.Canopy);
            GraphicsBuilder.ReflectionProbe(level, new Vector3(5f, 40f, 100f), new Vector3(120f, 80f, 280f), GenDir + "/Reflets_Niveau04.exr", 0.5f, env, interGo);
            var rig = SetupCamera(env.transform);
            rig.offset = new Vector3(0f, 11f, -10f);                  // sous les houppiers de la canopée
            AddAmbience(rig, AmbientParticles.Preset.Leaves);
            gameplay = new GameObject("Gameplay").transform;
            gameplay.SetParent(level);
            var zones = new List<PuzzleZone> { Palier1(interGo), Palier2(interGo), Palier3(interGo), Palier4(interGo), Final(interGo) };
            foreach (var v in new[] { "TRIGGER_Z1_Vide", "TRIGGER_Z2_Vide", "TRIGGER_Z4_Vide" })
                if (inter.TryGetValue(v, out var tv)) VoidAt(v, tv);
            var floorVoid = Empty("Vide_Sous_La_Canopee", gameplay, new Vector3(0f, 8f, 100f)).AddComponent<VoidVolume>();
            floorVoid.size = new Vector3(240f, 22f, 460f);
            var director = new GameObject("LevelDirector").AddComponent<LevelDirector>();
            director.levelTitle = "Map 4 — La canopée";
            director.nextScene = "Accueil";
            director.zones = zones.ToArray();
            director.coopSpread = 9f;                          // rayon coopératif : plateformes de la canopée
            director.startSpawn = SpawnFromFbx(interGo, "SPAWN_0", "Depart");
            director.ambience = Ambience.Canopy;
            new GameObject("HUD").AddComponent<HUD>();
            TrailSignsBuilder.Place(director.zones);
            BakeNavMesh(director.zones);
            SecretsBuilder.Place(director.zones);                     // trois éclats de couleur, dans des recoins atteignables
            SnapPointsToNavMesh();
            EnsureReachable((RainbowFinale)zones[zones.Count - 1]);
            EditorSceneManager.SaveScene(scene, OldScenePath);
            SaveNavMesh("NavMesh_Niveau04");
            Captures(rig, zones, "n4", new Vector3(70f, 110f, 40f), new Vector3(0f, 35f, 95f));
            EditorSceneManager.SaveScene(scene, OldScenePath);
            Debug.Log("NIVEAU04_BUILD_DONE");
        }

        /// <summary>
        /// Finition de décembre 2026 : nuages où l'on marche d'un blanc légèrement froid (ils se détachaient mal du ciel couchant, tout
        /// était pêche). Rayons et vent : voir Niveau02Builder.SoftenVeils (toutes les maps).
        /// </summary>
        /// <summary>Refonte (décembre 2026) : les deux nappes de brume au-dessus de la mer de nuages, allégées et sans lueur, laissent
        /// voir les nuages, les îles flottantes et la profondeur (le fond paraissait un aplat beige). Valeurs absolues.</summary>
        static void CanopyPalette()
        {
            if (mats.TryGetValue("M_Brume_Vallee", out var m) && m && m.HasProperty("_BaseColor"))
            {
                m.SetColor("_BaseColor", new Color(1f, 0.93f, 0.86f, 0.08f));
                m.SetColor("_EmissionColor", Color.black);
                EditorUtility.SetDirty(m);
            }
        }

        static void TuneCanopy(GameObject env)
        {
            var seen = new HashSet<Material>();
            foreach (var r in env.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (!m || !seen.Add(m) || !m.HasProperty("_BaseColor")) continue;
                    if (m.name == "M_Nuage")
                    {
                        m.SetColor("_BaseColor", new Color(0.95f, 0.95f, 1f));
                        m.SetColor("_EmissionColor", new Color(0.62f, 0.68f, 0.92f) * 0.32f);   // refonte : ombres lavande du ciel du soir
                    }
                    else continue;
                    EditorUtility.SetDirty(m);
                }
        }

        static Transform I(string name) => inter.TryGetValue(name, out var t) ? t : null;
        static Transform C(string name) => cols.TryGetValue(name, out var t) ? t : null;

        /// <summary>Point posé sur le sol réel (rayon lancé juste au-dessus de la hauteur attendue, pas depuis la canopée).</summary>
        internal static Vector3 G(float x, float z, float y)
        {
            float h = GroundY(x, z, y, y + 2.5f);
            return new Vector3(x, Mathf.Abs(h - y) > 2f ? y : h, z);   // un rayon tombé dans un tronc creux ne donne pas la hauteur du sol
        }

        /// <summary>Chaque place de la finale doit être reliée à pied au point de contrôle de la finale ; sinon on prend l'emplacement
        /// atteignable le plus proche autour du socle (une place inatteignable bloquait la cérémonie).</summary>
        internal static void EnsureReachable(RainbowFinale finale)
        {
            var path = new UnityEngine.AI.NavMeshPath();
            Vector3 from = finale.checkpoint.transform.position;
            if (!UnityEngine.AI.NavMesh.SamplePosition(from, out var start, 3f, UnityEngine.AI.NavMesh.AllAreas)) { Debug.LogWarning("NIVEAU04_FINALE départ hors NavMesh"); return; }
            bool Reach(Vector3 p) => UnityEngine.AI.NavMesh.SamplePosition(p, out var h, 0.6f, UnityEngine.AI.NavMesh.AllAreas)
                                     && UnityEngine.AI.NavMesh.CalculatePath(start.position, h.position, UnityEngine.AI.NavMesh.AllAreas, path)
                                     && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
            foreach (var place in finale.socles)
            {
                if (!place || Reach(place.position)) continue;
                Vector3 c = place.position, best = c;
                bool found = false;
                for (float r = 0.8f; r <= 4f && !found; r += 0.6f)
                    for (int a = 0; a < 16 && !found; a++)
                    {
                        Vector3 p = c + Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward * r;
                        if (UnityEngine.AI.NavMesh.SamplePosition(p, out var h, 0.6f, UnityEngine.AI.NavMesh.AllAreas) && Mathf.Abs(h.position.y - c.y) < 1f && Reach(h.position))
                        { best = h.position; found = true; }
                    }
                Debug.Log($"NIVEAU04_FINALE {place.name} inatteignable → {(found ? "déplacée en " + best : "AUCUNE place atteignable")}");
                if (found) place.position = best;
            }
        }

        /// <summary>Après le calcul du NavMesh : chaque point d'objectif (objet vide) est recalé sur la surface praticable la plus
        /// proche à la même hauteur — pas de cible dans une tige, un tronc ou un trou de plateforme.</summary>
        internal static void SnapPointsToNavMesh()
        {
            int moved = 0, missing = 0;
            foreach (var t in gameplay.GetComponentsInChildren<Transform>(true))
            {
                if (t.GetComponents<Component>().Length != 1 || t.childCount > 0 || t.name.StartsWith("Sortie")) continue;
                if (UnityEngine.AI.NavMesh.SamplePosition(t.position, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas) && Mathf.Abs(hit.position.y - t.position.y) < 2f)
                {
                    if ((hit.position - t.position).sqrMagnitude > 0.0025f) { t.position = hit.position; moved++; }
                }
                else missing++;
            }
            Debug.Log($"NIVEAU04_POINTS recalés {moved}, sans NavMesh proche {missing}");
        }

        internal static void VoidAt(string name, Transform t)
        {
            var r = t.GetComponent<Renderer>();
            var v = Empty(name.Replace("TRIGGER_", "Vide_"), gameplay, r ? r.bounds.center : t.position).AddComponent<VoidVolume>();
            v.size = r ? r.bounds.size : new Vector3(20f, 10f, 20f);
        }

        static T Zone4<T>(string name, int index, string title, string objective, Vector3 focus, GameObject interGo, string spawnPrefix) where T : PuzzleZone
        {
            var z = Zone<T>(name, index, title, objective);
            z.transform.position = focus;
            z.checkpoint = SpawnFromFbx(interGo, spawnPrefix, "Palier" + index);
            return z;
        }

        static void Exit(PuzzleZone z, float lineZ, Vector3 gather)
        {
            z.exitLine = Line("Sortie", z.transform, new Vector3(0f, gather.y, lineZ), Vector3.forward);
            z.exitPoint = Empty("Rassemblement", z.transform, gather).transform;
        }

        // ------------------------------------------------------------------ palier 1 : les feuilles-couleurs et la branche de Caléo

        static PuzzleZone Palier1(GameObject interGo)
        {
            var z = Zone4<Palier1Feuilles>("Feuilles", 1, GameText.Map4LeavesTitle,
                "Seules les feuilles vertes tiennent, les fanées cèdent : Caléane révèle la verte, Caléa repère les fanées. Au bout, Caléo abaisse la branche à la langue.",
                new Vector3(-2.4f, 31f, 20f), interGo, "SPAWN_0");
            var solid = new List<Transform>();
            var hints = z.gameObject.AddComponent<HintDirector>();
            hints.levelTimes = new[] { 0f, 25f, 50f };
            hints.levelFailures = new[] { 0, 1, 3 };
            foreach (var leaf in inter.Values.Where(t => t.name.StartsWith("INT_Z1_Feuille_")).OrderBy(t => t.name))
            {
                var r = leaf.GetComponent<Renderer>();
                bool isSolid = r && r.sharedMaterials.Any(m => m && m.name.StartsWith("M_Feuille_Sure"));
                var c = C("COL_" + leaf.name);
                if (isSolid)
                {
                    solid.Add(leaf);
                    var h = Empty("Indice_" + leaf.name, z.transform, leaf.position + Vector3.up).AddComponent<RevealHint>();
                    h.director = hints;
                    h.color = new Color(1f, 0.95f, 0.5f);
                    h.glowRenderers = new[] { r };
                    h.caption = "Celle-ci tient bon";
                    continue;
                }
                if (!c) continue;
                c.gameObject.AddComponent<UnsafeGround>();
                var f = c.gameObject.AddComponent<FragileLeaf>();
                f.surface = c.GetComponent<Collider>();
                f.visual = leaf;
                var d = Empty("Danger_" + leaf.name, z.transform, leaf.position + Vector3.up * 0.6f).AddComponent<DangerMarker>();
                d.label = "Feuille fanée";
            }
            z.solidLeaves = solid.OrderBy(t => t.position.z).ToArray();
            z.startTakeoff = Empty("Elan_Feuilles", z.transform, G(z.solidLeaves[0].position.x, 10.4f, 30f)).transform;
            var branchVisual = I("INT_Z1_BrancheFlexible");
            var branchCol = C("COL_INT_Z1_BrancheFlexible");
            if (branchCol) branchCol.SetParent(branchVisual, true);     // la collision suit la branche qui s'abaisse
            var branch = branchVisual.gameObject.AddComponent<BendableBranch>();
            Vector3 from = z.solidLeaves[z.solidLeaves.Length - 1].position + new Vector3(0f, 0.15f, 1.3f), to = G(-2.4f, 38.4f, 33f) + Vector3.up * 0.05f;
            var walk = Box("Passerelle_Branche", z.transform, (from + to) * 0.5f - Vector3.up * 0.15f, new Vector3(1.6f, 0.3f, Vector3.Distance(from, to) + 0.6f), null, ground, true, Quaternion.LookRotation(to - from));
            Object.DestroyImmediate(walk.GetComponent<MeshRenderer>());
            branch.walkway = walk.GetComponent<Collider>();
            branch.foliage = branchCol ? branchCol.GetComponentsInChildren<Collider>() : new Collider[0];
            branch.branch = branchVisual;
            branch.tip = I("INT_Z1_BrancheFlexible_Bout");
            branch.loweredRotation = I("INT_Z1_BrancheFlexible_Pliee").rotation;
            z.branch = branch;
            z.branchTop = Empty("Haut_De_La_Branche", z.transform, G(-2.4f, 40f, 33f)).transform;
            Exit(z, 38.6f, G(-3.5f, 42f, 33f));
            return z;
        }

        // ------------------------------------------------------------------ palier 2 : catapulte de Caléo et accroche dans le vent

        static PuzzleZone Palier2(GameObject interGo)
        {
            var z = Zone4<Palier2Cimes>("Cimes", 2, "De cime en cime",
                "Montez sur la branche-catapulte : la Force de Caléo vous propulse. Caléo traverse ensuite à la langue, entre deux rafales.",
                new Vector3(0f, 34f, 60f), interGo, "SPAWN_Z2_");
            var cata = I("INT_Z2_BrancheCatapulte");
            var catapult = cata.gameObject.AddComponent<Catapult>();
            var bed = Empty("Lit_Catapulte", cata, G(-1.5f, 55.6f, 33.3f));
            catapult.bed = bed.transform;
            catapult.arrival = I("INT_Z2_Catapulte_Arrivee");
            catapult.arm = cata;
            var lever = Box("Levier_Catapulte", z.transform, new Vector3(-1.5f, 33.6f, 52.9f), new Vector3(1.2f, 1.2f, 0.6f), null, gameplayLayer);
            Object.DestroyImmediate(lever.GetComponent<MeshRenderer>());
            catapult.lever = lever.GetComponent<Collider>();
            z.catapult = catapult;
            z.caleoStand = Empty("Place_Caleo", z.transform, G(-1.5f, 51.9f, 33f)).transform;
            z.bedPoint = bed.transform;
            z.takeoff = Line("Elan_Accroche", z.transform, G(-1.5f, 57.0f, 33.3f), Vector3.forward);   // bout de la branche-catapulte, une fois vide
            z.landing = Empty("Reception_T3", z.transform, G(1.5f, 67.8f, 36f)).transform;
            var ring = Empty("Accroche_Liane", z.transform, new Vector3(0.4f, 39.2f, 57.8f));
            var anchor = ring.AddComponent<TongueAnchor>();
            anchor.kind = TongueTargetKind.Grapple;
            anchor.swingDirection = Vector3.forward;
            anchor.landingPoint = z.landing;
            var liane = I("INT_Z2_Accroche_01");
            anchor.highlight = liane ? liane.GetComponent<Renderer>() : null;
            z.anchors = new[] { anchor };
            var gust = Empty("Rafale_Z2", z.transform, new Vector3(0.5f, 37f, 62.4f)).AddComponent<WindGust>();
            gust.size = new Vector3(16f, 10f, 8f);                    // le vent souffle au-dessus du vide, pas sur la catapulte
            gust.direction = Vector3.right;
            gust.period = 10f;
            gust.duration = 2.5f;
            z.gust = gust;
            Exit(z, 66.6f, G(3f, 72f, 36f));
            return z;
        }

        // ------------------------------------------------------------------ palier 3 : le rôdeur des nuages (abris)

        static PuzzleZone Palier3(GameObject interGo)
        {
            var z = Zone4<ShelterCrossing>("Rodeur", 3, "Le rôdeur des nuages",
                "Un rapace plonge sur les caméléons à découvert. Courez d'abri en abri et camouflez-vous dessous quand son ombre apparaît.",
                new Vector3(9f, 36f, 80f), interGo, "SPAWN_Z3_");
            // point d'abri à côté de la tige (sous le chapeau de la plante), du côté du centre de la plateforme
            var center = new Vector3(10f, 36f, 78f);
            var shelters = new[] { "INT_Z3_Refuge_01", "INT_Z3_Refuge_02", "INT_Z3_Refuge_03", "INT_Z3_Refuge_04" }.Select(n =>
            {
                Vector3 p0 = I(n).position, d = center - p0;
                d.y = 0f;
                Vector3 p1 = p0 + d.normalized * 1.6f;
                return Empty("Abri_" + n.Substring(n.Length - 2), z.transform, G(p1.x, p1.z, 36f)).transform;
            }).ToArray();
            var raptor = I("INT_Z3_Rapace");
            var root = Empty("Rodeur_Des_Nuages", z.transform, raptor.position);
            raptor.SetParent(root.transform, true);
            var p = root.AddComponent<DivingPredator>();
            p.body = raptor;
            p.areaCenter = G(10f, 78f, 36f);
            p.areaRadius = 16f;
            p.impactRadius = 2.3f;
            p.shelterRadius = 3f;
            p.shelters = shelters;
            p.period = 8f;
            p.warning = 1.8f;
            p.diveTime = 0.7f;
            p.phase = 3f;
            p.orbitRadius = 8f;
            p.dangerName = "Rôdeur des nuages";
            p.warningText = "Le rapace plonge !";
            p.defaultImpact = Empty("Impact_Par_Defaut", root.transform, G(12.2f, 79.5f, 36f)).transform;
            z.predator = p;
            var bridgeIn = Empty("Pont_Suspendu_Entree", z.transform, G(-0.4f, 90.8f, 36.5f)).transform;
            var t4 = Empty("Arrivee_T4", z.transform, G(-1.5f, 105.5f, 38f)).transform;
            z.route = shelters.Concat(new[] { bridgeIn, t4 }).ToArray();
            Exit(z, 104.6f, G(-3f, 108f, 38f));
            return z;
        }

        // ------------------------------------------------------------------ palier 4 : le pont de corde dans le vent

        static PuzzleZone Palier4(GameObject interGo)
        {
            var z = Zone4<Palier4PontVent>("PontVent", 4, "Le pont dans le vent",
                "Caléo tend le pont de corde au treuil. Traversez pendant l'accalmie — Caléa annonce les rafales, le bouclier de Caléon protège.",
                new Vector3(3f, 39f, 130f), interGo, "SPAWN_Z4_");
            var visual = I("INT_Z4_PontDeCorde");
            var root = Empty("Pont_De_Corde", gameplay, visual.position);
            visual.SetParent(root.transform, true);
            var deck = C("COL_INT_Z4_PontDeCorde");
            if (deck) deck.SetParent(root.transform, true);
            var winchBox = Box("Treuil_Prise", z.transform, new Vector3(-1.3f, 38.5f, 120.2f), new Vector3(2.4f, 1.5f, 0.6f), null, gameplayLayer);
            Object.DestroyImmediate(winchBox.GetComponent<MeshRenderer>());
            var bridge = root.AddComponent<WinchBridge>();
            bridge.winch = winchBox.GetComponent<Collider>();
            bridge.bridge = root.transform;
            bridge.deck = deck ? new[] { deck.GetComponent<Collider>() } : new Collider[0];
            bridge.slack = new Vector3(0f, -2.8f, 0f);
            z.bridge = bridge;
            z.caleoStand = Empty("Place_Caleo", z.transform, G(-1.3f, 119.2f, 38f)).transform;
            z.bridgeStart = Line("Entree_Pont", z.transform, G(0.6f, 119.4f, 38f), Vector3.forward);
            z.bridgePath = new[] { new Vector3(0.6f, 38f, 121f), new Vector3(3.2f, 38f, 130f), new Vector3(5.8f, 40f, 139.9f), G(6f, 145f, 40f) }
                .Select((q, i) => Empty("Pont_" + i, z.transform, q).transform).ToArray();
            var gust = Empty("Rafale_Z4", z.transform, new Vector3(3.2f, 42f, 130f)).AddComponent<WindGust>();
            gust.size = new Vector3(22f, 12f, 18f);
            gust.direction = Vector3.right;
            gust.period = 12f;                                        // accalmies de 9,5 s : le temps de traverser à quatre
            gust.duration = 2.5f;
            gust.phase = 4f;
            z.gust = gust;
            var stable = I("INT_Z4_AncrageStable");
            if (stable)
            {
                var h = Empty("Indice_Ancrage", z.transform, stable.position + Vector3.up).AddComponent<RevealHint>();
                h.color = new Color(1f, 0.85f, 0.4f);
                h.glowRenderers = new[] { stable.GetComponent<Renderer>() };
                h.caption = "L'ancrage qui tient";
            }
            Exit(z, 142.2f, G(6f, 147f, 40f));
            return z;
        }

        // ------------------------------------------------------------------ final : la souche monumentale

        static PuzzleZone Final(GameObject interGo)
        {
            var z = Zone<RainbowFinale>("SoucheMonumentale", 5, "Les couleurs de la canopée", "Réunissez les quatre caméléons sur la souche monumentale, chacun près du socle de sa couleur.");
            z.staging = RainbowFinale.Staging.Canopy;                     // mise en scène propre à la map (refonte)
            z.transform.position = new Vector3(0f, 48f, 190f);
            z.checkpoint = SpawnFromFbx(interGo, "SPAWN_Z5_", "Final");
            var src = I("INT_Z5_Source");
            z.source = src;
            z.sourceRenderers = src ? src.GetComponentsInChildren<Renderer>() : new Renderer[0];
            var colored = ChameleoSetup.SaveMaterial("M_Source_Coloree_Unity", new Color(0.42f, 0.82f, 1f), 0.9f);
            colored.EnableKeyword("_EMISSION");
            colored.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // sinon URP retire la lueur (voir Niveau01Builder.KeepGlowing)
            colored.SetColor("_EmissionColor", new Color(0.9f, 0.6f, 1.3f) * 0.35f);   // finition : un cœur coloré, pas un disque blanc saturé
            z.coloredMaterial = colored;
            string[] socles = { "INT_Z5_Socle_Orange", "INT_Z5_Socle_Bleu", "INT_Z5_Socle_Vert", "INT_Z5_Socle_Violet" };
            Color[] colors = { new Color(1f, 0.55f, 0.15f), new Color(0.25f, 0.55f, 1f), new Color(0.3f, 0.85f, 0.35f), new Color(0.66f, 0.38f, 0.98f) };
            z.socles = new Transform[4];
            var lights = new List<Light>();
            for (int i = 0; i < 4; i++)
            {
                var s = I(socles[i]);
                Vector3 toCenter = (z.transform.position - s.position);
                toCenter.y = 0f;
                Vector3 spot = s.position + toCenter.normalized * 1.4f;
                z.socles[i] = Empty("Place_" + socles[i].Substring(13), z.transform, G(spot.x, spot.z, 48f)).transform;
                var l = Empty("Lumiere_Finale_" + i, z.transform, s.position + Vector3.up * 2.5f).AddComponent<Light>();
                l.type = LightType.Point;
                l.color = colors[i];
                l.intensity = 1.5f;
                l.range = 9f;
                lights.Add(l);
            }
            z.finaleLights = lights.ToArray();
            var rainbow = new GameObject("Arc_En_Ciel", typeof(MeshFilter), typeof(MeshRenderer));
            rainbow.transform.SetParent(z.transform);
            rainbow.transform.position = z.transform.position + new Vector3(0f, -1f, 16f);
            rainbow.GetComponent<MeshFilter>().sharedMesh = SaveMesh(ProceduralMeshes.Rainbow(14f, 3f, 64), "Arc_En_Ciel_Canopee");
            string rainbowPath = GenDir + "/M_Arc_En_Ciel_Canopee.mat";
            AssetDatabase.DeleteAsset(rainbowPath);
            var rainbowMat = new Material(MaterialLibrary.VertexColor(true));
            AssetDatabase.CreateAsset(rainbowMat, rainbowPath);
            rainbow.GetComponent<MeshRenderer>().sharedMaterial = rainbowMat;
            rainbow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            z.rainbow = rainbow.transform;
            z.colorVolume = null;
            if (src) z.fusion = ArcEnCielBuilder.Build(z.transform, src.position);   // fin de la campagne : la jauge atteint 100 %, fusion, puis l'ombre de Venon
            return z;
        }
    }
}
