using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Eau de la map 3 (31 décembre 2026) : cascades et flaques. Les formes viennent toujours de Blender ; ici, leurs UV deviennent « du bord vers
    /// le milieu » pour des bords fondus, et leurs matières sont remplacées. Avant : planches turquoise à barres blanches dures, surtout
    /// les deux chutes de la finale, et flaques en aplat bleu avec un croissant blanc.
    /// </summary>
    public static partial class Niveau03LumiereBuilder
    {
        const string FallShader = "Chameleo/CascadeGrotte", PuddleShader = "Chameleo/FlaqueGrotte";

        /// <summary>Pose la nouvelle eau dans la scène déjà construite, sans la reconstruire.</summary>
        [MenuItem("Chaméléo/3 c. Map 3 : retoucher l'eau (sans reconstruire)")]
        public static void RetouchWater()
        {
            genDir = GenDir;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var env = all.First(t => t.name == "REP_Flaques").root.gameObject;
            var old = all.FirstOrDefault(t => t.name == "Courant_Cascades");      // l'ancien défilement : la nouvelle matière coule toute seule
            if (old) Object.DestroyImmediate(old.gameObject);
            Eau(env);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("NIVEAU03L_EAU_DONE");
        }

        static void Eau(GameObject env)
        {
            var fall = WaterMaterial("M_Chute_Grotte", FallShader);
            fall.SetTexture("_Flux", Load(FallTexture));
            var puddle = WaterMaterial("M_Flaque_Grotte", PuddleShader);
            int falls = 0;
            foreach (var f in env.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<MeshRenderer>();
                if (!r || !f.sharedMesh) continue;
                if ((f.name.StartsWith("AVN_Cascade_") || f.name.StartsWith("ENV_Cascade_")) && !f.name.EndsWith("_Roche") && !f.name.EndsWith("_Brume"))
                {
                    f.sharedMesh = SaveMesh(FallMesh(Original(f.name).sharedMesh), "Chute_" + f.name);
                    r.sharedMaterials = new[] { fall };
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    GameObjectUtility.SetStaticEditorFlags(f.gameObject, 0);
                    if (f.name.StartsWith("ENV_")) LowerPillar(env, f);
                    falls++;
                }
                else if (f.name == "REP_Flaques")
                {
                    var rim = AssetDatabase.LoadAssetAtPath<Material>($"{ArtDir}/Materials/M_Flaque_Bord.mat");
                    f.sharedMesh = SaveMesh(PuddleMesh(Original(f.name)), "Flaques_Grotte");
                    r.sharedMaterials = new[] { rim, puddle };
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            if (falls != 8) Debug.LogError($"NIVEAU03L_EAU {falls} cascades trouvées au lieu de 8");
            AssetDatabase.SaveAssets();
        }

        const float SpringDepth = 0.55f;

        /// <summary>
        /// Les quatre grandes chutes du fond sortaient en plein milieu d'un pilier intact, coupées en zigzag par la roche : le pilier descend
        /// pour que son bord arrive juste sous l'eau, qui passe par-dessus comme une source. Décor seul : aucun sol, aucune collision.
        /// </summary>
        static void LowerPillar(GameObject env, MeshFilter fall)
        {
            var pillar = env.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == fall.name + "_Roche");
            if (!pillar) { Debug.LogError("NIVEAU03L_EAU pilier absent : " + fall.name); return; }
            pillar.localPosition = Original(pillar.name).transform.localPosition;
            GameObjectUtility.SetStaticEditorFlags(pillar.gameObject, 0);
            var points = pillar.GetComponent<MeshFilter>().sharedMesh.vertices.Select(pillar.TransformPoint).ToList();
            var box = pillar.GetComponent<MeshRenderer>().bounds;
            float Out(Vector3 p) => new Vector2(p.x - box.center.x, p.z - box.center.z).magnitude;
            float widest = points.Where(p => p.y > box.max.y - 6f).Max(Out);
            float rim = points.Where(p => p.y > box.max.y - 6f && Out(p) > widest * 0.85f).Max(p => p.y);
            float lip = fall.GetComponent<MeshRenderer>().bounds.max.y;
            float drop = Mathf.Max(0f, rim - (lip - SpringDepth));
            pillar.position += Vector3.down * drop;
            Debug.Log($"NIVEAU03L_EAU {pillar.name} : bord {rim:0.0}, eau {lip:0.0}, descendu de {drop:0.0} m");
        }

        /// <summary>La pièce telle que Blender l'a faite : relancer la retouche repart toujours de l'original.</summary>
        static MeshFilter Original(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtDir}/{Prefix}_environment.fbx")
            .GetComponentsInChildren<MeshFilter>(true).First(f => f.name == name);

        static Material WaterMaterial(string name, string shader)
        {
            string path = $"{ArtDir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            m = new Material(Shader.Find(shader)) { name = name };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>La nappe seule (sans les barres blanches) ; u de 0 à 1 d'un bord à l'autre, v en mètres depuis la lèvre.</summary>
        static Mesh FallMesh(Mesh from)
        {
            var uv = from.uv;
            var used = from.GetTriangles(0);
            float half = used.Max(i => Mathf.Abs(uv[i].x));
            return Part(from, new[] { used }, (i, _) => new Vector2(uv[i].x / half * 0.5f + 0.5f, -uv[i].y * 6f));
        }

        /// <summary>Sol mouillé et eau (sans le croissant blanc) ; u = 0 sur la rive, 1 sur l'anneau intérieur.</summary>
        static Mesh PuddleMesh(MeshFilter piece)
        {
            var from = piece.sharedMesh;
            var slots = piece.GetComponent<MeshRenderer>().sharedMaterials;
            int Slot(string name) => System.Array.FindIndex(slots, m => m && m.name.StartsWith(name));
            int[] rim = from.GetTriangles(Slot("M_Flaque_Bord")), water = from.GetTriangles(Slot("M_Flaque_Eau"));
            var v = from.vertices;
            var sides = new Dictionary<(Vector3Int, Vector3Int), int>();
            Vector3Int Key(int i) => Vector3Int.RoundToInt(v[i] * 1000f);
            (Vector3Int, Vector3Int) Edge(int a, int b)
            {
                Vector3Int p = Key(a), q = Key(b);
                return p.GetHashCode() < q.GetHashCode() ? (p, q) : (q, p);
            }
            for (int t = 0; t < water.Length; t += 3)
                for (int k = 0; k < 3; k++) { var e = Edge(water[t + k], water[t + (k + 1) % 3]); sides[e] = sides.TryGetValue(e, out int n) ? n + 1 : 1; }
            var shore = new HashSet<Vector3Int>(sides.Where(s => s.Value == 1).SelectMany(s => new[] { s.Key.Item1, s.Key.Item2 }));
            Debug.Log($"NIVEAU03L_EAU flaques : {shore.Count} points de rive");
            return Part(from, new[] { rim, water }, (i, part) => new Vector2(part == 1 && !shore.Contains(Key(i)) ? 1f : 0f, 0f));
        }

        static Mesh Part(Mesh from, int[][] parts, System.Func<int, int, Vector2> uvOf)
        {
            Vector3[] v = from.vertices, n = from.normals;
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var us = new List<Vector2>();
            var tris = new List<int[]>();
            for (int p = 0; p < parts.Length; p++)
            {
                var map = new Dictionary<int, int>();
                tris.Add(parts[p].Select(i =>
                {
                    if (map.TryGetValue(i, out int j)) return j;
                    vs.Add(v[i]); ns.Add(n[i]); us.Add(uvOf(i, p));
                    return map[i] = vs.Count - 1;
                }).ToArray());
            }
            var mesh = new Mesh();
            mesh.SetVertices(vs); mesh.SetNormals(ns); mesh.SetUVs(0, us);
            mesh.subMeshCount = tris.Count;
            for (int p = 0; p < tris.Count; p++) mesh.SetTriangles(tris[p], p);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
