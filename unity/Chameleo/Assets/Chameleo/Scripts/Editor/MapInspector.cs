using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Outil de réglage du level design : carte des hauteurs (ASCII) d'une zone de la map 2, lue sur les collisions.
    /// « ~ » sol sous l'eau, « - » plus bas que la zone, « . » sol de la zone, « + » une marche plus haut, « # » mur ou falaise.
    /// </summary>
    public static class MapInspector
    {
        [MenuItem("Chaméléo/Outils/Cartes des hauteurs de la map 2")]
        public static void Run()
        {
            EditorSceneManager.OpenScene(Niveau02Builder.ScenePath);
            Physics.SyncTransforms();
            var sb = new StringBuilder();
            Map(sb, "Salle 3 (bassin, paliers 4-5)", -22f, 30f, 96f, 140f, 7f, 6.3f);
            Map(sb, "Salle 4 sud (palier 6)", 2f, 36f, 144f, 162f, 10.5f, 8.3f);
            Map(sb, "Salle 1 (paliers 1-2)", -18f, 20f, -6f, 46f, 0f, -0.45f);
            File.WriteAllText("Logs/cartes_hauteurs.txt", sb.ToString());
            Debug.Log("MAP_INSPECTOR_DONE");
        }

        /// <summary>Matériaux réellement posés sur les objets d'une scène (contrôle de l'import FBX) → Logs/materiaux_scene.txt.
        /// Scène par la variable d'environnement CHAMELEO_SCENE, filtre de noms par CHAMELEO_FILTRE (séparés par des virgules).</summary>
        public static void DumpMaterials()
        {
            string scene = System.Environment.GetEnvironmentVariable("CHAMELEO_SCENE") ?? Niveau01Builder.ScenePath;
            string[] filters = (System.Environment.GetEnvironmentVariable("CHAMELEO_FILTRE") ?? "").Split(',').Where(f => f.Length > 0).ToArray();
            EditorSceneManager.OpenScene(scene);
            var sb = new StringBuilder();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (filters.Length > 0 && !filters.Any(f => r.name.StartsWith(f))) continue;
                var mf = r.GetComponent<MeshFilter>();
                var mesh = mf ? mf.sharedMesh : null;
                sb.AppendLine($"{r.name} | maillage {(mesh ? mesh.name : "-")} sous-maillages {(mesh ? mesh.subMeshCount : 0)} | " +
                              string.Join(", ", r.sharedMaterials.Select(m => m ? m.name : "null")));
            }
            File.WriteAllText("Logs/materiaux_scene.txt", sb.ToString());
            Debug.Log("MAP_INSPECTOR_MATERIAUX_DONE");
        }

        /// <summary>
        /// Audit des décors des quatre maps de la campagne → Logs/audit_decor.txt : décors en relief (rochers, colonnes, piliers, troncs,
        /// plus de 0,9 m de haut) posés sur une zone où l'on marche (NavMesh) sans collision, que les caméléons traversent donc à l'écran.
        /// </summary>
        public static void AuditDecor()
        {
            var sb = new StringBuilder();
            foreach (var scene in new[] { Niveau01Builder.ScenePath, Niveau02Builder.ScenePath, Niveau03LumiereBuilder.ScenePath, Niveau04Builder.ScenePath })
            {
                EditorSceneManager.OpenScene(scene);
                Physics.SyncTransforms();
                var found = new System.Collections.Generic.List<string>();
                foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    int layer = r.gameObject.layer;
                    if (layer == Layers.Character || layer == Layers.Gameplay || layer == Layers.Water || layer == Layers.Ground) continue;
                    if (r.GetComponentInParent<Collider>() || r.GetComponentInParent<ChameleonCharacter>() || r.GetComponentInParent<TrailSign>()) continue;
                    var b = r.bounds;
                    float wide = Mathf.Max(b.size.x, b.size.z);
                    if (b.size.y < 0.9f || wide > 12f || b.size.y < 0.3f * wide) continue;           // relief isolé, ni sol ni grand massif
                    if (r.sharedMaterials.Any(m => !m || m.renderQueue >= 2900)) continue;         // brumes, rais, effets
                    int inside = 0;
                    foreach (var k in new[] { Vector2.zero, new Vector2(0.3f, 0.3f), new Vector2(-0.3f, 0.3f), new Vector2(0.3f, -0.3f), new Vector2(-0.3f, -0.3f) })
                    {
                        var p = new Vector3(b.center.x + k.x * b.size.x, b.min.y + 0.2f, b.center.z + k.y * b.size.z);
                        if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 0.3f, UnityEngine.AI.NavMesh.AllAreas)
                            && hit.position.y > b.min.y - 0.6f && hit.position.y < b.min.y + Mathf.Min(1.5f, b.size.y)) inside++;
                    }
                    if (inside >= 2) found.Add($"  {r.name} ({b.center.x:0.0}, {b.min.y:0.0}, {b.center.z:0.0}) taille {b.size.x:0.0} × {b.size.y:0.0} × {b.size.z:0.0}");
                }
                sb.AppendLine($"== {Path.GetFileNameWithoutExtension(scene)} : {found.Count} décors en relief sur une zone de marche, sans collision");
                foreach (var g in found.GroupBy(f => f.Trim().Split('_', ' ')[0] + "_" + (f.Trim().Split('_').Length > 1 ? f.Trim().Split('_')[1] : "")).OrderByDescending(g => g.Count()))
                    sb.AppendLine($" {g.Key} ×{g.Count()}");
                foreach (var f in found.Take(60)) sb.AppendLine(f);
            }
            File.WriteAllText("Logs/audit_decor.txt", sb.ToString());
            Debug.Log("MAP_INSPECTOR_AUDIT_DECOR_DONE");
        }

        /// <summary>
        /// Vues de la map 1 sur chaque palier, sous deux angles de caméra → Logs/vues_angle/ : l'ancien angle (dans l'axe du parcours,
        /// « axe ») et celui du jeu, repris du Blender de référence (de côté, `qa/vues_jeu.py`).
        /// </summary>
        public static void VuesAngleCamera()
        {
            EditorSceneManager.OpenScene(Niveau01Builder.ScenePath);
            var director = Object.FindFirstObjectByType<LevelDirector>();
            var cam = new GameObject("Camera_Vues").AddComponent<Camera>();
            cam.fieldOfView = 32.3f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 400f;
            var views = new (string name, Vector3 offset)[] { ("axe", new Vector3(0f, 14f, -11.5f)), ("jeu", Niveau01Builder.CameraOffset) };
            for (int i = 0; i < director.zones.Length; i++)
            {
                var focus = director.zones[i].transform.position;
                foreach (var (name, offset) in views)
                {
                    cam.transform.SetPositionAndRotation(focus + offset * 1.15f, Quaternion.LookRotation(-offset.normalized, Vector3.up));
                    ChameleoSetup.Capture(cam, $"Logs/vues_angle/p{i + 1}_{name}.png");
                }
            }
            Object.DestroyImmediate(cam.gameObject);
            Debug.Log("MAP_INSPECTOR_VUES_ANGLE_DONE");
        }

        /// <summary>Géométrie du palier « La branche » de la map 1 (pont-levis dressé, branche, accroche, sol des deux rives)
        /// → Logs/palier_branche.txt : sert à placer le balancement à côté du pont dressé.</summary>
        public static void PalierBranche()
        {
            EditorSceneManager.OpenScene(Niveau01Builder.ScenePath);
            Physics.SyncTransforms();
            var sb = new StringBuilder();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!(t.name.Contains("Z2_") || t.name.Contains("Branche") || t.name.Contains("Pont")) || t.name.Contains("Z4") || t.name.Contains("Gardien")) continue;
                var rs = t.GetComponentsInChildren<Renderer>(true);
                var cs = t.GetComponents<Collider>();
                string bounds = "";
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    bounds = $" rendu min {b.min:F2} max {b.max:F2}";
                }
                string col = cs.Length > 0 ? $" collision {cs[0].GetType().Name} {cs[0].bounds.min:F2}→{cs[0].bounds.max:F2} actif {cs[0].enabled}" : "";
                sb.AppendLine($"{t.name} pos {t.position:F2}{bounds}{col}");
            }
            Map(sb, "Rives de la branche (x latéral, z le long du sentier)", -5f, 5f, 27f, 39f, 0f, -2f);
            File.WriteAllText("Logs/palier_branche.txt", sb.ToString());
            Debug.Log("MAP_INSPECTOR_BRANCHE_DONE");
        }

        static void Map(StringBuilder sb, string title, float x0, float x1, float z0, float z1, float floor, float waterY)
        {
            int mask = 1 << LayerMask.NameToLayer(Layers.GroundName);
            sb.AppendLine($"== {title} : x {x0}..{x1} (gauche → droite), z {z1}..{z0} (haut → bas), sol {floor}, eau {waterY}");
            for (float z = z1; z >= z0; z -= 1f)
            {
                sb.Append($"{z,6:0} ");
                for (float x = x0; x <= x1; x += 1f)
                {
                    var hits = Physics.RaycastAll(new Vector3(x, 80f, z), Vector3.down, 200f, mask, QueryTriggerInteraction.Ignore);
                    if (hits.Length == 0) { sb.Append(' '); continue; }
                    float y = hits.Max(h => h.point.y);
                    sb.Append(y < waterY - 0.2f ? '~' : y < floor - 0.4f ? '-' : y <= floor + 0.3f ? '.' : y <= floor + 1.0f ? '+' : '#');
                }
                sb.AppendLine();
            }
            sb.Append("       ");
            for (float x = x0; x <= x1; x += 1f) sb.Append(Mathf.RoundToInt(x) % 5 == 0 ? '|' : ' ');
            sb.AppendLine();
        }
    }
}
