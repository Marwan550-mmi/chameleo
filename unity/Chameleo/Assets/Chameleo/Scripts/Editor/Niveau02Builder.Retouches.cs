using System.Collections.Generic;
using System.Linq;
using Chameleo.Level01;
using Chameleo.Level02;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Retouches de la map 2 (23 décembre 2026) : passages dégagés, arbres déplacés hors de la vue, plantes écartées des repères, chutes
    /// refaites avec une source et un pied, serpents lisibles. Les modèles viennent de blender/scripts/refonte/n2_finition.py.
    /// </summary>
    public static partial class Niveau02Builder
    {
        const float PlantMargin = 1.15f, MergedPlants = 5f, DeckClearance = 1.6f, SnakeHeight = 2.2f, SnakeGlow = 0.75f;

        // ------------------------------------------------------------------ décor déplacé

        /// <summary>Le rocher et le poteau posés à l'entrée du pont de la cascade s'en vont ; quatre arbres et trois buissons de la berge aux serpents
        /// cachaient l'équipe, un serpent ou un repère : ils gagnent la rive d'en face. Leur collision suit.</summary>
        static void ClearViews(GameObject env, GameObject col)
        {
            foreach (var name in new[] { "Z1_Rocher_Berge_04", "Z1_Poteau_02", "Z1_Poteau_07" }) Child(env, name)?.gameObject.SetActive(false);
            CutParts(col, "COL_Z1_Rochers_Colonnes", new Bounds(new Vector3(-7f, 0f, 24.1f), new Vector3(3f, 3f, 2.6f)));
            CutParts(col, "COL_Z1_Troncs_Poteaux", new Bounds(new Vector3(-7.4f, 0.8f, 23.3f), new Vector3(1f, 3f, 1f)), new Bounds(new Vector3(-0.6f, 0.8f, 43.4f), new Vector3(1f, 3f, 1f)));
            // tronc invisible en plein ponton de sortie du lotus : l'arbre avait été déplacé, pas sa collision
            CutParts(col, "COL_Z4_Troncs_Poteaux", new Bounds(new Vector3(25.55f, 12.2f, 152.85f), new Vector3(1.4f, 6f, 1.4f)));

            var trees = new (string name, Vector2 from, Vector2 to)[]
            {
                ("Z3_Arbre_Penche", new Vector2(-9f, 106.5f), new Vector2(22.4f, 113f)), ("Z3_Arbre_03", new Vector2(-14f, 110.3f), new Vector2(18.5f, 110.6f)),
                ("Z3_Arbre_04", new Vector2(-16.4f, 118.2f), new Vector2(21.6f, 124f)), ("Z3_Arbre_07", new Vector2(-14.8f, 123.4f), new Vector2(20.4f, 128.6f)),
            };
            foreach (var t in trees) Shift(env, t.name, t.to - t.from);
            CutParts(col, "COL_Z3_Troncs_Poteaux", trees.Select(t => new Bounds(new Vector3(t.from.x, 9f, t.from.y), new Vector3(1.4f, 6f, 1.4f))).ToArray());
            Shift(env, "Z3_Buisson_02", new Vector2(-2.4f, 0.4f));
            Shift(env, "Z3_Buisson_06", new Vector2(-2.6f, -2f));
            Shift(env, "Z3_Buisson_08", new Vector2(-2.4f, -2f));
        }

        static Transform Child(GameObject root, string name)
        {
            var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
            if (!t) Debug.LogError($"NIVEAU02_RETOUCHE objet introuvable : {name}");
            return t;
        }

        static void Shift(GameObject env, string name, Vector2 by)
        {
            var t = Child(env, name);
            if (t) t.position += new Vector3(by.x, 0f, by.y);
        }

        /// <summary>Retire d'un maillage de collision fusionné les morceaux entièrement contenus dans l'une des boîtes.</summary>
        static void CutParts(GameObject col, string name, params Bounds[] boxes)
        {
            var t = Child(col, name);
            if (!t) return;
            var mesh = WithoutParts(t.GetComponent<MeshFilter>().sharedMesh, t.localToWorldMatrix, part => boxes.Any(b => b.Contains(part.min) && b.Contains(part.max)), out int removed);
            if (removed != boxes.Length) Debug.LogError($"NIVEAU02_RETOUCHE {name} : {removed} morceaux retirés, {boxes.Length} attendus");
            if (removed == 0) return;
            SaveMesh(mesh, name + "_Degage");
            t.GetComponent<MeshFilter>().sharedMesh = mesh;
            t.GetComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>Copie du maillage sans les morceaux (îlots de triangles soudés) que <paramref name="drop"/> désigne par leur boîte dans le monde.</summary>
        static Mesh WithoutParts(Mesh source, Matrix4x4 toWorld, System.Func<Bounds, bool> drop, out int removed)
        {
            var vertices = source.vertices;
            var welded = new Dictionary<Vector3Int, int>();
            var parent = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var key = Vector3Int.RoundToInt(vertices[i] * 1000f);
                if (!welded.TryGetValue(key, out int first)) welded[key] = first = i;
                parent[i] = first;
            }
            int Root(int i)
            {
                while (parent[i] != i) i = parent[i] = parent[parent[i]];
                return i;
            }
            for (int s = 0; s < source.subMeshCount; s++)
            {
                var tris = source.GetTriangles(s);
                for (int k = 0; k < tris.Length; k += 3)
                {
                    parent[Root(tris[k + 1])] = Root(tris[k]);
                    parent[Root(tris[k + 2])] = Root(tris[k]);
                }
            }
            var parts = new Dictionary<int, Bounds>();
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 p = toWorld.MultiplyPoint3x4(vertices[i]);
                int r = Root(i);
                if (!parts.TryGetValue(r, out var b)) b = new Bounds(p, Vector3.zero);
                b.Encapsulate(p);
                parts[r] = b;
            }
            var gone = new HashSet<int>(parts.Where(p => drop(p.Value)).Select(p => p.Key));
            removed = gone.Count;
            var mesh = Object.Instantiate(source);
            mesh.name = source.name;
            for (int s = 0; s < source.subMeshCount; s++)
            {
                var tris = source.GetTriangles(s);
                var kept = new List<int>(tris.Length);
                for (int k = 0; k < tris.Length; k += 3)
                    if (!gone.Contains(Root(tris[k]))) kept.AddRange(new[] { tris[k], tris[k + 1], tris[k + 2] });
                mesh.SetTriangles(kept, s);
            }
            return mesh;
        }

        static readonly string[] SoftPlants = { "Herbes", "Fleurs", "Fougere", "Buisson", "Roseau", "Plante", "Champignon" };

        /// <summary>Aucune plante sur un repère : les touffes des grands semis sont retirées sous les pastilles, les fleurs et les plaques ; une plante
        /// isolée est repoussée juste à côté.</summary>
        static void ClearMarks(GameObject env)
        {
            var spots = new List<Vector3>();
            foreach (var sign in Object.FindObjectsByType<PowerFloorSign>(FindObjectsSortMode.None))
                for (int i = 0; i < sign.steps.Length; i++) spots.Add(sign.transform.position + Vector3.right * ((i - (sign.steps.Length - 1) * 0.5f) * PowerFloorSign.Gap));
            foreach (var f in Object.FindObjectsByType<PressureFlower>(FindObjectsSortMode.None)) spots.Add(f.transform.position);
            bool Over(Bounds b, float margin) => spots.Any(s => Mathf.Abs(b.min.y - s.y) < 1.5f && Flat(b.center - s) < margin);
            int tufts = 0, moved = 0;
            // plantes et rocher qui traversaient les planches (pont du palier 2, pontons du palier 5) : à côté, ou un peu plus bas
            if (env.transform.Find("REF_Pied_Cascades_2") is Transform foot && foot) foot.position = Vector3.down * 0.12f;
            foreach (var (plant, to) in new[] { ("Z3_Fougere_03", new Vector3(-17.2f, 6.98f, 125.2f)), ("Z3_Fougere_12", new Vector3(-18.4f, 6.95f, 124.6f)),
                                                 ("Z1_Fougere_07", new Vector3(-4.6f, -0.03f, 23f)), ("Z1_Fougere_13", new Vector3(-9.8f, -0.03f, 23f)) })
                if (env.transform.Find(plant) is Transform t && t) t.position = to;
            foreach (var mf in env.GetComponentsInChildren<MeshFilter>())
            {
                if (!SoftPlants.Any(mf.name.Contains) || !mf.sharedMesh) continue;
                var r = mf.GetComponent<MeshRenderer>();
                var b = r.bounds;
                if (Mathf.Max(b.size.x, b.size.z) > MergedPlants)
                {
                    var mesh = WithoutParts(mf.sharedMesh, mf.transform.localToWorldMatrix, part => Over(part, PlantMargin), out int removed);
                    if (removed == 0) continue;
                    tufts += removed;
                    mf.sharedMesh = SaveMesh(mesh, "Semis_" + mf.name);
                    continue;
                }
                float half = Mathf.Max(b.extents.x, b.extents.z);
                for (int pass = 0; pass < 6; pass++)
                {
                    b = r.bounds;
                    var near = spots.Where(s => Mathf.Abs(b.min.y - s.y) < 1.5f && Flat(b.center - s) < PlantMargin + half * 0.8f).OrderBy(s => Flat(b.center - s)).ToArray();
                    if (near.Length == 0) break;
                    Vector3 away = b.center - near[0];
                    away.y = 0f;
                    mf.transform.position += (away.sqrMagnitude < 0.01f ? Vector3.back : away.normalized) * (PlantMargin + half * 0.8f - away.magnitude + 0.05f);
                    if (pass == 0) moved++;
                }
            }
            Debug.Log($"NIVEAU02_RETOUCHE {spots.Count} repères dégagés : {tufts} touffes retirées, {moved} plantes écartées");
        }

        /// <summary>Rien ne doit dépasser du tablier d'un pont ou d'un ponton : ce qui l'encombre est signalé par son nom.</summary>
        static void CheckPassages()
        {
            Physics.SyncTransforms();
            foreach (var deck in Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(c => c.name == "Collision_Tablier" || c.name.StartsWith("Ponton") || c.name.StartsWith("Rampe")))
            {
                var t = deck.transform;
                Vector3 half = new Vector3(t.lossyScale.x * 0.5f - 0.35f, DeckClearance * 0.5f - 0.15f, t.lossyScale.z * 0.5f);
                Vector3 centre = t.position + t.up * (t.lossyScale.y * 0.5f + DeckClearance * 0.5f + 0.15f);
                var blocking = Physics.OverlapBox(centre, half, t.rotation, Layers.SolidMask, QueryTriggerInteraction.Ignore)
                    .Where(c => c != deck && !c.name.StartsWith("Ponton") && !c.name.StartsWith("Rampe")).Select(c => (c.transform.parent ? c.transform.parent.name + "/" : "") + c.name).ToArray();
                Debug.Log($"NIVEAU02_PASSAGE {(t.parent ? t.parent.name + "/" : "")}{deck.name} : {(blocking.Length == 0 ? "libre" : "ENCOMBRÉ par " + string.Join(", ", blocking))}");
            }
        }

        // ------------------------------------------------------------------ chutes

        /// <summary>Matériaux des chutes refaites : eau mate (plus de reflet rouille), filets blancs, bouillon d'écume. Chaque chute fait défiler sa copie.</summary>
        static void FallMaterials()
        {
            var flux = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/Textures/T_Nappe_Flux.png");
            void Tune(string name, Color color, float glow, Texture2D map, bool clear)
            {
                if (!mats.TryGetValue(name, out var m) || !m) { Debug.LogError("NIVEAU02_RETOUCHE matériau absent : " + name); return; }
                m.SetColor("_BaseColor", color);
                m.SetTexture("_BaseMap", map);
                m.SetTextureScale("_BaseMap", Vector2.one);
                m.SetFloat("_Smoothness", 0.3f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(color.r, color.g, color.b) * glow);
                m.SetFloat("_Cull", 0f);
                if (clear) MaterialLibrary.MakeTransparent(m, false);
                EditorUtility.SetDirty(m);
            }
            Tune("M_Nappe_Chute", new Color(0.46f, 0.84f, 0.8f, 0.93f), 0.3f, flux, true);
            Tune("M_Nappe_Filets", new Color(0.95f, 1f, 0.99f, 0.7f), 0.55f, null, true);
            Tune("M_Vasque", new Color(0.3f, 0.7f, 0.7f, 0.92f), 0.35f, null, true);
            Tune("M_Bouillon", new Color(0.95f, 1f, 0.99f, 1f), 0.4f, null, false);
        }

        static void RebuildFalls(GameObject env)
        {
            FallMaterials();
            foreach (var t in env.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Z2_Grande_Chute") || t.name.StartsWith("Z5_Grande_Cascade")
                    || t.name == "Z4_Ecume_Rochers")                               // éclats blancs cassés contre les rochers du fleuve : les filets d'écume suffisent
                    t.gameObject.SetActive(false);
            var root = Empty("Chutes", level, Vector3.zero).transform;
            foreach (var fall in new[] { "Lac", "Fin" })
            {
                var parent = Empty("Chute_" + fall, root, Vector3.zero).transform;
                Kit($"KIT_Chute_{fall}_Roche", parent, Vector3.zero);
                var foam = Kit($"KIT_Chute_{fall}_Ecume", parent, Vector3.zero);
                var flow = Kit($"KIT_Chute_{fall}_Eau", parent, Vector3.zero).GetComponent<MeshRenderer>();
                flow.shadowCastingMode = foam.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                var scroll = parent.gameObject.AddComponent<UVScroller>();
                scroll.material = flow.sharedMaterials.First(m => m.name == "M_Nappe_Chute");
                scroll.own = new Renderer[] { flow };
                scroll.speed = new Vector2(0f, 0.55f);
                foreach (Transform piece in parent) GameObjectUtility.SetStaticEditorFlags(piece.gameObject, 0);
            }
            LastFalls(level.GetComponentsInChildren<Transform>(true).ToList());
            Kit("KIT_Resurgence", root, new Vector3(-10.5f, 12f, 82.2f));
            Kit("KIT_Resurgence", root, new Vector3(8.6f, 13f, 82.2f));
            // la petite chute du ponton sortait du bord de l'herbe : elle a sa bouche de rocher, tournée comme elle
            Kit("KIT_Resurgence", root, new Vector3(-4.5f, 10.3f, 128.15f), -40f, 0.65f).AddComponent<MeshCollider>().convex = true;
        }

        // ------------------------------------------------------------------ serpents

        /// <summary>Peau plus claire, légèrement lumineuse : le serpent se détache de l'herbe sans effet autour de lui.</summary>
        static void BrightenSnake(IEnumerable<Renderer> renderers)
        {
            foreach (var r in renderers)
                r.sharedMaterials = r.sharedMaterials.Select(source =>
                {
                    if (!source) return source;
                    string path = $"{GenDir}/Vif_{source.name}.mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!m) AssetDatabase.CreateAsset(m = new Material(source), path);
                    var c = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white;
                    var bright = Color.Lerp(c, new Color(1f, 0.8f, 0.3f), 0.55f);
                    m.SetColor("_BaseColor", new Color(bright.r, bright.g, bright.b, c.a));
                    m.EnableKeyword("_EMISSION");
                    if (source.HasProperty("_BaseMap") && source.GetTexture("_BaseMap")) m.SetTexture("_EmissionMap", source.GetTexture("_BaseMap"));
                    m.SetColor("_EmissionColor", bright * SnakeGlow);
                    EditorUtility.SetDirty(m);
                    return m;
                }).ToArray();
        }

        // ------------------------------------------------------------------ lotus

        /// <summary>Barrières invisibles des pontons au lotus : on y va, on y reste et on en repart à pied, sans jamais pouvoir tomber à l'eau.</summary>
        static void FenceLotus(Palier6NenupharCirculaire z, float deckY)
        {
            var root = Empty("Bords_Du_Lotus", z.transform, z.center.position).transform;
            Vector3 c = z.center.position;
            BoxCollider Wall(string name, Vector3 at, float length, Quaternion rot)
            {
                var wall = Box(name, root, new Vector3(at.x, deckY + 1.5f, at.z), new Vector3(0.2f, 3.6f, length), null, ground, true, rot);
                Object.DestroyImmediate(wall.GetComponent<MeshRenderer>());
                return wall.GetComponent<BoxCollider>();
            }
            const float DoorHalf = 1.3f, DockWest = 9.2f, DockEast = 28.8f;
            float radius = z.centerRadius + 0.1f, door = Mathf.Asin(DoorHalf / radius) * Mathf.Rad2Deg;
            const int Sides = 8;
            foreach (float middle in new[] { 90f, 270f })
                for (int i = 0; i < Sides; i++)
                {
                    float span = 180f - 2f * door, a = (middle - span * 0.5f + span * (i + 0.5f) / Sides) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Wall($"Bord_{middle:0}_{i}", c + dir * radius, 2f * radius * Mathf.Sin(span / Sides * 0.5f * Mathf.Deg2Rad) + 0.12f, Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir)));
                }
            float inner = radius * Mathf.Cos(door * Mathf.Deg2Rad);
            foreach (float side in new[] { -DoorHalf, DoorHalf })
            {
                Wall("Bord_Ouest", new Vector3((DockWest + c.x - inner) * 0.5f, 0f, c.z + side), c.x - inner - DockWest, Quaternion.identity * Quaternion.Euler(0f, 90f, 0f));
                Wall("Bord_Est", new Vector3((DockEast + c.x + inner) * 0.5f, 0f, c.z + side), DockEast - c.x - inner, Quaternion.Euler(0f, 90f, 0f));
            }
            z.exitGate = Wall("Porte_De_Sortie", c + Vector3.right * (inner + 0.1f), DoorHalf * 2f, Quaternion.identity);
        }
    }
}
