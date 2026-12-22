using System.Linq;
using Chameleo.Level01;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Les repères au sol sont le seul rappel des pouvoirs attendus : chaque épreuve qui en demande a le sien, sur toutes les maps.
    /// Ceux que la scène contient déjà sont gardés ; il en est posé un là où il manque, juste devant l'arrivée de l'équipe.
    /// </summary>
    public static class PowerSigns
    {
        const float Probe = 3f, Flat = 0.35f, Foot = 0.15f;
        static readonly float[] Aheads = { 1.6f, 0.8f, 0f, 2.6f, 4f, 6f, 8f, 10f, 12f }, Sides = { 0f, -1f, 1f, -2f, 2f };
        static readonly CharacterId[] Shelter = { CharacterId.Caleon };

        /// <summary>Pouvoirs attendus par l'épreuve, dans l'ordre ; null si elle n'en demande pas.</summary>
        public static CharacterId[] StepsOf(PuzzleZone zone) => zone is IPowerRelay r ? r.RelaySteps : zone is ShelterCrossing ? Shelter : null;

        public static void EnsureAll()
        {
            var dir = LevelDirector.Current;
            if (!dir) return;
            var signs = Object.FindObjectsByType<PowerFloorSign>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var zone in dir.zones)
            {
                var steps = StepsOf(zone);
                if (steps == null || steps.Length == 0 || signs.Any(s => s.zone == zone)) continue;
                if (!Spot(zone, steps.Length, out var at)) { Debug.LogWarning($"REPERE palier {zone.index} « {zone.title} » : aucun sol devant l'arrivée, pas de repère"); continue; }
                var go = new GameObject("Repere_Pouvoirs_" + zone.index);
                go.transform.SetParent(zone.transform, false);
                go.transform.position = at;
                var sign = go.AddComponent<PowerFloorSign>();
                sign.zone = zone;
                sign.steps = steps;
            }
        }

        static bool Spot(PuzzleZone zone, int count, out Vector3 at)
        {
            at = default;
            var points = zone.checkpoint ? zone.checkpoint.points.Where(t => t).Select(t => t.position).ToList() : null;
            if (points == null || points.Count == 0) return false;
            Vector3 center = points.Aggregate(Vector3.zero, (a, b) => a + b) / points.Count;
            Vector3 axis = zone.exitLine ? zone.exitLine.forward : Vector3.forward;
            points.Insert(0, center);                                       // le milieu d'abord ; sol troué au milieu : devant l'un des quatre
            Vector3 right = Vector3.Cross(Vector3.up, PowerFloorSign.ViewAway());
            foreach (float ahead in Aheads)
                foreach (float side in Sides)
                    foreach (var from in points)
                        if (Holds(from + axis * ahead + right * side, right, count, out at)) return true;
            return false;
        }

        /// <summary>Du sol plat sous chaque pastille, bords compris : jamais une pastille dans le vide au bord d'une branche.</summary>
        static bool Holds(Vector3 near, Vector3 right, int count, out Vector3 at)
        {
            at = default;
            if (!Ground(near, out at)) return false;
            float half = (count - 1) * 0.5f * PowerFloorSign.Gap + PowerFloorSign.Pip;
            for (float x = -half; x <= half + 0.01f; x += half / Mathf.Max(1, count))
                if (!Ground(at + right * x, out var under) || Mathf.Abs(under.y - at.y) > Flat) return false;
            at += Vector3.up * 0.02f;
            return true;
        }

        static bool Ground(Vector3 p, out Vector3 hit)
        {
            // une petite sphère, pas un rayon : il passait dans les fentes du sol (branche du palier 4 de la map 4)
            bool found = Physics.SphereCast(p + Vector3.up * Probe * 0.5f, Foot, Vector3.down, out var h, Probe, Layers.SolidMask, QueryTriggerInteraction.Ignore);
            hit = new Vector3(p.x, h.point.y, p.z);
            return found;
        }
    }
}
