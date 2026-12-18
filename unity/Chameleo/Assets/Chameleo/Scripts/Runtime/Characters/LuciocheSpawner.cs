using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>
    /// Place les lucioches (monstres volants) au chargement d'un niveau, sans modifier les scènes :
    /// une au-dessus du gué de pierres fragiles et une au-dessus de chaque pont de dalles qui s'effondrent.
    /// Elles patrouillent dans l'axe du passage, assez haut pour être esquivées (saut, camouflage, bouclier).
    /// </summary>
    public static class LuciocheSpawner
    {
        const float Height = 2.4f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Object.FindFirstObjectByType<Lucioche>()) return;
            var root = new GameObject("Lucioches").transform;
            Place(root, Positions(Object.FindObjectsByType<Chameleo.Level01.FordStone>(FindObjectsSortMode.None)));
            Place(root, Positions(Object.FindObjectsByType<CollapsingTile>(FindObjectsSortMode.None)));
            if (root.childCount == 0) Object.Destroy(root.gameObject);
        }

        static List<Vector3> Positions<T>(T[] items) where T : Component
        {
            var list = new List<Vector3>();
            foreach (var i in items) list.Add(i.transform.position);
            return list;
        }

        /// <summary>Une lucioche au centre du groupe, qui va et vient le long de sa plus grande longueur.</summary>
        static void Place(Transform root, List<Vector3> points)
        {
            if (points.Count < 2) return;
            var b = new Bounds(points[0], Vector3.zero);
            foreach (var p in points) b.Encapsulate(p);
            var dir = b.size.x >= b.size.z ? Vector3.right : Vector3.forward;
            float range = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z) * 0.5f, 2f, 6f);
            Lucioche.Spawn(root, b.center + Vector3.up * Height, dir, range);
        }
    }
}
