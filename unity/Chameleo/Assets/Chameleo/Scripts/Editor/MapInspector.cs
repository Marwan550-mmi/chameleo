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
