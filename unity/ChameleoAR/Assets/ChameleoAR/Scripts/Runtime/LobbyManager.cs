using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.AR
{
    /// <summary>Salon : joueurs, équipes, caméléons, mode, et relevé de l'arène par l'hôte.</summary>
    public class LobbyManager : MonoBehaviour
    {
        MultiplayerManager net;
        ARManager ar;
        SpatialAnchorManager space;
        bool saidAligned;

        public LobbyMsg State { get; private set; }
        public ArenaMsg Arena => State != null && State.hasArena ? State.arena : null;
        public bool IsHost => State != null && State.host == net.MyId;
        public LobbyPlayer Me => State?.Find(net.MyId);
        public CustomRules Custom { get; } = new CustomRules();
        public event System.Action Changed;

        public void Build(MultiplayerManager n, ARManager a, SpatialAnchorManager s)
        {
            net = n; ar = a; space = s;
            net.LobbyChanged += m => { State = m; Changed?.Invoke(); };
            net.Joined += _ => saidAligned = false;
            net.Lost += _ => State = null;
        }

        void Update()
        {
            if (net.State != MultiplayerManager.Link.On || space.Aligned == saidAligned) return;
            saidAligned = space.Aligned;
            net.Send(new FlagOut { t = "aligned", ok = saidAligned });
        }

        public void SetReady(bool ok) => net.Send(new FlagOut { t = "ready", ok = ok });
        public void SetChar(int i) => net.Send(new CharOut { c = Cast.Keys[i] });
        public void SetTeam(int t) => net.Send(new TeamOut { n = t });
        public void SetMode(string id) => net.Send(new ModeOut { id = id, custom = Custom });
        public void AddBot(bool on) => net.Send(new FlagOut { t = "bot", on = on });
        public void StartMatch() => net.Send(new FlagOut { t = "start" });
        public void BackToLobby() => net.Send(new FlagOut { t = "lobby" });
        public void Forget() { State = null; Changed?.Invoke(); }

        /// <summary>Relève les murs et les meubles autour de la zone. Renvoie le message prêt à partir ; les obstacles DANS la zone sont comptés.</summary>
        public ArenaMsg Survey(float radius, Vector3 worldCenter, out int inside)
        {
            inside = 0;
            if (!ar.TryFloor(out float floorWorld)) return null;
            Vector3 center = space.ToShared(new Vector3(worldCenter.x, floorWorld, worldCenter.z));
            var rects = new List<RectMsg>();
            var surfaces = ar.Surfaces();
            surfaces.Sort((a, b) => b.Area.CompareTo(a.Area));
            foreach (var s in surfaces)
            {
                if (rects.Count >= 40) break;
                if (s.Area < (s.vertical ? 0.35f : 0.15f)) continue;
                if (!s.vertical && s.center.y < floorWorld + 0.2f) continue;                  // le sol lui-même
                Vector3 c = space.ToShared(s.center), n = space.DirToShared(s.normal), u = space.DirToShared(s.right);
                float flat = new Vector2(c.x - center.x, c.z - center.z).magnitude;
                if (flat - Mathf.Max(s.half.x, s.half.y) > radius + 1.5f) continue;
                float reach = Mathf.Abs(Vector3.Dot(Flat(center - c), n)) ;
                if (s.vertical ? reach < radius && Mathf.Abs(Vector3.Dot(Flat(center - c), u)) < s.half.x + radius * 0.7f : flat < radius) inside++;
                rects.Add(new RectMsg { c = c, n = n, u = u, hu = s.half.x, hw = s.half.y });
            }
            return new ArenaMsg { floor = center.y, cx = center.x, cz = center.z, radius = radius, rects = rects.ToArray() };
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        public void SendArena(ArenaMsg m) => net.Send(m);
    }
}
