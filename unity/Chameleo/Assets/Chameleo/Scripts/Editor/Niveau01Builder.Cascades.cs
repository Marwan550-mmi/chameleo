using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Les trois grandes cascades de la map 1 (1er janvier 2027). Avant : une planche droite qui perçait le milieu de la paroi, dépassait en trait bleu
    /// sur l'herbe du plateau et tombait dans une boule blanche. Maintenant : un petit cours d'eau sur le plateau passe le bord, tombe en nappe
    /// bombée le long de la roche et mousse dans la rivière. Décor seul : aucun sol, aucune collision.
    /// </summary>
    public static partial class Niveau01Builder
    {
        /// <summary>Pose les nouvelles cascades dans la scène déjà construite, sans la reconstruire.</summary>
        [MenuItem("Chaméléo/3 g. Map 1 : retoucher les cascades (sans reconstruire)")]
        public static void RetouchFalls()
        {
            Niveau02Builder.genDir = GenDir;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            PlaceFalls(scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList());
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("NIVEAU01_CASCADES_DONE");
        }

        static void PlaceFalls(List<Transform> all)
        {
            float river = all.First(t => t.name == "FOR_Riviere").GetComponent<Renderer>().bounds.max.y;
            foreach (var id in new[] { "01", "02", "03" })
            {
                var fall = all.First(t => t.name == "FOR_Cascade_" + id);
                var cliff = all.First(t => t.name == "FOR_Falaise_Cascade_" + id).GetComponent<MeshFilter>();
                var mist = all.FirstOrDefault(t => t.name == $"FOR_Cascade_{id}_Brume");
                var box = cliff.GetComponent<Renderer>().bounds;
                float z = box.center.z;
                // le relief vrai de la falaise, mesuré par des rayons sur sa forme visible
                var probe = new GameObject("Mesure").AddComponent<MeshCollider>();
                probe.transform.SetPositionAndRotation(cliff.transform.position, cliff.transform.rotation);
                probe.transform.localScale = cliff.transform.lossyScale;
                probe.sharedMesh = cliff.sharedMesh;
                Physics.SyncTransforms();
                float Top(float x, float half)
                {
                    float y = float.MinValue;
                    for (float s = -1f; s <= 1f; s += 0.5f)
                        if (probe.Raycast(new Ray(new Vector3(x, box.max.y + 2f, z + s * half), Vector3.down), out var h, 60f)) y = Mathf.Max(y, h.point.y);
                    return y;
                }
                float Face(float y)
                {
                    float x = float.MinValue;
                    for (float s = -1f; s <= 1f; s += 0.25f)
                        if (probe.Raycast(new Ray(new Vector3(box.max.x + 5f, y, z + s * FallHalf), Vector3.left), out var h, 60f)) x = Mathf.Max(x, h.point.x);
                    return x;
                }
                float top = Top(box.center.x, 1f), rim = box.max.x;
                while (rim > box.center.x && Top(rim, 0.3f) < top - 0.35f) rim -= 0.05f;
                var path = new List<Vector3>();
                float back = Mathf.Max(box.min.x + 0.6f, rim - 6f);
                for (int i = 0; i <= 4; i++)
                {
                    float x = Mathf.Lerp(back, rim - 0.5f, i / 4f);
                    path.Add(new Vector3(x, Top(x, 1f) + 0.07f, z + 0.9f * Mathf.Sin((1f - i / 4f) * 2.2f)));
                }
                path.Add(new Vector3(rim + 0.1f, top + 0.05f, z));
                float outer = rim + 0.45f;
                for (int i = 0; i <= 4; i++)
                {
                    float y = Mathf.Lerp(top - 0.75f, river, i / 4f);
                    outer = Mathf.Max(outer, Face(y) + 0.3f);
                    path.Add(new Vector3(outer + 0.22f * i, y, z));
                }
                Debug.Log($"NIVEAU01_CASCADE {id} : falaise {box.min:0.0} à {box.max:0.0}, dessus {top:0.00}, bord {rim:0.00}, rivière {river:0.00} ; tracé " + string.Join(" ", path.Select(p => p.ToString("0.0"))));
                Object.DestroyImmediate(probe.gameObject);
                float run = rim - back;
                Niveau02Builder.Fall(fall, "M1_Chute_" + id, path.ToArray(), Vector3.forward,
                    w => w < run ? Mathf.Lerp(0.45f, FallHalf * 0.8f, Mathf.SmoothStep(0f, 1f, w / run)) : Mathf.Lerp(FallHalf * 0.8f, FallHalf * 1.1f, (w - run) / 8f),
                    0.5f, TurquoiseFall(id, run, river));
                if (mist) Foam(mist, new Vector3(outer + 0.9f, river + 0.05f, z));      // une boule blanche devient une écume qui s'étale sur la rivière
            }
            var scroll = all.FirstOrDefault(t => t && t.name == "Defilement_M_Cascade");      // la nouvelle matière coule toute seule
            if (scroll) Object.DestroyImmediate(scroll.gameObject);
        }

        const float FallHalf = 2f;

        /// <summary>Écume du pied : disque posé sur la rivière, centré sous la chute ; UV en mètres (en travers, vers l'avant).</summary>
        static void Foam(Transform piece, Vector3 at)
        {
            const int Seg = 32;
            var size = new Vector2(3.9f, 2.9f);
            piece.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var k = piece.parent ? piece.parent.lossyScale : Vector3.one;
            piece.localScale = new Vector3(1f / k.x, 1f / k.y, 1f / k.z);
            var v = new List<Vector3> { at }; var uv = new List<Vector2> { Vector2.zero }; var tris = new List<int>();
            for (int i = 0; i < Seg; i++)
            {
                float a = i * Mathf.PI * 2f / Seg;
                var q = new Vector2(Mathf.Cos(a) * size.x, Mathf.Sin(a) * size.y);
                v.Add(at + new Vector3(q.y, 0f, q.x)); uv.Add(q);
                tris.AddRange(new[] { 0, 1 + i, 1 + (i + 1) % Seg });
            }
            var mesh = new Mesh();
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string path = $"{ArtDir}/Materials/M_Ecume_Pied.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Chameleo/EcumePied")) { name = "M_Ecume_Pied" }, path);
            m.SetVector("_Size", size);
            m.SetFloat("_Wide", FallHalf);
            m.renderQueue = 2994;
            EditorUtility.SetDirty(m);
            Niveau02Builder.Dress(piece, Niveau02Builder.SaveMesh(mesh, "M1_" + piece.name), m);
            piece.gameObject.SetActive(true);
        }

        static Material TurquoiseFall(string id, float lip, float river)
        {
            string path = $"{ArtDir}/Materials/M_Chute_Foret_{id}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Chameleo/CascadeGrotte")) { name = "M_Chute_Foret_" + id }, path);
            m.SetTexture("_Flux", AssetDatabase.LoadAssetAtPath<Texture2D>(ChameleoSetup.Root + "/Art/Niveau02/Textures/T_Nappe_Flux.png"));
            m.SetColor("_Deep", new Color(0.08f, 0.52f, 0.6f));
            m.SetColor("_Body", new Color(0.36f, 0.85f, 0.88f));
            m.SetColor("_Foam", new Color(0.93f, 1f, 1f));
            m.SetFloat("_Alpha", 0.95f);
            m.SetFloat("_Speed", 0.5f);
            m.SetFloat("_FootTop", -100f);
            m.SetFloat("_FootEnd", -120f);
            m.SetFloat("_Repeat", 0.8f);
            m.SetFloat("_Edge", 1.6f);
            m.SetFloat("_LipAt", lip);
            m.SetFloat("_Splash", river);
            m.renderQueue = 2995;                                               // après la rivière et son écume, avant les panneaux (la combinaison du Gardien se lit devant)
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
