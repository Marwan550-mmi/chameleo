using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>
    /// Derniers endroits sûrs traversés par un caméléon. Après une chute, il reprend là où il en était au lieu de refaire tout le
    /// palier pendant que les autres l'attendent. Un endroit n'est gardé que s'il est sur un sol ordinaire ; il est revérifié au
    /// moment de réapparaître (un pont a pu se relever, un serpent s'approcher).
    /// </summary>
    public class SafeTrail
    {
        const float Step = 1.5f, EdgeMargin = 0.45f, DangerMargin = 3f, SnakeMargin = 1.5f, KeeperMargin = 0.35f;
        const int Max = 24, Progress = 2;

        readonly List<Vector3> spots = new List<Vector3>();
        int returnedAt = -1;                                  // nombre d'endroits gardés à la dernière reprise

        public int Count => spots.Count;
        public void Clear() { spots.Clear(); returnedAt = -1; }

        /// <summary>À chaque image : garde la dernière position sûre du moteur si elle a avancé.</summary>
        public void Record(ChameleonCharacter c)
        {
            if (c.State != CharacterState.Normal || c.IsRespawning || !c.Motor.IsGrounded) return;
            Vector3 p = c.Motor.LastSafePosition;
            if ((p - c.Feet).sqrMagnitude > 1f) return;
            if (spots.Count > 0 && (p - spots[spots.Count - 1]).sqrMagnitude < Step * Step) return;
            spots.Add(p);
            if (spots.Count <= Max) return;
            spots.RemoveAt(0);
            returnedAt = Mathf.Max(-1, returnedAt - 1);
        }

        /// <summary>
        /// Endroit sûr le plus récent, s'il est plus avancé que le point de contrôle. Retombé sans avoir vraiment progressé depuis la
        /// dernière reprise : cet endroit ne convient pas, on remonte au précédent (jamais de chutes en boucle).
        /// </summary>
        public bool TryFind(Vector3 checkpoint, PuzzleZone zone, out Vector3 spot)
        {
            spot = checkpoint;
            if (returnedAt > 0 && spots.Count < returnedAt + Progress) spots.RemoveRange(returnedAt - 1, spots.Count - returnedAt + 1);
            for (int i = spots.Count - 1; i >= 0; i--)
            {
                Vector3 p = spots[i];
                if (!Ahead(p, checkpoint, zone)) break;
                if (!Standable(ref p) || Threatened(p)) continue;
                spots.RemoveRange(i + 1, spots.Count - i - 1);
                returnedAt = spots.Count;
                spot = p;
                return true;
            }
            Clear();                                          // retour au point de contrôle : la trace repart de là
            return false;
        }

        /// <summary>Endroit sûr à côté du coéquipier le plus en arrière parmi ceux qui ont dépassé le point de contrôle.</summary>
        public static bool TryBesideTeam(ChameleonCharacter self, Vector3 checkpoint, PuzzleZone zone, out Vector3 spot)
        {
            spot = checkpoint;
            float nearest = float.MaxValue;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c == self || c.IsRespawning || c.State != CharacterState.Normal || !c.Motor.IsGrounded || !Ahead(c.Feet, checkpoint, zone)) continue;
                float d = Flat(c.Feet - checkpoint);
                if (d >= nearest) continue;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = c.Feet + Quaternion.Euler(0f, 180f + 45f * i, 0f) * Vector3.forward * 0.9f;
                    if (!Standable(ref p) || Threatened(p)) continue;
                    spot = p;
                    nearest = d;
                    break;
                }
            }
            return nearest < float.MaxValue;
        }

        static bool Ahead(Vector3 p, Vector3 checkpoint, PuzzleZone zone)
        {
            if (!zone) return false;
            if (zone.exitLine) return Vector3.Dot(p - checkpoint, zone.exitLine.forward) > Step;
            if (!zone.exitPoint) return false;
            return Flat(zone.exitPoint.position - p) < Flat(zone.exitPoint.position - checkpoint) - Step;
        }

        /// <summary>Le sol est toujours là, stable, au sec et pas au bord du vide.</summary>
        static bool Standable(ref Vector3 p)
        {
            if (!Physics.Raycast(p + Vector3.up * 0.8f, Vector3.down, out var hit, 1.4f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < 0.7f || hit.collider.gameObject.layer != Layers.Ground || hit.collider.GetComponentInParent<UnsafeGround>()) return false;
            foreach (var w in Registry<WaterVolume>.All) if (w && w.Contains(hit.point) && hit.point.y < w.surfaceY) return false;
            if (!NavMesh.SamplePosition(hit.point, out var nav, 0.6f, NavMesh.AllAreas)) return false;
            if (NavMesh.FindClosestEdge(nav.position, out var edge, NavMesh.AllAreas) && edge.distance < EdgeMargin) return false;
            p = hit.point + Vector3.up * 0.05f;
            return true;
        }

        static bool Threatened(Vector3 p)
        {
            foreach (var d in Registry<IDanger>.All)
            {
                if (d == null || !d.IsDangerActive) continue;
                if (d is Level02.SnakeSentinel { warnsFirst: true } keeper)            // son terrain est connu : juste à côté, on est tranquille
                {
                    if (keeper.CouldReach(p, KeeperMargin)) return true;
                    continue;
                }
                float reach = d is Level02.SnakeSentinel s ? s.viewDistance + SnakeMargin : DangerMargin;
                if (Flat(d.DangerPosition - p) < reach || d.Threatens(p, 1.5f)) return true;
            }
            return false;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
