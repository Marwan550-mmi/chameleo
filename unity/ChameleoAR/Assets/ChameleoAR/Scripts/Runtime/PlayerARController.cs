using UnityEngine;

namespace Chameleo.AR
{
    /// <summary>Moi : la position et la visée de mon téléphone, exprimées dans le repère commun et envoyées 20 fois par seconde.</summary>
    public class PlayerARController : MonoBehaviour
    {
        const float Interval = 0.05f;
        ARCombatManager combat;
        float nextAt;

        public Vector3 Position { get; private set; }
        /// <summary>Distance au bord de la zone (m) : négative à l'extérieur.</summary>
        public float EdgeDistance { get; private set; } = 9f;

        public void Build(ARCombatManager c) => combat = c;

        void Update()
        {
            if (combat.Net.State != MultiplayerManager.Link.On || !combat.Space.Aligned) return;
            var arena = combat.Lobby.Arena;
            Position = combat.Space.ToShared(combat.Ar.Camera.transform.position);
            if (arena != null) EdgeDistance = arena.radius - new Vector2(Position.x - arena.cx, Position.z - arena.cz).magnitude;
            if (Time.unscaledTime >= nextAt) SendPose();
        }

        public void SendPose()
        {
            nextAt = Time.unscaledTime + Interval;
            var cam = combat.Ar.Camera.transform;
            combat.Net.Send(new PoseOut { trk = combat.Ar.Tracking && combat.Space.Aligned, p = combat.Space.ToShared(cam.position), f = combat.Space.DirToShared(cam.forward) });
        }

        /// <summary>L'adversaire visible le plus proche du centre de la visée, à portée (retour visuel seulement : le serveur décide).</summary>
        public ChameleonAvatar Aimed()
        {
            var cam = combat.Ar.Camera.transform;
            ChameleonAvatar best = null;
            float bestOff = 0.45f;
            foreach (var a in combat.Avatars)
            {
                if (!a.Visible || !a.State.alive || combat.TeamOf(a.Id) == combat.MyTeam) continue;
                float along = Vector3.Dot(a.Chest - cam.position, cam.forward);
                if (along < 0.2f || along > combat.Rules.tongue.range) continue;
                Vector3 q = cam.position + cam.forward * along, foot = a.transform.position;
                float off = Vector3.Distance(q, new Vector3(foot.x, Mathf.Clamp(q.y, foot.y, foot.y + a.Height), foot.z));
                if (off < bestOff) { bestOff = off; best = a; }
            }
            return best;
        }
    }
}
