using System.Collections.Generic;
using System.Linq;
using Chameleo.Level01;
using Chameleo.Level02;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Refonte coopérative de la map 2 (décembre 2026) : kit de modèles Blender (niveau_02_vivante_kit.fbx), pont englouti, rideau de
    /// cascade, lotus des quatre pouvoirs, embruns et repères au sol des pouvoirs.
    /// </summary>
    public static partial class Niveau02Builder
    {
        static readonly Color BridgeFlower = new Color(1f, 0.93f, 0.8f);
        const float BridgeFlowerSize = 1.35f, SlotDistance = 1.25f, LotusModelRadius = 1.6f;
        const float NappeInset = 1.95f, SignLift = 0.02f, FallAlpha = 0.85f, FallGlow = 0.2f;
        static GameObject kit;

        static void LoadKit()
        {
            kit = AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtDir}/{RefontePrefix}_kit.fbx");
            if (!kit) Debug.LogError("NIVEAU02_KIT kit coopératif introuvable");
        }

        /// <summary>Pose une pièce du kit. Les maillages Blender arrivent tournés de 180° : un demi-tour les remet dans l'axe du niveau.</summary>
        internal static GameObject Kit(string name, Transform parent, Vector3 pos, float yaw = 0f, float scale = 1f)
        {
            var source = kit ? kit.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.name == name) : null;
            if (!source)
            {
                Debug.LogError($"NIVEAU02_KIT pièce absente : {name}");
                return Empty(name, parent, pos);
            }
            var go = new GameObject("Modele_" + name.Substring(4), typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(pos, parent.rotation * Quaternion.Euler(0f, yaw + 180f, 0f));
            go.transform.localScale = Vector3.one * scale;
            go.layer = parent.gameObject.layer;
            go.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
            r.shadowCastingMode = r.sharedMaterials.Any(m => m && m.name.StartsWith("M_Cascade")) ? ShadowCastingMode.Off : ShadowCastingMode.On;
            return go;
        }

        /// <summary>Ponton : collision en boîte (dessus plat, sans accroc) et modèle de planches posé au ras.</summary>
        static void Dock(string name, string piece, Transform parent, Vector3 center, Vector3 size, Quaternion? rot = null)
        {
            var box = Box(name, parent, center, size, null, ground, true, rot);
            Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
            var model = Kit(piece, parent, center + (rot ?? Quaternion.identity) * (Vector3.up * (size.y * 0.5f + 0.01f)));
            model.transform.rotation = (rot ?? Quaternion.identity) * Quaternion.Euler(0f, 180f, 0f);
        }

        /// <summary>Filets d'écume : blanc léger, sans texture, sans ombre.</summary>
        static void FoamThreads()
        {
            if (!mats.TryGetValue("M_Filets_Ecume", out var m) || !m) return;
            MaterialLibrary.MakeTransparent(m, false);
            m.SetColor("_BaseColor", new Color(0.93f, 1f, 0.98f, 0.5f));
            EditorUtility.SetDirty(m);
        }

        /// <summary>Les cascades retrouvent leur couleur : leur lueur blanche à 90 % effaçait le bleu, le vert et le violet.</summary>
        static void ColouredFalls()
        {
            var falls = new Dictionary<string, Color>
            {
                ["M_Cascade"] = new Color(0.4f, 0.85f, 0.81f), ["M_Cascade_Bleue"] = new Color(0.41f, 0.6f, 1f), ["M_Cascade_Verte"] = new Color(0.36f, 0.87f, 0.55f),
                ["M_Cascade_Emeraude"] = new Color(0.32f, 0.76f, 0.59f), ["M_Cascade_Violette"] = new Color(0.69f, 0.5f, 1f),
            };
            foreach (var kv in falls)
            {
                if (!mats.TryGetValue(kv.Key, out var m) || !m) continue;
                m.SetColor("_BaseColor", new Color(kv.Value.r, kv.Value.g, kv.Value.b, FallAlpha));
                m.SetColor("_EmissionColor", kv.Value * FallGlow);
                EditorUtility.SetDirty(m);
            }
        }

        // ------------------------------------------------------------------ palier 1 : pont englouti

        static void SinkBridge(Palier1Nenuphars z, Transform pont)
        {
            var sunken = Empty("Pont_Englouti", z.transform, new Vector3(9f, -0.4f, 13.5f)).AddComponent<SunkenBridge>();
            sunken.bridge = pont;
            sunken.block = Empty("Passage_Ferme", sunken.transform, new Vector3(9f, 0.3f, 13.5f)).AddComponent<NavMeshObstacle>();
            sunken.block.shape = NavMeshObstacleShape.Box;
            sunken.block.size = new Vector3(3.4f, 2f, 7.4f);
            sunken.block.carving = true;
            sunken.flowers = new[] { new Vector2(4.2f, 6.9f), new Vector2(9.4f, 5.4f) }.Select((p, i) =>
            {
                var f = Empty("Fleur_Du_Pont_" + (i + 1), sunken.transform, OnGround(p.x, p.y, 0f) + Vector3.up * SignLift).AddComponent<PressureFlower>();
                f.color = BridgeFlower;                                        // ni orange, ni bleu, ni vert, ni violet : n'importe qui peut s'y poser
                f.transform.localScale = Vector3.one * BridgeFlowerSize;
                return f;
            }).ToArray();
            sunken.anchors = new[] { 7.75f, 10.25f }.Select((x, i) => Empty("Racine_Arrivee_" + (i + 1), sunken.transform, OnGround(x, 9.3f, 0f)).transform).ToArray();
            z.sunken = sunken;
            z.revealStand = Empty("Place_Du_Prisme", z.transform, OnGround(6.6f, 6.2f, 0f)).transform;
        }

        // ------------------------------------------------------------------ palier 2 : rideau de cascade

        static SprayCurtain Curtain(Transform parent, Vector3 foot)
        {
            var root = Empty("Rideau_Cascade", parent, foot + Vector3.up * 1.9f);
            Kit("KIT_Arche", root.transform, foot);
            var c = root.AddComponent<SprayCurtain>();
            c.left = Kit("KIT_Nappe_G", root.transform, foot + Vector3.left * NappeInset).transform;
            c.right = Kit("KIT_Nappe_D", root.transform, foot + Vector3.right * NappeInset).transform;
            return c;
        }

        // ------------------------------------------------------------------ palier 3 : bord du ravin

        /// <summary>Racine géante qui porte les lianes : plus haute que l'ancienne branche (elle barrait la chute à l'image) et enracinée sur les deux rives.</summary>
        static void PlaceRootArch(Transform parent)
        {
            // rangée avec les mécanismes, hors du décor que la caméra surveille : sans cela elle cachait l'équipe sur la rive d'arrivée
            MarkBigOccluders(Kit("KIT_Arche_Racine", parent, new Vector3(-0.75f, 13.9f, 68.5f)).transform);
            foreach (float x in new[] { -10.2f, 8.6f })
            {
                var foot = Empty("Pied_De_Racine", parent, new Vector3(x, 5.6f, 72.9f));
                foot.layer = ground;
                var cap = foot.AddComponent<CapsuleCollider>();
                cap.radius = 0.7f;
                cap.height = 4f;
            }
        }

        /// <summary>Le garde-corps de corde du bord ouest devient solide et suit la corniche jusqu'en bas de la montée : on n'y tombe plus en
        /// coupant le virage. L'élan vers les lianes reste ouvert.</summary>
        static void EdgeRail(Transform parent)
        {
            var rim = new[] { new Vector2(-3.4f, 57.2f), new Vector2(-5f, 57.8f), new Vector2(-6.8f, 57.9f),
                              // bord du pré, puis bord de la rampe : le sommet de colonne entre les deux, 1 m plus bas, piégeait qui y glissait
                              new Vector2(-6.6f, 55.1f), new Vector2(-7.2f, 56f), new Vector2(-7.7f, 56.8f), new Vector2(-8.2f, 57.5f),
                              new Vector2(-8.3f, 58.6f), new Vector2(-9.7f, 59.5f),
                              new Vector2(-9.4f, 61f), new Vector2(-7.6f, 61.5f), new Vector2(-6.5f, 62.4f), new Vector2(-6.2f, 65.8f) };
            var root = Empty("Garde_Corps_Solide", parent, Vector3.zero).transform;
            for (int i = 0; i + 1 < rim.Length; i++)
            {
                Vector3 a = new Vector3(rim[i].x, 2.2f, rim[i].y), b = new Vector3(rim[i + 1].x, 2.2f, rim[i + 1].y);
                var wall = Box("Corniche_" + i, root, (a + b) * 0.5f, new Vector3(0.2f, 6f, Vector3.Distance(a, b) + 0.15f), null, ground, true, Quaternion.LookRotation(b - a));
                Object.DestroyImmediate(wall.GetComponent<MeshRenderer>());
            }
            Ramps(root);
        }

        /// <summary>
        /// Jonctions de terrains : l'herbe y monte de 40 à 50 cm d'un coup, sans que cela se voie. Un joueur butait dessus, un bot y restait
        /// planté 12 s (24/12). Trois rampes invisibles : montée vers les lianes, bord gauche et bord droit du passage vers les serpents.
        /// </summary>
        static void Ramps(Transform root)
        {
            void Ramp(string name, Vector3 center, Vector3 size, Vector3 euler) =>
                Object.DestroyImmediate(Box(name, root, center, size, null, ground, true, Quaternion.Euler(euler)).GetComponent<MeshRenderer>());
            Ramp("Rampe_Passage_Est", new Vector3(12.72f, 4.244f, 81.7f), new Vector3(1.316f, 0.1f, 1.6f), new Vector3(0f, 0f, 24.2f));
            Ramp("Rampe_Lianes", new Vector3(-11.3f, 3.69f, 60.571f), new Vector3(1.9f, 0.1f, 1.32f), new Vector3(-24.6f, 0f, 0f));
            Ramp("Rampe_Passage_Droite", new Vector3(17.382f, 4.168f, 79.1f), new Vector3(1.181f, 0.1f, 2.4f), new Vector3(0f, 0f, -21.35f));
        }

        // ------------------------------------------------------------------ haut de la montée : fentes au pied de la montagne

        /// <summary>
        /// En haut de la montée, des fentes sans fond séparaient le chemin de la montagne : un joueur y glissait au moment où la paroi devient
        /// transparente, et restait coincé 15 m plus bas (24/12). Une colonne d'herbe bouche celle du chemin ; un bord invisible longe les autres.
        /// Une seconde colonne, inclinée comme la montée, bouche la fente du bas (14,4 ; 87,9) : en longeant le chemin par les touffes d'herbe,
        /// on y tombait et on n'en sortait plus en marchant (25/12, téléphone simulé bloqué une minute).
        /// </summary>
        static void SummitEdge(Transform parent)
        {
            foreach (var old in parent.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Haut_De_La_Montee").ToArray()) Object.DestroyImmediate(old.gameObject);
            var root = Empty("Haut_De_La_Montee", parent, Vector3.zero).transform;
            var model = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(m => m.name == "Z2_Colonne_0273");
            void Column(string name, float wide, float deep, Vector3 top, float slope, bool solid = true)
            {
                var plug = new GameObject(name + "_Du_Chemin", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider)) { layer = ground };   // sol : jamais estompé
                var stretch = Empty(name, root, Vector3.zero).transform;
                plug.transform.SetParent(stretch);
                plug.transform.rotation = model.transform.rotation;
                plug.transform.localScale = model.transform.lossyScale;
                plug.GetComponent<MeshFilter>().sharedMesh = plug.GetComponent<MeshCollider>().sharedMesh = model.sharedMesh;
                var look = plug.GetComponent<MeshRenderer>();
                look.sharedMaterials = model.GetComponent<MeshRenderer>().sharedMaterials;
                stretch.localScale = new Vector3(wide / look.bounds.size.x, 1f, deep / look.bounds.size.z);
                var b = look.bounds;
                stretch.position += top - new Vector3(b.center.x, b.max.y, b.center.z);
                stretch.RotateAround(top, Vector3.right, -slope);                  // même pente que le chemin : aucune marche où buter
                if (!solid) Object.DestroyImmediate(plug.GetComponent<MeshCollider>());
            }
            // sol lisse d'une pente à l'autre : les bords à facettes d'une colonne arrêtaient encore un joueur
            void Slope(string name, float x, Vector2 from, Vector2 to)
            {
                Vector3 a = new Vector3(x, from.y, from.x), b = new Vector3(x, to.y, to.x);
                var turn = Quaternion.LookRotation(b - a);
                var ramp = Box(name, root, (a + b) * 0.5f - turn * Vector3.up * 0.5f, new Vector3(2.3f, 1f, Vector3.Distance(a, b)), null, ground, true, turn);
                Object.DestroyImmediate(ramp.GetComponent<MeshRenderer>());
            }
            Column("Colonne", 5.8f, 7f, new Vector3(11.1f, 6.5f, 96.9f), 6f);
            Column("Colonne_Basse", 2.6f, 3.6f, new Vector3(14.05f, 4.74f, 85.5f), 25.6f, false);
            Column("Colonne_Basse_Haute", 2.6f, 3f, new Vector3(14.05f, 5.55f, 88f), 7.4f, false);
            Slope("Pente_Basse", 14.05f, new Vector2(84.1f, 4.1f), new Vector2(86.9f, 5.44f));
            Slope("Pente_Haute", 14.05f, new Vector2(86.9f, 5.44f), new Vector2(89.2f, 5.74f));
            Column("Colonne_Berge", 2.9f, 2.6f, new Vector3(10.9f, 6.83f, 99.3f), 7.9f, false);
            Slope("Pente_Berge", 10.9f, new Vector2(96.9f, 6.5f), new Vector2(100f, 6.93f));
            var rim = new[] { new Vector2(-6.2f, 101.2f), new Vector2(-4.2f, 100.6f), new Vector2(-2.6f, 100f), new Vector2(-1f, 99.5f), new Vector2(0.5f, 99.2f),
                              new Vector2(7.3f, 99.2f), new Vector2(9.7f, 99.4f), new Vector2(9.7f, 95.8f),
                              new Vector2(11f, 95.9f), new Vector2(12.3f, 96.15f), new Vector2(13.1f, 96f), new Vector2(13.65f, 95.7f), new Vector2(13.92f, 95.3f), new Vector2(14.02f, 94.8f),
                              new Vector2(13.97f, 94.2f), new Vector2(13.8f, 93.6f), new Vector2(13.5f, 92.6f),
                              new Vector2(13.6f, 91.5f), new Vector2(13.75f, 90.4f), new Vector2(14.1f, 89.6f), new Vector2(14.3f, 88.9f), new Vector2(13.3f, 88.2f) };
            for (int i = 0; i + 1 < rim.Length; i++)
            {
                Vector3 p = new Vector3(rim[i].x, 8f, rim[i].y), q = new Vector3(rim[i + 1].x, 8f, rim[i + 1].y);
                var wall = Box("Bord_" + i, root, (p + q) * 0.5f, new Vector3(0.2f, 6f, Vector3.Distance(p, q) + 0.15f), null, ground, true, Quaternion.LookRotation(q - p));
                Object.DestroyImmediate(wall.GetComponent<MeshRenderer>());
            }
        }

        /// <summary>
        /// Au pied des deux rampes d'herbe (vers le lotus, vers la Source), le pré s'arrête devant un creux de roche : en longeant la rampe
        /// au lieu de la prendre, on y tombait, entre la roche et le bord de l'image, pendant que l'équipe attendait en haut (01/01/2027).
        /// Un bord invisible longe ces deux creux.
        /// </summary>
        static void RampFeet(Transform parent)
        {
            foreach (var old in parent.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Pied_Des_Rampes").ToArray()) Object.DestroyImmediate(old.gameObject);
            var root = Empty("Pied_Des_Rampes", parent, Vector3.zero).transform;
            void Rim(string name, Vector3 a, Vector3 b)
            {
                var wall = Box(name, root, (a + b) * 0.5f, new Vector3(0.2f, 6f, Vector3.Distance(a, b)), null, ground, true, Quaternion.LookRotation(b - a));
                Object.DestroyImmediate(wall.GetComponent<MeshRenderer>());
            }
            Rim("Bord_Lotus", new Vector3(-6.3f, 9f, 135.5f), new Vector3(-2f, 9f, 135.3f));
            Rim("Bord_Source", new Vector3(11.6f, 12.5f, 200.55f), new Vector3(19f, 12.5f, 200.55f));
        }

        /// <summary>Pose les bords du pied des rampes dans la scène, sans reconstruire la map (menu ou -executeMethod Chameleo.EditorTools.Niveau02Builder.FenceRampFeet).</summary>
        [MenuItem("Chaméléo/Pied des rampes de la map 2")]
        public static void FenceRampFeet()
        {
            ground = LayerMask.NameToLayer(Layers.GroundName);
            var scene = EditorSceneManager.OpenScene(ScenePath);
            RampFeet(scene.GetRootGameObjects().Single(g => g.name == "Niveau02_ChutesEmeraude").transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("NIVEAU02_RAMPES posées");
        }

        /// <summary>L'arche de racine du palier 3 s'estompe devant les caméléons, sans reconstruire la map (menu ou -executeMethod Chameleo.EditorTools.Niveau02Builder.FadeRootArch).</summary>
        [MenuItem("Chaméléo/Estomper l'arche de racine de la map 2")]
        public static void FadeRootArch()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var arch = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Single(t => t.name == "Modele_Arche_Racine");
            if (MarkBigOccluders(arch) != 1) { Debug.LogError("NIVEAU02_ARCHE déjà faite ou refusée"); return; }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("NIVEAU02_ARCHE estompée");
        }

        /// <summary>Pose le haut de la montée dans la scène, sans reconstruire la map (menu ou -executeMethod Chameleo.EditorTools.Niveau02Builder.FillSummit).</summary>
        [MenuItem("Chaméléo/Haut de la montée de la map 2")]
        public static void FillSummit()
        {
            ground = LayerMask.NameToLayer(Layers.GroundName);
            var scene = EditorSceneManager.OpenScene(ScenePath);
            SummitEdge(scene.GetRootGameObjects().Single(g => g.name == "Niveau02_ChutesEmeraude").transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("NIVEAU02_MONTEE posée");
        }

        // ------------------------------------------------------------------ palier 6 : lotus

        static void DressLotus(Palier6NenupharCirculaire z)
        {
            foreach (var pad in new[] { z.padA, z.padB })
            {
                Object.DestroyImmediate(pad.Find("Feuille").gameObject);
                Kit("KIT_Nenuphar", pad, pad.position + Vector3.up * 0.04f, pad == z.padA ? 200f : 20f, z.padRadius);
            }
            // la feuille d'origine reste sous le lotus
            var rim = z.center.Find("Feuille");
            rim.localScale = new Vector3(rim.localScale.x * 1.07f, rim.localScale.y, rim.localScale.z * 1.07f);
            rim.position += Vector3.down * 0.05f;
            z.blossom = Kit("KIT_Lotus", z.center, z.center.position + Vector3.up * 0.04f, 0f, z.centerRadius / LotusModelRadius).transform;
            z.heart = Empty("Coeur_Du_Lotus", z.center, z.center.position + Vector3.up * 0.05f).AddComponent<LotusHeart>();
            var heart = Kit("KIT_Lotus_Coeur", z.heart.transform, z.heart.transform.position);
            z.heart.heart = heart.GetComponent<Renderer>();
            z.powerSteps = new[] { CharacterId.Caleo, CharacterId.Calea, CharacterId.Caleon, CharacterId.Caleane };
        }

        // ------------------------------------------------------------------ embruns et repères

        static void PlaceSprays()
        {
            var root = Empty("Embruns", level, Vector3.zero).transform;
            void Spray(string name, Vector3 at, Vector3 area, float scale)
            {
                var s = Empty(name, root, at).AddComponent<WaterfallSpray>();
                s.area = area;
                s.scale = scale;
            }
            foreach (float z in new[] { 13.6f, 27.3f, 40.3f }) Spray("Embruns_Source_" + z, new Vector3(-12.7f, 0f, z), new Vector3(1.6f, 0.4f, 3.4f), 0.5f);
            Spray("Embruns_Grande_Chute", new Vector3(-0.4f, -12.6f, 71.4f), new Vector3(8f, 1.4f, 2.4f), 1.5f);
            Spray("Embruns_Vasque", new Vector3(-0.4f, 1.5f, 77f), new Vector3(6f, 0.4f, 1f), 0.6f);
            Spray("Embruns_Chute_Finale", new Vector3(13f, -12.6f, 223f), new Vector3(4f, 1.2f, 3f), 1.2f);
            Spray("Embruns_Bassin", new Vector3(-3.9f, 6.6f, 127.2f), new Vector3(2.4f, 0.3f, 1.4f), 0.4f);
        }

        /// <summary>Repères au sol à l'entrée des épreuves : les pouvoirs attendus, dans l'ordre (mêmes pastilles que la map 1).</summary>
        static void PlacePowerSigns(IEnumerable<PuzzleZone> zones)
        {
            var at = new Dictionary<int, Vector2>
            {
                [1] = new Vector2(2.2f, 2.6f), [2] = new Vector2(3.6f, 19.2f),
                [5] = new Vector2(-13.8f, 121.2f), [6] = new Vector2(4.6f, 149.6f), [7] = new Vector2(28f, 157.4f),
            };
            foreach (var zone in zones)
            {
                if (!(zone is IPowerRelay relay) || !at.TryGetValue(zone.index, out var p)) continue;
                var sign = Empty("Repere_Pouvoirs_" + zone.index, zone.transform, OnGround(p.x, p.y, zone.checkpoint.points[0].position.y)).AddComponent<PowerFloorSign>();
                sign.zone = zone;
                sign.steps = relay.RelaySteps;
                Debug.Log($"NIVEAU02_REPERE palier {zone.index} : {string.Join(" → ", relay.RelaySteps)} à {sign.transform.position}");
            }
        }
    }
}
