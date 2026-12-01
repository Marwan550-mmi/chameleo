using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo.EditorTools
{
    /// <summary>Relevé de contrôle de la map 3 : sol sous les points de passage des bots (rayons comme BotBrain.SafeAhead) et NavMesh.</summary>
    public static class Niveau03Probe
    {
        [MenuItem("Chaméléo/Outils/Relevé de la map 3")]
        public static void Probe()
        {
            EditorSceneManager.OpenScene(Niveau03Builder.ScenePath);
            Physics.SyncTransforms();
            var sb = new StringBuilder();
            for (float z = 27.5f; z <= 32.01f; z += 0.5f)
            {
                sb.Append($"z={z:0.0} :");
                for (float x = -2.5f; x <= 3.01f; x += 0.5f)
                {
                    var probe = new Vector3(x, 0.6f, z);
                    bool hit = Physics.Raycast(probe, Vector3.down, out var h, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
                    bool nav = NavMesh.SamplePosition(new Vector3(x, 0f, z), out var nh, 0.3f, NavMesh.AllAreas);
                    sb.Append(hit ? $" {h.point.y:0.00}{(nav ? "" : "!")}" : (nav ? " X" : " X!"));
                }
                sb.AppendLine();
            }
            var hits = Physics.RaycastAll(new Vector3(0.78f, 0.6f, 30.03f), Vector3.down, 3f, ~0, QueryTriggerInteraction.Collide);
            foreach (var h in hits) sb.AppendLine($"touché {h.collider.name} couche {LayerMask.LayerToName(h.collider.gameObject.layer)} y={h.point.y:0.00} normale={h.normal}");
            System.IO.File.WriteAllText("Logs/releve_niveau03.txt", sb.ToString());
            Debug.Log("NIVEAU03_PROBE_DONE");
        }

        /// <summary>Ce qui touche une capsule de caméléon à la sortie du pont du palier 2 de la map 2.</summary>
        public static void BridgeExitProbe()
        {
            EditorSceneManager.OpenScene(Niveau02Builder.ScenePath);
            Physics.SyncTransforms();
            var sb = new StringBuilder();
            foreach (float z in new[] { 30.6f, 30.9f, 31.2f, 31.5f, 31.9f })
            {
                var p0 = new Vector3(-6.9f, 0.35f + 0.35f, z);
                var hits = Physics.OverlapCapsule(p0, p0 + Vector3.up * 0.3f, 0.35f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
                bool ground = Physics.Raycast(new Vector3(-6.9f, 2f, z), Vector3.down, out var g, 5f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
                sb.AppendLine($"z={z:0.0} sol={(ground ? g.point.y.ToString("0.00") + " " + g.collider.name : "aucun")} contacts: {string.Join(", ", hits.Select(h => h.name))}");
            }
            System.IO.File.WriteAllText("Logs/releve_pont_map2.txt", sb.ToString());
        }

        /// <summary>Taille des objets du décor de la map 4 (réglage de l'estompage par la caméra).</summary>
        public static void Map4DecorSizes()
        {
            EditorSceneManager.OpenScene(Niveau04Builder.ScenePath);
            var sb = new StringBuilder();
            var env = GameObject.Find("Niveau04_Canopee").GetComponentsInChildren<Renderer>(true)
                .Where(r => r.transform.root.name == "Niveau04_Canopee" && r.gameObject.layer == 0).OrderByDescending(r => r.bounds.size.magnitude).Take(30);
            foreach (var r in env) sb.AppendLine($"{r.name} c={r.bounds.center:F0} s={r.bounds.size:F0} parent={r.transform.parent.name}");
            System.IO.File.WriteAllText("Logs/tailles_decor_map4.txt", sb.ToString());
        }

        /// <summary>Gros plan sur le premier serpent de la map 2 (vérification du modèle de l'équipe et de son orientation).</summary>
        [MenuItem("Chaméléo/Outils/Gros plan du serpent")]
        public static void SnakeCloseUp()
        {
            EditorSceneManager.OpenScene(Niveau02Builder.ScenePath);
            var snake = Object.FindObjectsByType<Chameleo.Level02.SnakeSentinel>(FindObjectsSortMode.None).OrderBy(s => s.transform.position.z).First();
            var cam = Camera.main;
            var t = snake.transform;
            cam.transform.position = t.position + t.forward * 3.2f + t.right * 1.6f + Vector3.up * 1.6f;
            cam.transform.LookAt(t.position + Vector3.up * 0.6f);
            ChameleoSetup.Capture(cam, "Logs/captures/n2_serpent_gros_plan.png");
            Debug.Log("SERPENT_CAPTURE_DONE " + t.position + " avant=" + t.forward);
        }
    }
}
