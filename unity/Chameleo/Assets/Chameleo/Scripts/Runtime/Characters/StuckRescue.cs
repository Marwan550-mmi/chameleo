using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>
    /// Secours d'un caméléon tombé dans un creux du décor ou coincé entre deux rochers : après quelques secondes, il revient à son dernier
    /// endroit sûr. Avant (24/12), seul un vide de 40 m ramenait un joueur, et les bots comptaient sur leur recherche de chemin.
    /// Trois conditions ensemble pour un creux : nettement plus bas que le dernier endroit sur le chemin, aucun chemin à pied pour en repartir,
    /// et assez de temps pour avoir essayé d'en sortir seul.
    /// </summary>
    public class StuckRescue
    {
        const float Interval = 0.5f, Drop = 1.5f, WedgeRadius = 0.6f;             // un saut remonte 1,5 m : moins profond, on en sort seul
        const float NavReach = 0.6f, NavHeight = 0.5f;

        readonly ChameleonCharacter owner;
        readonly NavMeshPath path = new NavMeshPath();
        float next, lost, wedged, wayHeight = float.NaN;
        Vector3 anchor;

        public StuckRescue(ChameleonCharacter c) => owner = c;

        /// <summary>Nouvelle place (reprise, changement de palier) : on repart de zéro.</summary>
        public void Reset() { lost = wedged = 0f; wayHeight = float.NaN; anchor = owner.Feet; }

        /// <summary>À chaque image ; vrai quand il faut le ramener.</summary>
        public bool Tick()
        {
            if (Time.time < next) return false;
            float dt = Mathf.Min(Time.time - next + Interval, 2f * Interval);
            next = Time.time + Interval;
            if (owner.State != CharacterState.Normal || owner.IsRespawning || owner.InputLocked) { lost = wedged = 0f; return false; }
            Vector3 feet = owner.Feet;
            var motor = owner.Motor;

            // coincé entre deux parois : jamais au sol (le saut est refusé), et il ne tombe pas non plus, même s'il se débat
            if (motor.IsGrounded || (feet - anchor).sqrMagnitude > WedgeRadius * WedgeRadius) { wedged = 0f; anchor = feet; }
            else wedged += dt;

            bool low = !float.IsNaN(wayHeight) && feet.y < wayHeight - Drop;
            var g = motor.IsGrounded ? motor.GroundCollider : null;
            if (g && (g.gameObject.layer != Layers.Ground || g.GetComponentInParent<UnsafeGround>())) lost = 0f;          // appui d'épreuve
            else if (g && OnNavMesh(feet, out var at) && (!low || LeadsBack(at))) { lost = 0f; wayHeight = feet.y; }
            else lost = low ? lost + dt : 0f;                    // en l'air aussi : dans un creux, il saute sans arrêt

            if (lost < GameplayTuning.PitDelay && wedged < GameplayTuning.WedgedDelay) return false;
            Reset();
            return true;
        }

        static bool OnNavMesh(Vector3 feet, out Vector3 at)
        {
            bool found = NavMesh.SamplePosition(feet, out var hit, NavReach, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - feet.y) < NavHeight;
            at = hit.position;
            return found;
        }

        /// <summary>De là, on rejoint à pied un départ ou une sortie de palier : c'est un autre étage du parcours, pas un creux.</summary>
        bool LeadsBack(Vector3 at)
        {
            var level = LevelDirector.Current;
            if (!level || level.zones.Length == 0) return true;
            foreach (var z in level.zones)
            {
                if (!z) continue;
                if (z.exitPoint && Reaches(at, z.exitPoint.position)) return true;
                if (!z.checkpoint) continue;
                foreach (var p in z.checkpoint.points) if (p && Reaches(at, p.position)) return true;
            }
            return false;
        }

        bool Reaches(Vector3 from, Vector3 to) => NavMesh.SamplePosition(to, out var hit, 2f, NavMesh.AllAreas)
            && NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
    }
}
