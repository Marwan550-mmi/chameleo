using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Pose les trois éclats de couleur d'une map (décembre 2026), après la cuisson du NavMesh : dans trois paliers répartis sur la map
    /// (jamais la finale), au recoin le plus à l'écart du trajet entre l'entrée et la sortie du palier — souvent un bout de chemin qui ne
    /// menait nulle part — mais toujours atteignable à pied depuis l'entrée. Sortes : libre, gangue (Force de Caléo), fleurs jumelles.
    /// </summary>
    internal static class SecretsBuilder
    {
        const int Samples = 320;
        const float Margin = 14f, MinDetour = 3.5f, MaxDetour = 15f, KeepAway = 2.6f, FlowerGap = 1.9f;

        internal static int Place(PuzzleZone[] zones)
        {
            var playable = zones.Where(z => z && !(z is Level02.RainbowFinale)).ToList();
            if (playable.Count == 0) return 0;
            var picks = new List<int>();
            foreach (float f in new[] { 0.15f, 0.5f, 0.85f })
            {
                int i = Mathf.Clamp(Mathf.RoundToInt(f * (playable.Count - 1)), 0, playable.Count - 1);
                if (!picks.Contains(i)) picks.Add(i);
            }
            for (int i = 0; picks.Count < ColorShard.PerMap && i < playable.Count; i++) if (!picks.Contains(i)) picks.Add(i);
            picks.Sort();
            var avoid = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c => c.gameObject.layer == Layers.Gameplay).Select(c => c.bounds).ToList();
            int placed = 0;
            for (int slot = 0; slot < picks.Count && slot < ColorShard.PerMap; slot++)
            {
                var zone = playable[picks[slot]];
                var seal = (ColorShard.Seal)(slot % 3);
                if (!FindNook(zone, avoid, seal == ColorShard.Seal.TwinFlowers, slot, out Vector3 spot, out Vector3 side))
                {
                    Debug.LogWarning($"ECLATS aucun recoin atteignable dans « {zone.title} »");
                    continue;
                }
                var go = new GameObject($"Eclat_De_Couleur_{slot + 1}");
                go.transform.SetParent(zone.transform, true);
                go.transform.position = spot;
                var shard = go.AddComponent<ColorShard>();
                shard.slot = slot;
                shard.seal = seal;
                if (seal == ColorShard.Seal.TwinFlowers)
                    shard.flowers = new[] { Flower(go.transform, spot + side * FlowerGap, 1), Flower(go.transform, spot - side * FlowerGap, 2) };
                avoid.Add(new Bounds(spot, Vector3.one * 3f));
                placed++;
                Debug.Log($"ECLATS {slot + 1} ({seal}) dans « {zone.title} » en {spot}");
            }
            return placed;
        }

        static PressureFlower Flower(Transform parent, Vector3 at, int n)
        {
            NavMesh.SamplePosition(at, out var hit, 1f, NavMesh.AllAreas);
            var go = new GameObject("Fleur_Plaque_" + n);
            go.transform.SetParent(parent, true);
            go.transform.position = hit.hit ? hit.position : at;
            return go.AddComponent<PressureFlower>();
        }

        static bool FindNook(PuzzleZone zone, List<Bounds> avoid, bool needsFlowers, int seed, out Vector3 spot, out Vector3 side)
        {
            spot = side = Vector3.zero;
            Vector3 a = zone.checkpoint && zone.checkpoint.points.Length > 0 && zone.checkpoint.points[0] ? zone.checkpoint.points[0].position : zone.transform.position;
            Vector3 b = zone.exitPoint ? zone.exitPoint.position : a + Vector3.forward * 20f;
            if (!NavMesh.SamplePosition(a, out var startHit, 3f, NavMesh.AllAreas)) return false;
            var box = new Bounds(a, Vector3.zero);
            box.Encapsulate(b);
            box.Expand(new Vector3(Margin * 2f, 8f, Margin * 2f));
            var rng = new System.Random(1000 + seed * 37 + zone.index * 11);
            var path = new NavMeshPath();
            float best = -1f, straight = Flat(b - a);
            for (int i = 0; i < Samples; i++)
            {
                var p = new Vector3(Lerp(rng, box.min.x, box.max.x), Lerp(rng, box.min.y, box.max.y), Lerp(rng, box.min.z, box.max.z));
                if (!NavMesh.SamplePosition(p, out var hit, 2.5f, NavMesh.AllAreas)) continue;
                Vector3 q = hit.position;
                float detour = DistanceToSegment(q, a, b);
                if (detour < MinDetour || detour > MaxDetour) continue;
                if (avoid.Any(g => { var e = g; e.Expand(KeepAway * 2f); return e.Contains(q); })) continue;
                Vector3 s = Vector3.Cross(Vector3.up, (q - a).normalized).normalized;
                if (needsFlowers && !(Walkable(q + s * FlowerGap, q.y) && Walkable(q - s * FlowerGap, q.y))) continue;
                if (!Walkable(q + Vector3.forward * 0.8f, q.y) || !Walkable(q - Vector3.forward * 0.8f, q.y)) continue;   // pas au bord du vide
                if (!NavMesh.CalculatePath(startHit.position, q, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                float length = 0f;
                for (int k = 1; k < path.corners.Length; k++) length += Vector3.Distance(path.corners[k - 1], path.corners[k]);
                if (length > straight * 2.5f + 40f) continue;                 // un recoin du palier, pas l'autre bout de la map
                float score = detour + (float)rng.NextDouble();
                if (score <= best) continue;
                best = score;
                spot = q;
                side = s;
            }
            return best > 0f;
        }

        static bool Walkable(Vector3 p, float y) => NavMesh.SamplePosition(p, out var h, 0.5f, NavMesh.AllAreas) && Mathf.Abs(h.position.y - y) < 0.5f;
        static float Lerp(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 P = new Vector2(p.x, p.z), A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z);
            Vector2 ab = B - A;
            float t = ab.sqrMagnitude > 0.001f ? Mathf.Clamp01(Vector2.Dot(P - A, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(P, A + ab * t);
        }
    }
}
