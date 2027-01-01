using System;
using System.Collections.Generic;
using System.Linq;
using Chameleo.Level02;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Eau de la fin de la map 2 (31 décembre 2026) : ruisseau et chute de la Source, chutes en amont et en aval du fleuve, îlots du fond.
    /// Avant : planches blanches rigides, ruisseau en deux morceaux mal raccordés, motif à pointillés et écume en cailloux blancs.
    /// </summary>
    public static partial class Niveau02Builder
    {
        const float LakeLevel = -13.95f, RiverLevel = 8.35f;

        /// <summary>Pose la nouvelle eau de la fin dans la scène déjà construite, sans la reconstruire.</summary>
        [MenuItem("Chaméléo/3 b. Map 2 : retoucher les cascades de la fin (sans reconstruire)")]
        public static void RetouchLastFalls()
        {
            genDir = GenDir;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            LastFalls(scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList());
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("NIVEAU02_EAU_DONE");
        }

        static void LastFalls(List<Transform> all)
        {
            Transform Named(string name)
            {
                var t = all.FirstOrDefault(x => x && x.name == name);
                if (!t) Debug.LogError("NIVEAU02_EAU pièce absente : " + name);
                return t;
            }
            // 1. la Source : un seul ruban, du bassin jusqu'au lac
            var spring = Named("Modele_Chute_Fin_Eau");
            Vector3 lip = B(11.2f, 224.8f, 0f), outward = new Vector3(0.7071f, 0f, -0.7071f), across = new Vector3(0.7071f, 0f, 0.7071f);
            Vector3 At(float along, float y) => lip + outward * along + Vector3.up * y;
            Fall(spring, "Chute_Source", new[]
            {
                At(-13.7f, 16.02f), At(-12.6f, 15.99f), At(-9.5f, 15.98f), At(-6f, 15.98f), At(-3f, 15.99f), At(-1.2f, 16.01f), At(0.3f, 15.94f), At(1.25f, 14.9f),
                At(1.7f, 11f), At(1.95f, 3f), At(2.1f, -6f), At(2.2f, LakeLevel),
            }, across, w => w < 3f ? Mathf.Lerp(0.95f, 1.9f, Mathf.SmoothStep(0f, 1f, w / 3f)) : Mathf.Lerp(1.9f, 2.4f, (w - 13f) / 20f), 0.5f,
                EmeraldWater("M_Chute_Source", 0.8f, 1.7f, 13.7f, LakeLevel));
            var scroll = spring ? spring.parent.GetComponent<UVScroller>() : null;     // la nouvelle matière coule toute seule
            if (scroll) Object.DestroyImmediate(scroll);

            // 2. le fleuve : la chute qui l'alimente et celle où il se jette
            Fall(Named("Z4_Grande_Cascade_Amont"), "Chute_Amont", new[]
            {
                new Vector3(-64.5f, 25.72f, 171f), new Vector3(-62.8f, 25.68f, 171f), new Vector3(-61.8f, 24.4f, 171f), new Vector3(-61f, 19f, 171f), new Vector3(-60.3f, RiverLevel, 171f),
            }, Vector3.forward, _ => 11f, 0.9f, EmeraldWater("M_Chute_Amont", 3f, 3f, 1.6f, RiverLevel));
            Fall(Named("Z4_Chute_Aval"), "Chute_Aval", new[]
            {
                new Vector3(48.6f, 8.42f, 171f), new Vector3(50.4f, 8.42f, 171f), new Vector3(51.5f, 7.2f, 171f), new Vector3(52.3f, 1f, 171f), new Vector3(53.2f, LakeLevel, 171f),
            }, Vector3.forward, _ => 15.2f, 0.9f, EmeraldWater("M_Chute_Aval", 4f, 4f, 1.8f, LakeLevel));
            foreach (var foam in new[] { "Z4_Grande_Cascade_Amont_Ecume", "Z4_Chute_Aval_Ecume" })
                if (Named(foam) is Transform t && t) t.gameObject.SetActive(false);    // des cailloux blancs : l'écume du pied est dans la matière

            // 3. les îlots du fond, derrière la Source
            var distant = EmeraldWater("M_Chute_Lointaine", 0.6f, 1f, 0f, LakeLevel);
            foreach (var islet in new[] { "07", "09", "11" })
            {
                var t = Named($"Z0_Ilot_Fond_{islet}_Cascade");
                if (!t) continue;
                var original = AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtDir}/{RefontePrefix}_environment.fbx").GetComponentsInChildren<MeshFilter>(true).First(f => f.name == t.name);
                Dress(t, SaveMesh(Curtain(original.sharedMesh, t.localToWorldMatrix), "Chute_Ilot_" + islet), distant);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Remplace la forme d'une chute par un ruban calculé dans le repère du monde.</summary>
        internal static void Fall(Transform piece, string name, Vector3[] path, Vector3 side, Func<float, float> half, float volume, Material material)
        {
            if (!piece) return;
            piece.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var s = piece.parent ? piece.parent.lossyScale : Vector3.one;
            piece.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            Dress(piece, SaveMesh(Ribbon(path, side, half, volume), name), material);
        }

        internal static void Dress(Transform piece, Mesh mesh, Material material)
        {
            piece.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = piece.GetComponent<MeshRenderer>();
            r.sharedMaterials = new[] { material };
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(piece.gameObject, 0);
        }

        /// <summary>L'eau émeraude de la map 2. <paramref name="lip"/> : distance entre la source et la lèvre ; <paramref name="pool"/> : niveau de l'eau où elle tombe.</summary>
        static Material EmeraldWater(string name, float repeat, float edge, float lip, float pool)
        {
            string path = $"{ArtDir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Chameleo/CascadeGrotte")) { name = name }, path);
            m.SetTexture("_Flux", AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/Textures/T_Nappe_Flux.png"));
            m.SetColor("_Deep", new Color(0.05f, 0.4f, 0.42f));
            m.SetColor("_Body", new Color(0.24f, 0.72f, 0.68f));
            m.SetColor("_Foam", new Color(0.92f, 1f, 0.97f));
            m.SetFloat("_Alpha", 0.94f);
            m.SetFloat("_Speed", 0.5f);
            m.SetFloat("_FootTop", -100f);
            m.SetFloat("_FootEnd", -120f);
            m.SetFloat("_Repeat", repeat);
            m.SetFloat("_Edge", edge);
            m.SetFloat("_LipAt", lip);
            m.SetFloat("_Splash", pool);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Ruban d'eau le long d'un tracé adouci, bombé là où il tombe ; u de 0 à 1 d'un bord à l'autre, v en mètres depuis la source.</summary>
        static Mesh Ribbon(Vector3[] points, Vector3 side, Func<float, float> half, float volume)
        {
            const int Per = 7, Across = 16;
            var p = new List<Vector3> { points[0] * 2f - points[1] };
            p.AddRange(points);
            p.Add(points[points.Length - 1] * 2f - points[points.Length - 2]);
            var path = new List<Vector3>();
            for (int i = 1; i < p.Count - 2; i++)
                for (int k = 0; k < Per; k++)
                {
                    float t = k / (float)Per;
                    path.Add(0.5f * (2f * p[i] + (p[i + 1] - p[i - 1]) * t + (2f * p[i - 1] - 5f * p[i] + 4f * p[i + 1] - p[i + 2]) * (t * t)
                                     + (3f * p[i] - p[i - 1] - 3f * p[i + 1] + p[i + 2]) * (t * t * t)));
                }
            path.Add(points[points.Length - 1]);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            float length = 0f, flip = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                if (i > 0) length += (path[i] - path[i - 1]).magnitude;
                var normal = Vector3.Cross(side, path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                if (flip == 0f) flip = normal.y < 0f ? -1f : 1f;
                normal *= flip;
                float steep = 1f - Mathf.Clamp01(normal.y), width = half(length);
                for (int j = 0; j <= Across; j++)
                {
                    float s = -1f + 2f * j / Across, wave = Mathf.PerlinNoise(s * width * 0.9f + 40f, length * 0.12f + 7f) - 0.5f;
                    float wander = 1f + 0.12f * (Mathf.PerlinNoise(length * 0.35f, s > 0f ? 3f : 11f) - 0.5f);
                    v.Add(path[i] + side * (s * width * wander) + normal * (steep * volume * (0.75f * (1f - s * s) + 0.7f * wave)));
                    n.Add((normal + side * (s * 0.5f * steep)).normalized);
                    uv.Add(new Vector2((s + 1f) * 0.5f, length));
                    if (i == 0 || j == 0) continue;
                    int d = v.Count - 1, c = d - 1, b = d - Across - 1, a = b - 1;
                    tris.AddRange(new[] { a, b, d, a, d, c });
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Rideau d'un îlot : même forme, UV « d'un bord à l'autre » et « en mètres depuis le haut ».</summary>
        static Mesh Curtain(Mesh from, Matrix4x4 toWorld)
        {
            var mesh = Object.Instantiate(from);
            var w = from.vertices.Select(toWorld.MultiplyPoint3x4).ToArray();
            var mid = w.Aggregate(Vector3.zero, (a, b) => a + b) / w.Length;
            float xx = w.Sum(p => (p.x - mid.x) * (p.x - mid.x)), zz = w.Sum(p => (p.z - mid.z) * (p.z - mid.z)), xz = w.Sum(p => (p.x - mid.x) * (p.z - mid.z));
            float angle = 0.5f * Mathf.Atan2(2f * xz, xx - zz);                         // l'axe le plus long, vu de dessus
            var along = w.Select(p => (p.x - mid.x) * Mathf.Cos(angle) + (p.z - mid.z) * Mathf.Sin(angle)).ToArray();
            float min = along.Min(), max = along.Max(), top = w.Max(p => p.y);
            mesh.SetUVs(0, w.Select((p, i) => new Vector2((along[i] - min) / (max - min), top - p.y)).ToList());
            return mesh;
        }
    }
}
