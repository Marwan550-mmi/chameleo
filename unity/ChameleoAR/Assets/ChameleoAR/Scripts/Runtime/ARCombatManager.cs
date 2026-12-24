using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.AR
{
    /// <summary>
    /// Chef d'orchestre côté téléphone : reçoit l'état du serveur, place les caméléons adverses dans la pièce réelle, joue les effets.
    /// Il n'invente jamais un dégât : il montre ce que le serveur a décidé.
    /// </summary>
    public class ARCombatManager : MonoBehaviour
    {
        public ARManager Ar { get; private set; }
        public SpatialAnchorManager Space { get; private set; }
        public MultiplayerManager Net { get; private set; }
        public LobbyManager Lobby { get; private set; }
        public MatchManager Match { get; private set; }
        public ScoreManager Score { get; private set; }
        public PlayerARController Player { get; private set; }
        public AbilityManager Abilities { get; private set; }
        public ProjectileManager Projectiles { get; private set; }

        public Transform Shared => Space.Shared;
        public Rules Rules => Net.Hello?.rules;
        public int MyId => Net.MyId;
        public int MyTeam => TeamOf(MyId);
        public Snapshot Last { get; private set; }
        public IEnumerable<ChameleonAvatar> Avatars => avatars.Values;

        /// <summary>Dégât reçu : direction du tireur dans le monde (nulle si inconnue).</summary>
        public event Action<float, Vector3> Hurt;
        public event Action<float, bool> HitLanded;                    // (points, bloqué)
        /// <summary>Nature du dernier coup donné : « ambush », « combo », « parry »… (affichée avec les points, sans bandeau).</summary>
        public string LastHit { get; private set; } = "";
        public FireflyView Firefly { get; private set; }
        public event Action<string> Noticed;
        public event Action<int, int> Killed;

        class Ghost { public GameObject go; public bool live; public float seen; }
        readonly Dictionary<int, ChameleonAvatar> avatars = new Dictionary<int, ChameleonAvatar>();
        readonly Dictionary<int, Ghost> ghosts = new Dictionary<int, Ghost>();
        GameObject arenaRoot;
        Material zoneMat;
        string arenaKey;
        float clockOffset;
        bool clockSet;

        public void Build(ARManager ar, SpatialAnchorManager space, MultiplayerManager net)
        {
            Ar = ar; Space = space; Net = net;
            Lobby = gameObject.AddComponent<LobbyManager>();
            Lobby.Build(net, ar, space);
            Match = gameObject.AddComponent<MatchManager>();
            Score = gameObject.AddComponent<ScoreManager>();
            Player = gameObject.AddComponent<PlayerARController>();
            Player.Build(this);
            Abilities = gameObject.AddComponent<AbilityManager>();
            Abilities.Build(this);
            Projectiles = gameObject.AddComponent<ProjectileManager>();
            Projectiles.Build(this);
            Firefly = gameObject.AddComponent<FireflyView>();
            Firefly.Build(this);
            net.Snapshot += OnSnapshot;
            net.Refused += r => { if (r.a != "start") Abilities.Refused(r.a); if (r.why != "recharge" && r.why != "attente") Notice(Explain(r.why)); };
            net.Lost += _ => Clear();
            Lobby.Changed += OnLobby;
        }

        public ChameleonAvatar Avatar(int id) => avatars.TryGetValue(id, out var a) ? a : null;
        public int TeamOf(int id) => Lobby.State?.Find(id)?.team ?? -1;
        public string NameOf(int id) => id == MyId ? "Toi" : Lobby.State?.Find(id)?.name ?? "?";
        public void Notice(string text) => Noticed?.Invoke(text);

        public static string Explain(string why)
        {
            switch (why)
            {
                case "vitesse": return "Ralentis : reste sur place pour attaquer";
                case "zone": return "Reviens dans la zone de jeu";
                case "distance": return "Trop près d'un joueur : recule";
                case "suivi": return "Suivi perdu : regarde lentement autour de toi";
                default: return string.IsNullOrEmpty(why) ? "" : char.ToUpper(why[0]) + why.Substring(1);
            }
        }

        public void Clear()
        {
            foreach (var a in avatars.Values) if (a) Destroy(a.gameObject);
            avatars.Clear();
            foreach (var g in ghosts.Values) Destroy(g.go);
            ghosts.Clear();
            Abilities.Clear();
            Projectiles.Clear();
            Firefly.Clear();
            if (arenaRoot) Destroy(arenaRoot);
            arenaKey = null;
            Last = null;
            clockSet = false;
            Match.ResetState();
        }

        // ------------------------------------------------------------------ salon et arène

        void OnLobby()
        {
            var s = Lobby.State;
            if (s == null) return;
            foreach (int id in new List<int>(avatars.Keys))
            {
                var p = s.Find(id);
                if (p != null && Cast.Index(p.@char) == avatars[id].CharIndex) continue;
                Destroy(avatars[id].gameObject);
                avatars.Remove(id);
            }
            foreach (var p in s.players)
            {
                if (p.id == MyId) continue;
                if (!avatars.TryGetValue(p.id, out var a))
                {
                    a = new GameObject("Caméléon " + p.name).AddComponent<ChameleonAvatar>();
                    a.transform.SetParent(Shared, false);
                    a.Init(p.id, Cast.Index(p.@char));
                    avatars[p.id] = a;
                }
                a.Mate = p.team == MyTeam;
                a.SetTeam(p.team == MyTeam ? Color.Lerp(Cast.Team(p.team), Color.white, 0.2f) : Cast.Enemy);
            }
            var arena = Lobby.Arena;
            string key = arena == null ? null : JsonUtility.ToJson(arena);
            if (key != arenaKey) { arenaKey = key; BuildArena(arena); }
        }

        void BuildArena(ArenaMsg a)
        {
            if (arenaRoot) Destroy(arenaRoot);
            if (a == null) return;
            arenaRoot = new GameObject("Arène");
            arenaRoot.transform.SetParent(Shared, false);
            zoneMat = ArFx.Glow(Cast.TeamA);
            var ring = ArFx.Shape("Zone", ArFx.Ring(0.975f), zoneMat, arenaRoot.transform);
            ring.transform.localPosition = new Vector3(a.cx, a.floor + 0.006f, a.cz);
            ring.transform.localScale = Vector3.one * a.radius;
            var floor = ArFx.Shape("Ombres", ArFx.Quad, ARAssets.Get.shadow, arenaRoot.transform);
            floor.GetComponent<Renderer>().receiveShadows = true;
            floor.transform.localPosition = new Vector3(a.cx, a.floor + 0.002f, a.cz);
            floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            floor.transform.localScale = Vector3.one * (a.radius * 2f + 4f);
            if (Ar.Simulated) return;                                               // la pièce factice est déjà opaque
            foreach (var r in a.rects)
            {
                var q = ArFx.Shape("Obstacle réel", ArFx.Quad, ARAssets.Get.occluder, arenaRoot.transform);
                q.transform.localPosition = r.c;
                q.transform.localRotation = Quaternion.LookRotation(r.n, Vector3.Cross(r.n, r.u));
                q.transform.localScale = new Vector3(r.hu * 2f, r.hw * 2f, 1f);
            }
        }

        // ------------------------------------------------------------------ état du serveur

        void OnSnapshot(Snapshot s)
        {
            Last = s;
            float off = s.now - Time.time;
            if (!clockSet || Mathf.Abs(off - clockOffset) > 0.4f) { clockOffset = off; clockSet = true; }
            else clockOffset = Mathf.Lerp(clockOffset, off, 0.08f);
            foreach (var p in s.players) if (avatars.TryGetValue(p.id, out var a)) a.Push(p, s.now);
            Match.Apply(s);
            Score.Apply(s);
            Abilities.Apply(s);
            foreach (var e in s.ev) Play(e);                                       // d'abord les départs et arrêts, puis les pointes en vol
            foreach (var t in s.tongues) Projectiles.Sync(t);
            Marks(s);
            Firefly.Apply(s);
            if (s.phase == "lobby") Projectiles.Clear();
        }

        void Play(EventMsg e)
        {
            Vector3 at = Shared.TransformPoint(e.p);
            var a = Avatar(e.a);
            var b = Avatar(e.b);
            bool mine = e.a == MyId, me = e.b == MyId;
            switch (e.k)
            {
                case "hit":
                    Projectiles.Stop(e.a, at, true);
                    if (!me) ArFx.Burst(at, new Color(1f, 0.42f, 0.58f), e.s == "grab" ? 30 : 20, 2.6f);
                    AudioManager.Play(me ? Sfx.Hurt : Sfx.TongueHit, at);
                    if (b) b.OneShot("Hurt", 0.5f);
                    if (e.s == "ambush" || e.s == "combo") ArFx.Burst(at, e.s == "combo" ? Cast.Colors[3] : Ui.Sun, 26, 3.6f, 0.06f);
                    if (mine) { LastHit = e.s; HitLanded?.Invoke(e.n, false); }
                    if (me) { Hurt?.Invoke(e.n, a && a.Visible ? a.Chest - Ar.Camera.transform.position : Vector3.zero); Vibrate(); }
                    break;
                case "stop":
                    Projectiles.Stop(e.a, at, e.s != "miss");
                    if (e.s == "parry")
                    {
                        ArFx.Burst(at, Ui.Sun, 40, 4f, 0.06f);
                        AudioManager.Play(Sfx.Ring, at);
                        if (mine) { LastHit = "parry"; HitLanded?.Invoke(0, true); }
                        if (me) Notice("Contre parfait !");
                    }
                    else if (e.s == "block" || e.s == "plant")
                    {
                        ArFx.Burst(at, e.s == "plant" ? Cast.Colors[2] : new Color(0.6f, 1f, 0.8f), 16, 1.8f);
                        AudioManager.Play(Sfx.ShieldBlock, at);
                        if (mine) { LastHit = ""; HitLanded?.Invoke(0, true); }
                        if (me) Notice("Bloqué !");
                    }
                    else if (e.s == "wall") ArFx.Burst(at, new Color(0.9f, 0.88f, 0.8f), 8, 1f, 0.03f);
                    break;
                case "thorns":
                    ArFx.Burst(at, Cast.Colors[1], 24, 2.2f);
                    AudioManager.Play(Sfx.Anticipate, at);
                    break;
                case "fly": Firefly.Play(e, at); break;
                case "break":
                    ArFx.Burst(at, new Color(0.6f, 1f, 0.8f), 34, 3.2f);
                    AudioManager.Play(Sfx.Crack, at);
                    if (me) Notice("Bouclier arraché !");
                    break;
                case "tongue": if (!mine && a) { AudioManager.Play(Sfx.TongueOut, at, 0.5f); } break;
                case "shield": if (a) a.OneShot("LeafShield", 0.6f); AudioManager.Play(Sfx.ShieldUp, at, mine ? 0.9f : 0.5f); break;
                case "camo": AudioManager.Play(Sfx.Camouflage, at, mine ? 0.9f : 0.5f); break;
                case "power": if (a) a.OneShot("Magic", 0.8f); if (e.s == "reveal") Pulse(e.a, Rules.powers.caleane.range, Cast.Colors[3], Sfx.Reveal); break;
                case "scan": if (mine) { Pulse(e.a, Rules.scan.range, Cast.TeamA, Sfx.Reveal); if (e.n == 0) Notice("Personne à portée"); } break;
                case "kill":
                    if (b) { ArFx.Burst(b.Chest, b.Color, 46, 3.4f, 0.07f); b.OneShot("Hurt", 0.5f); }
                    AudioManager.Play(me ? Sfx.Fall : Sfx.Ring, at);
                    Killed?.Invoke(e.a, e.b);
                    break;
                case "respawn": if (b = a) ArFx.Burst(b.Chest, b.Color, 26, 2f); if (mine) Notice("De retour !"); break;
                case "round":
                    foreach (var x in avatars.Values) if (TeamOf(x.Id) == e.n) x.OneShot("Dance", 3f);
                    break;
            }
        }

        void Pulse(int id, float radius, Color c, Sfx sound)
        {
            Vector3 p = id == MyId ? Player.Position : Avatar(id) ? Avatar(id).transform.localPosition : Vector3.zero;
            float floor = Lobby.Arena?.floor ?? 0f;
            for (int i = 0; i < 2; i++) ArFx.Wave(Shared, new Vector3(p.x, floor + 0.03f + i * 0.5f, p.z), radius, c, 0.9f + i * 0.2f);
            AudioManager.Play(sound, Shared.TransformPoint(p));
        }

        static void Vibrate()
        {
#if UNITY_ANDROID || UNITY_IOS
            if (Application.isMobilePlatform) Handheld.Vibrate();
#endif
        }

        void Marks(Snapshot s)
        {
            foreach (var m in s.marks)
            {
                if (!avatars.TryGetValue(m.id, out var a)) continue;
                if (!ghosts.TryGetValue(m.id, out var g)) ghosts[m.id] = g = new Ghost { go = a.MakeGhost(Shared) };
                g.live = m.live;
                g.seen = Time.time;
                var t = g.go.transform;
                var p = new Vector3(m.p.x, Lobby.Arena?.floor ?? 0f, m.p.z);
                t.localPosition = m.live && t.localPosition != Vector3.zero ? Vector3.Lerp(t.localPosition, p, 0.35f) : p;
                t.localRotation = a.transform.localRotation;
                t.localScale = Vector3.one * a.Height;
            }
        }

        void Update()
        {
            float now = Time.time + clockOffset, floor = Lobby.Arena?.floor ?? 0f;
            foreach (var a in avatars.Values) a.Tick(now, floor);
            foreach (int id in new List<int>(ghosts.Keys))
            {
                var g = ghosts[id];
                if (Time.time - g.seen > 0.25f || !avatars.ContainsKey(id)) { foreach (var f in g.go.GetComponentsInChildren<MeshFilter>()) Destroy(f.sharedMesh); Destroy(g.go); ghosts.Remove(id); continue; }
                g.go.SetActive(!avatars[id].Visible || avatars[id].State.camo);              // déjà bien visible : pas de silhouette par-dessus
                var c = g.live ? Cast.Enemy : Cast.TeamA;
                c.a = g.live ? 0.85f : 0.35f + 0.25f * Mathf.Sin(Time.time * 8f);              // scan : information incertaine, donc clignotante
                avatars[id].TintGhost(c);
            }
            if (zoneMat)
            {
                float near = Mathf.InverseLerp(0.7f, 0f, Player.EdgeDistance);
                var c = Color.Lerp(Cast.TeamA, Cast.Enemy, near);
                c.a = Mathf.Lerp(0.55f, 1f, near);
                zoneMat.SetColor("_BaseColor", c);
            }
        }
    }
}
