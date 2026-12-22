using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>
    /// Trajets imposés (langue, bousculade, rassemblement final) qui ne traversent pas le décor. Ces déplacements se font sans le
    /// CharacterController (sinon un rebord bloquerait le caméléon à mi-chemin) : on teste donc le corps du caméléon le long du trajet,
    /// une capsule au-dessus de la hauteur de marche (le sol, les marches et le simple contact contre un mur ne gênent pas).
    /// </summary>
    public static class BodyPath
    {
        const float Shrink = 0.9f, AboveStep = 0.02f, ArcStep = 0.4f, LeapMax = 3.2f;
        const int ArcSamples = 10;

        static void Body(CharacterController cc, Vector3 feet, out Vector3 low, out Vector3 high, out float radius)
        {
            radius = cc.radius * Shrink;
            float bottom = cc.stepOffset + AboveStep + radius;
            low = feet + Vector3.up * bottom;
            high = feet + Vector3.up * Mathf.Max(bottom, cc.height - radius);
        }

        /// <summary>Le corps peut-il aller tout droit de <paramref name="from"/> à <paramref name="to"/> (positions des pieds) ?</summary>
        public static bool Clear(CharacterController cc, Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.001f) return true;
            Body(cc, from, out var low, out var high, out float radius);
            // CapsuleCastAll compte aussi un objet déjà touché au départ (un socle contre lequel on se tient) : CapsuleCast l'ignorerait
            return Physics.CapsuleCastAll(low, high, radius, d / length, length, Layers.SolidMask, QueryTriggerInteraction.Ignore).Length == 0;
        }

        /// <summary>Le corps tient-il à cet endroit (pieds en <paramref name="feet"/>) sans être dans un objet solide ?</summary>
        public static bool Free(CharacterController cc, Vector3 feet)
        {
            Body(cc, feet, out var low, out var high, out float radius);
            return !Physics.CheckCapsule(low, high, radius, Layers.SolidMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Toute la ligne brisée est-elle libre ?</summary>
        public static bool Clear(CharacterController cc, IList<Vector3> path)
        {
            for (int i = 1; i < path.Count; i++)
                if (!Clear(cc, path[i - 1], path[i])) return false;
            return true;
        }

        /// <summary>Bond de <paramref name="a"/> à <paramref name="b"/>, en arc de hauteur <paramref name="height"/>.</summary>
        public static List<Vector3> Arc(Vector3 a, Vector3 b, float height)
        {
            var arc = new List<Vector3>(ArcSamples + 1);
            for (int i = 0; i <= ArcSamples; i++)
            {
                float k = i / (float)ArcSamples;
                arc.Add(Vector3.Lerp(a, b, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * height);
            }
            return arc;
        }

        /// <summary>Le plus bas des bonds libres, de <paramref name="min"/> à <paramref name="max"/> de haut ; null si aucun ne passe.</summary>
        public static List<Vector3> ClearArc(CharacterController cc, Vector3 a, Vector3 b, float min, float max)
        {
            for (float h = min; h <= max + 0.001f; h += ArcStep)
            {
                var arc = Arc(a, b, h);
                if (Clear(cc, arc)) return arc;
            }
            return null;
        }

        /// <summary>
        /// Trajet au sol vers <paramref name="to"/> : tout droit si rien ne gêne ; sinon le chemin du NavMesh, qui contourne le décor
        /// (un petit bond là où il frôle un socle ou un rocher) ; sinon un bond en arc ; sinon monter, passer par-dessus et redescendre
        /// (départ perché sur un rocher). Repli : tout droit (jamais bloqué).
        /// </summary>
        public static List<Vector3> Route(CharacterController cc, Vector3 from, Vector3 to)
        {
            var route = Search(cc, from, to);
            if (route != null) return route;
            // départ collé contre un objet (un socle de la finale) : CapsuleCastAll le compte sur tous les trajets, aucun n'était libre et
            // le corps gardait la ligne droite, au travers. Il s'en écarte d'abord d'un petit pas vers une place libre, puis on cherche.
            foreach (var free in Around(cc, from))
            {
                route = Search(cc, free, to);
                if (route == null) continue;
                route.Insert(0, from);
                return route;
            }
            return new List<Vector3> { from, to };
        }

        static List<Vector3> Search(CharacterController cc, Vector3 from, Vector3 to)
        {
            if (Clear(cc, from, to)) return new List<Vector3> { from, to };
            return NavRoute(cc, from, to) ?? ClearArc(cc, from, to, 0.4f, 3.2f) ?? ClearLeap(cc, from, to);
        }

        const float UnstickStep = 0.15f, UnstickMax = 0.6f;
        const int UnstickDirections = 12;

        /// <summary>Places libres autour d'un départ collé contre le décor, de la plus proche à la plus lointaine (0,6 m au plus).</summary>
        static IEnumerable<Vector3> Around(CharacterController cc, Vector3 from)
        {
            for (float r = UnstickStep; r <= UnstickMax + 0.001f; r += UnstickStep)
                for (int i = 0; i < UnstickDirections; i++)
                {
                    var p = from + Quaternion.Euler(0f, i * 360f / UnstickDirections, 0f) * Vector3.forward * r;
                    if (Free(cc, p)) yield return p;
                }
        }

        static List<Vector3> NavRoute(CharacterController cc, Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(from, out var a, 1.5f, NavMesh.AllAreas)) return null;
            if (!NavMesh.SamplePosition(to, out var b, 2.5f, NavMesh.AllAreas)) return null;
            var nav = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, nav) || nav.status != NavMeshPathStatus.PathComplete) return null;
            var points = new List<Vector3> { from };
            for (int i = 1; i < nav.corners.Length; i++) points.Add(OnGround(nav.corners[i]));
            points.Add(to);
            var route = new List<Vector3> { from };
            for (int i = 1; i < points.Count; i++)
            {
                if (Clear(cc, points[i - 1], points[i])) { route.Add(points[i]); continue; }
                var hop = ClearArc(cc, points[i - 1], points[i], 0.3f, 2f);   // le NavMesh frôle le décor de plus près que le corps
                if (hop == null) return null;
                for (int j = 1; j < hop.Count; j++) route.Add(hop[j]);
            }
            return route;
        }

        /// <summary>Monter, passer au-dessus de ce qui gêne, redescendre sur l'arrivée ; null si rien ne passe.</summary>
        static List<Vector3> ClearLeap(CharacterController cc, Vector3 from, Vector3 to)
        {
            for (float h = ArcStep; h <= LeapMax + 0.001f; h += ArcStep)
            {
                float top = Mathf.Max(from.y, to.y) + h;
                var leap = new List<Vector3> { from, new Vector3(from.x, top, from.z), new Vector3(to.x, top, to.z), to };
                if (Clear(cc, leap)) return leap;
            }
            return null;
        }

        /// <summary>Le NavMesh flotte un peu au-dessus ou au-dessous du sol réel : on recolle le point au sol.</summary>
        static Vector3 OnGround(Vector3 p)
        {
            return Physics.Raycast(p + Vector3.up, Vector3.down, out var hit, 2f, Layers.SolidMask, QueryTriggerInteraction.Ignore)
                ? hit.point : p;
        }

        public static float Length(IList<Vector3> path)
        {
            float length = 0f;
            for (int i = 1; i < path.Count; i++) length += Vector3.Distance(path[i - 1], path[i]);
            return length;
        }

        /// <summary>Point situé à <paramref name="distance"/> du départ, le long de la ligne brisée.</summary>
        public static Vector3 Along(IList<Vector3> path, float distance)
        {
            if (path.Count == 0) return Vector3.zero;
            for (int i = 1; i < path.Count; i++)
            {
                float leg = Vector3.Distance(path[i - 1], path[i]);
                if (distance <= leg) return leg > 1e-5f ? Vector3.Lerp(path[i - 1], path[i], distance / leg) : path[i];
                distance -= leg;
            }
            return path[path.Count - 1];
        }
    }
}
