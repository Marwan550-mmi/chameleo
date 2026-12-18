using System.Collections.Generic;
using System.Linq;
using Chameleo.Level01;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Lisibilité de la map 1 (décembre 2026) : levier du premier pont rapproché, leviers balisés de lumière, buissons de camouflage
    /// colorés et verts dans la clairière de l'esprit, repères au sol aux couleurs des pouvoirs attendus à l'entrée de chaque épreuve.
    /// </summary>
    public static partial class Niveau01Builder
    {
        // ------------------------------------------------------------------ levier du premier pont (« La branche »)

        /// <summary>Levier de la branche, en coordonnées Blender : juste après la charnière du pont (x 34), côté caméra.</summary>
        const float BranchLeverBx = 35.4f, BranchLeverBy = -2.3f;

        /// <summary>
        /// Le levier du pont de la branche était à 6 m au-delà du pont, du côté opposé à la caméra (Blender (40,2 ; 3,4)) : on le pose
        /// juste après la charnière, côté caméra, bien en vue. Rapproché, il serait à portée de langue de la rive de départ : il ne
        /// répond qu'aux caméléons arrivés de l'autre côté (<see cref="Palier2Branche"/>). Sa collision Blender le suit.
        /// </summary>
        static void MoveBranchLever(Lever lever)
        {
            var t = lever.transform;
            var wanted = W(BranchLeverBx, BranchLeverBy);
            if (!Physics.Raycast(wanted + Vector3.up * 5f, Vector3.down, out var hit, 10f, Layers.SolidMask, QueryTriggerInteraction.Ignore)
                || hit.collider.gameObject.layer != ground || Mathf.Abs(hit.point.y - t.position.y) > 0.8f)
            {
                Debug.LogError($"NIVEAU01_LEVIER_BRANCHE pas de sol à {wanted} : le levier reste à {t.position}");
                return;
            }
            var delta = new Vector3(wanted.x, hit.point.y, wanted.z) - t.position;
            t.position += delta;
            var col = C("COL_" + t.name);
            if (col) col.position += delta;
            Debug.Log($"NIVEAU01_LEVIER_BRANCHE {t.position - delta} → {t.position} (collision {(col ? "déplacée" : "absente")}) : " +
                      $"{t.position.z - 34f:0.0} m après la charnière du pont");
        }

        // ------------------------------------------------------------------ leviers balisés

        static void BeaconLevers(IEnumerable<PuzzleZone> zones)
        {
            foreach (var zone in zones)
                foreach (var lever in zone.GetComponentsInChildren<Lever>(true).Concat(LeversOf(zone)).Distinct())
                {
                    var go = new GameObject("Balise_" + lever.name);
                    go.transform.SetParent(zone.transform, false);
                    go.transform.position = lever.transform.position;
                    go.transform.rotation = Quaternion.identity;
                    var b = go.AddComponent<LeverBeacon>();
                    b.lever = lever;
                    b.zone = zone;
                    b.color = lever.heavy ? Orange : Or;                     // orange : la Force de Caléo ; doré : la langue, pour tous
                    b.onlyCaleo = lever.heavy;
                    b.reach = lever.heavy ? 3f : 6f;
                    b.zoneRadius = lever.heavy ? 1.3f : 1.5f;
                    b.paintBody = !lever.heavy;                              // les trois leviers : le prisme de Caléane allume leur corps
                    Debug.Log($"NIVEAU01_BALISE {lever.name} ({(lever.heavy ? "Force, orange" : "langue, doré")}) au palier {zone.index}");
                }
        }

        /// <summary>Leviers posés sur le décor importé (hors de la hiérarchie du palier) mais rattachés à lui.</summary>
        static IEnumerable<Lever> LeversOf(PuzzleZone zone)
        {
            if (zone is Palier2Branche b && b.lever) yield return b.lever;
            if (zone is Palier4Leviers l)
            {
                if (l.good) yield return l.good;
                foreach (var d in l.decoys) if (d) yield return d;
            }
        }

        // ------------------------------------------------------------------ buissons de camouflage

        /// <summary>Buissons verts de la forêt dans la clairière, en coordonnées Blender, au bord du sentier dégagé (± 3,2 m).</summary>
        static readonly Vector2[] GreenBushes = { new Vector2(51f, -2.7f), new Vector2(51f, 2.7f), new Vector2(57.6f, -2.6f) };

        /// <summary>
        /// Un vrai buisson (celui de la forêt de la référence Blender) au cœur de chaque massif coloré : il cache son caméléon. Trois
        /// buissons verts de la forêt cachent qui s'y camoufle. Tous luisent doucement à leur couleur et portent un pictogramme.
        /// </summary>
        static void AddBushes(Transform zone, List<Transform> shelters)
        {
            var model = level.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.name.StartsWith("FOR_Buisson") && m.sharedMesh);
            if (!model) Debug.LogError("NIVEAU01_BUISSONS aucun buisson de la forêt à reprendre : buissons sans feuillage");
            foreach (var s in shelters.ToArray())
            {
                var id = OwnerOf(s.name);
                if (id == null) continue;
                var tint = PowerColors.Of(id.Value);
                Bush(s, model, tint, 1.3f, false, id.Value, PowerColors.Icon(id.Value), "M1_Buisson_" + s.name.Substring("Abri_".Length));
            }
            for (int i = 0; i < GreenBushes.Length; i++)
            {
                var at = W(GreenBushes[i].x, GreenBushes[i].y);
                if (Physics.Raycast(at + Vector3.up * 5f, Vector3.down, out var hit, 10f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) at.y = hit.point.y;
                var s = Empty("Abri_Buisson_" + (i + 1), zone, at).transform;
                Niveau03Builder.PointLight("Lueur_Buisson_" + (i + 1), s, s.position + Vector3.up * 1.4f, Foliage, 0.6f, 3.5f);
                Bush(s, model, Foliage, 1.05f, true, CharacterId.Caleon, UIIcon.EyeSlash, "M1_Buisson_Foret");
                shelters.Add(s);
            }
            Debug.Log($"NIVEAU01_BUISSONS {shelters.Count} abris : " + string.Join(", ", shelters.Select(s => s.name)));
        }

        /// <summary>Vert naturel des buissons de la forêt (plus sombre que le vert vif de Caléon).</summary>
        static readonly Color Foliage = new Color(0.22f, 0.62f, 0.3f);

        static CharacterId? OwnerOf(string shelterName)
        {
            switch (shelterName)
            {
                case "Abri_Orange": return CharacterId.Caleo;
                case "Abri_Bleu": return CharacterId.Calea;
                case "Abri_Vert": return CharacterId.Caleon;
                case "Abri_Violet": return CharacterId.Caleane;
                default: return null;
            }
        }

        static void Bush(Transform shelter, MeshFilter model, Color tint, float scale, bool anyone, CharacterId owner, string icon, string matName)
        {
            var bush = shelter.gameObject.AddComponent<CamouflageBush>();
            bush.anyone = anyone;
            bush.owner = owner;
            bush.color = tint;
            bush.radius = 1.6f;
            bush.icon = icon;
            bush.iconHeight = 1.5f * scale + 0.6f;
            bush.glow = shelter.GetComponentInChildren<Light>();
            if (!model) return;
            var visual = new GameObject("Buisson", typeof(MeshFilter), typeof(MeshRenderer));
            visual.transform.SetParent(shelter, false);
            visual.transform.localScale = Vector3.one * scale;
            visual.transform.localRotation = Quaternion.Euler(0f, Mathf.Abs(shelter.name.GetHashCode() % 360), 0f);
            visual.GetComponent<MeshFilter>().sharedMesh = model.sharedMesh;
            var r = visual.GetComponent<MeshRenderer>();
            var material = BushMaterial(matName, model.GetComponent<MeshRenderer>().sharedMaterial, tint);
            r.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, model.sharedMesh.subMeshCount)).ToArray();
            r.shadowCastingMode = ShadowCastingMode.On;
            bush.visual = visual.transform;
            bush.leaves = new Renderer[] { r };
        }

        /// <summary>Feuillage de la forêt teinté à la couleur du buisson, légèrement fluorescent (le buisson bat à l'exécution).</summary>
        static Material BushMaterial(string name, Material foliage, Color tint)
        {
            string path = $"{GenDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = foliage ? new Material(foliage) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            else if (foliage) m.CopyPropertiesFromMaterial(foliage);
            m.name = name;
            m.SetColor("_BaseColor", Color.Lerp(tint, Color.white, 0.1f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", tint * 0.5f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ repères au sol

        /// <summary>
        /// Un repère au sol à l'entrée de chaque épreuve qui demande des pouvoirs : les étapes sont celles que l'épreuve attend
        /// (relais de pouvoirs) ; la clairière de l'esprit montre Caléon (son dôme protège du piqué). La branche (langue, tout le
        /// monde) et la finale (chacun son socle) n'en ont pas : aucun pouvoir n'y est attendu.
        /// </summary>
        static void PlaceFloorSigns(IEnumerable<PuzzleZone> zones)
        {
            // à l'écart des buissons et des leviers : un repère vert à côté du buisson bleu prêterait à confusion (x, z : position ;
            // w : marge entre le repère et son centre)
            var avoid = Object.FindObjectsByType<CamouflageBush>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(b => new Vector4(b.transform.position.x, 0f, b.transform.position.z, b.radius + (b.anyone ? GreenBushMargin : ColoredBushMargin)))
                .Concat(Object.FindObjectsByType<Lever>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Select(l => new Vector4(l.transform.position.x, 0f, l.transform.position.z, LeverClearance)))
                .Concat(Object.FindObjectsByType<RuneDial>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Select(d => new Vector4(d.transform.position.x, 0f, d.transform.position.z, d.radius + DialMargin)))
                .Concat(Object.FindObjectsByType<GuardianMechanism>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(m => m.block && m.socket)
                    .SelectMany(m => new[] { m.block.transform.position, m.socket.position })
                    .Select(p => new Vector4(p.x, 0f, p.z, LeverClearance))).ToList();
            foreach (var zone in zones)
            {
                var steps = zone is IPowerRelay r ? r.RelaySteps : zone is ShelterCrossing ? new[] { CharacterId.Caleon } : null;
                if (steps == null || steps.Length == 0 || !zone.checkpoint) continue;
                // milieu des points d'arrivée de l'équipe (le premier point est au bord du sentier, côté caméra)
                var points = zone.checkpoint.points.Where(t => t).Select(t => t.position).ToList();
                var arrival = points.Count > 0 ? points.Aggregate(Vector3.zero, (a, b) => a + b) / points.Count : zone.checkpoint.transform.position;
                if (!SignSpot(arrival, steps.Length, avoid, out var at))
                {
                    Debug.LogError($"NIVEAU01_REPERE palier {zone.index} « {zone.title} » : aucun sol libre près de l'arrivée {arrival}, pas de repère");
                    continue;
                }
                var go = new GameObject("Repere_Pouvoirs_" + zone.index);
                go.transform.SetParent(zone.transform, false);
                go.transform.position = at;
                var sign = go.AddComponent<PowerFloorSign>();
                sign.zone = zone;
                sign.steps = steps;
                Debug.Log($"NIVEAU01_REPERE palier {zone.index} « {zone.title} » : {string.Join(" → ", steps)} à {at} (arrivée {arrival})");
            }
        }

        /// <summary>Sol plat et libre, côté caméra de l'arrivée, assez long pour toutes les pastilles (alignées le long du parcours).</summary>
        const float GreenBushMargin = 0.4f, ColoredBushMargin = 1.2f, LeverClearance = 2f, DialMargin = 0.55f;

        /// <summary>Distance au sol entre un point et le repère (segment le long du parcours, z Unity).</summary>
        static float SignDistance(Vector3 center, float half, Vector4 p)
        {
            float dx = p.x - center.x, dz = Mathf.Max(0f, Mathf.Abs(p.z - center.z) - half);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static bool SignSpot(Vector3 arrival, int count, List<Vector4> avoid, out Vector3 at)
        {
            float half = (count - 1) * 0.5f * 1.75f + 0.8f;
            // de préférence côté caméra (x Unity positif), un peu en avant de l'arrivée ; sinon sur le sentier même
            var offsets = new List<Vector2>();
            // près de l'axe du sentier, un peu en avant de l'arrivée : trop vers la caméra, il sortirait par le bas de l'image
            foreach (float z in new[] { 2.4f, 3.4f, 1.4f, 4.4f, 0f, -1.4f, -2.4f })
                foreach (float x in new[] { 0.8f, 0f, -0.8f, 1.6f, -1.6f, 2.2f, -2.4f, -3.2f })
                    offsets.Add(new Vector2(x, z));
            foreach (var o in offsets)
            {
                var c = arrival + new Vector3(o.x, 0f, o.y);                 // x Unity : vers la caméra ; z : sens du parcours
                if (avoid.Any(a => SignDistance(c, half, a) < a.w)) continue;
                if (!Ground(c, arrival.y, out float y)) continue;
                bool ok = true;
                foreach (float dz in new[] { -half, half, -half * 0.5f, half * 0.5f })
                    if (!Ground(c + Vector3.forward * dz, y, out _)) { ok = false; break; }
                if (!ok) continue;
                at = new Vector3(c.x, y, c.z);
                return true;
            }
            at = arrival;
            return false;
        }

        static bool Ground(Vector3 p, float near, out float y)
        {
            y = near;
            if (!Physics.Raycast(new Vector3(p.x, near + 3f, p.z), Vector3.down, out var hit, 6f, Layers.SolidMask | (1 << water), QueryTriggerInteraction.Collide))
                return false;
            if (hit.collider.gameObject.layer != ground || hit.normal.y < 0.85f || Mathf.Abs(hit.point.y - near) > 0.7f) return false;
            y = hit.point.y;
            return true;
        }
    }
}
