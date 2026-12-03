using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Associe chaque téléphone connecté à un caméléon. Déconnexion : le bot reprend la place immédiatement ;
    /// reconnexion avec le même jeton : le joueur retrouve son caméléon. Une place libérée depuis plus de
    /// <see cref="ReservationSeconds"/> peut être prise par un autre téléphone.
    /// </summary>
    public class PhoneLobby : MonoBehaviour
    {
        public const float ReservationSeconds = 20f;
        public const float SilenceTimeout = 6f;

        class Player
        {
            public string token, name;
            public int connection = -1;
            public CharacterId? character;
            public PhoneInputSource source;
            public float lastSeen, disconnectedAt;
            public bool ready;
        }

        PhoneControllerServer server;
        readonly Dictionary<string, Player> byToken = new Dictionary<string, Player>();
        readonly Dictionary<int, Player> byConnection = new Dictionary<int, Player>();
        float nextState;

        public bool IsRunning => server != null && server.IsRunning;
        public int Port => server != null ? server.Port : 0;
        public int ConnectedCount => byConnection.Count;
        public string LastError { get; private set; }
        public event Action<string> Log;
        public event Action StartRequested;
        /// <summary>Un joueur vient de se déclarer prêt (ou ne l'est plus).</summary>
        public event Action ReadyChanged;

        /// <summary>Le téléphone qui tient ce caméléon est connecté et son joueur s'est déclaré prêt.</summary>
        public bool IsReady(CharacterId id)
        {
            foreach (var p in byToken.Values)
                if (p.character == id && p.connection >= 0 && p.ready) return true;
            return false;
        }

        public void StartServer(int port)
        {
            var html = Resources.Load<TextAsset>("Chameleo/controller");
            server = new PhoneControllerServer(html ? html.text : null);
            if (server.Start(port, out var error)) return;
            LastError = error;
            Debug.LogWarning($"[Chaméléo] Serveur des téléphones indisponible sur le port {port} : {error}");
            server = null;
        }

        void OnDestroy() => server?.Dispose();

        void Update()
        {
            if (server == null) return;
            while (server.TryDequeue(out var e)) Handle(e);
            float now = Time.unscaledTime;
            foreach (var p in new List<Player>(byConnection.Values))
                if (now - p.lastSeen > SilenceTimeout) { server.Disconnect(p.connection); MarkDisconnected(p); }
            if (now >= nextState) { nextState = now + 0.2f; PushStates(); }
            if (MapCatalog.Selected != shownMap) { shownMap = MapCatalog.Selected; BroadcastLobby(); }   // map choisie au clavier ou par un téléphone
        }

        int shownMap = -1;

        void Handle(NetEvent e)
        {
            switch (e.kind)
            {
                case NetEvent.Kind.Close:
                    if (byConnection.TryGetValue(e.connection, out var gone)) MarkDisconnected(gone);
                    break;
                case NetEvent.Kind.Message:
                    PhoneMessage m = null;
                    try { m = JsonUtility.FromJson<PhoneMessage>(e.text); }
                    catch (Exception) { /* message illisible ignoré */ }
                    if (m != null) OnMessage(e.connection, m);
                    break;
            }
        }

        void OnMessage(int connection, PhoneMessage m)
        {
            byConnection.TryGetValue(connection, out var p);
            if (p != null) p.lastSeen = Time.unscaledTime;
            switch (m.t)
            {
                case "hello": Hello(connection, m); break;
                case "pick": if (p != null) Pick(p, m.c); break;
                case "leave": if (p != null) Leave(p); break;
                case "ready":
                    if (p != null && p.character.HasValue && p.ready != (m.c == "1"))
                    {
                        p.ready = m.c == "1";
                        BroadcastLobby();
                        ReadyChanged?.Invoke();
                    }
                    break;
                case "start": if (p != null && p.character.HasValue) StartRequested?.Invoke(); break;
                case "map":
                    if (p != null && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Accueil") MapCatalog.Step(m.c == "-1" ? -1 : 1);
                    break;
                case "in":
                    if (p?.source == null) break;
                    p.source.move = Vector2.ClampMagnitude(new Vector2(m.x, m.y), 1f);
                    p.source.buttons = m.b;
                    break;
            }
        }

        void Hello(int connection, PhoneMessage m)
        {
            if (string.IsNullOrEmpty(m.token) || !byToken.TryGetValue(m.token, out var p))
            {
                p = new Player { token = Guid.NewGuid().ToString("N").Substring(0, 8) };
                byToken[p.token] = p;
            }
            if (p.connection >= 0 && p.connection != connection) byConnection.Remove(p.connection);
            p.connection = connection;
            p.name = string.IsNullOrEmpty(m.name) ? "Joueur" : m.name.Substring(0, Mathf.Min(16, m.name.Length));
            p.lastSeen = Time.unscaledTime;
            byConnection[connection] = p;
            if (p.character.HasValue && p.source != null)
            {
                p.source.connected = true;
                p.source.name = p.name;
                GameSession.Instance?.Assign(p.character.Value, p.source, p.name);
                Say($"{p.name} est de retour avec {Name(p.character.Value)}", NoticeKind.Joined);
            }
            BroadcastLobby();
        }

        void Pick(Player p, string key)
        {
            var session = GameSession.Instance;
            if (session == null || !TryParse(key, out var id)) return;
            if (!IsAvailable(id, p)) { BroadcastLobby(); return; }
            if (p.character.HasValue && p.character.Value != id) session.Unassign(p.character.Value);
            foreach (var other in byToken.Values)
                if (other != p && other.character == id) { other.character = null; other.source = null; }   // réservation expirée reprise
            p.character = id;
            p.ready = false;
            p.source = new PhoneInputSource { name = p.name, connected = true };
            session.Assign(id, p.source, p.name);
            Say($"{p.name} joue {Name(id)}", NoticeKind.Joined);
            BroadcastLobby();
        }

        /// <summary>Libre si aucun autre téléphone ne la tient (ou si sa réservation a expiré) et qu'aucun clavier ne la joue.</summary>
        bool IsAvailable(CharacterId id, Player asking)
        {
            foreach (var other in byToken.Values)
            {
                if (other == asking || other.character != id) continue;
                bool expired = other.connection < 0 && Time.unscaledTime - other.disconnectedAt > ReservationSeconds;
                if (!expired) return false;
            }
            var slot = GameSession.Instance.Slot(id);
            return !(slot.IsHuman && !(slot.source is PhoneInputSource));
        }

        void Leave(Player p)
        {
            if (p.character.HasValue) GameSession.Instance?.Unassign(p.character.Value);
            p.character = null;
            p.source = null;
            p.ready = false;
            BroadcastLobby();
            ReadyChanged?.Invoke();
        }

        void MarkDisconnected(Player p)
        {
            if (p.connection >= 0) byConnection.Remove(p.connection);
            p.connection = -1;
            p.disconnectedAt = Time.unscaledTime;
            if (p.source != null) p.source.connected = false;      // le bot reprend la main tout de suite
            p.ready = false;
            ReadyChanged?.Invoke();
            if (p.character.HasValue) Say($"{p.name} s'est déconnecté : un bot joue {Name(p.character.Value)}", NoticeKind.Left);
            BroadcastLobby();
        }

        void BroadcastLobby()
        {
            if (server == null) return;
            foreach (var p in byConnection.Values)
            {
                var msg = new LobbyMessage
                {
                    token = p.token,
                    assigned = p.character.HasValue ? Key(p.character.Value) : "",
                    palier = CurrentPalier(),
                    map = MapCatalog.Current.title,
                    mapKey = MapCatalog.Current.scene,
                    ready = p.ready,
                    slots = BuildSlots(p)
                };
                server.Send(p.connection, JsonUtility.ToJson(msg));
            }
        }

        PhoneSlotInfo[] BuildSlots(Player viewer)
        {
            var roster = CharacterRoster.Load();
            var list = new PhoneSlotInfo[4];
            for (int i = 0; i < 4; i++)
            {
                var id = (CharacterId)i;
                var d = roster.Get(id);
                var slot = GameSession.Instance ? GameSession.Instance.Slot(id) : null;
                list[i] = new PhoneSlotInfo
                {
                    key = Key(id), name = d ? d.displayName : id.ToString(), color = d ? d.Hex : "#FFFFFF",
                    power = d ? d.power.name : "", role = d ? d.title : "", placeholder = d && !d.modelPrefab,
                    taken = viewer.character != id && !IsAvailable(id, viewer),
                    owner = slot != null && slot.IsHuman ? slot.owner : "",
                    ready = IsReady(id) || slot != null && slot.IsHuman && !(slot.source is PhoneInputSource)
                };
            }
            return list;
        }

        void PushStates()
        {
            var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
            foreach (var p in byConnection.Values)
            {
                if (!p.character.HasValue) continue;
                var c = ChameleonCharacter.Find(p.character.Value);
                if (!c) continue;
                var msg = new StateMessage
                {
                    c = Key(c.Id), st = c.State.ToString(), cd = c.Power ? c.Power.CooldownNormalized : 0f,
                    act = c.Power && c.Power.IsActive, camo = c.IsCamouflaged, rooted = c.State == CharacterState.Rooted,
                    hint = zone && !string.IsNullOrEmpty(zone.HintFor(c)) ? CaleaGuide.Address(c, zone.HintFor(c)) : ""   /* piste de Caléane */, palier = CurrentPalier(),
                    cdr = c.Power ? c.Power.CooldownRemaining : 0f, en = c.Camouflage ? c.Camouflage.Energy : 1f,
                    lockCamo = c.Camouflage && c.Camouflage.Locked, far = GroupCamera.Main && GroupCamera.Main.FarFor(c) > GameplayTuning.StragglerNotice,
                    help = c.WantsHelp, allyHelp = AllyNeedsHelp(c)
                };
                server.Send(p.connection, JsonUtility.ToJson(msg));
            }
        }

        /// <summary>Un camarade en difficulté à portée de langue (6 m) : la manette le signale.</summary>
        static bool AllyNeedsHelp(ChameleonCharacter c)
        {
            foreach (var o in ChameleonCharacter.All)
                if (o && o != c && o.WantsHelp && Vector3.Distance(o.Feet, c.Feet) < 7f) return true;
            return false;
        }

        /// <summary>Retour ponctuel (vibration, message) envoyé au seul téléphone qui tient ce caméléon.</summary>
        void OnFeedback(CharacterId id, FeedbackMessage msg)
        {
            if (server == null) return;
            string json = JsonUtility.ToJson(msg);
            foreach (var p in byConnection.Values)
                if (p.character.HasValue && p.character.Value == id) server.Send(p.connection, json);
        }

        void OnEnable() => PhoneFeedback.Sent += OnFeedback;
        void OnDisable() => PhoneFeedback.Sent -= OnFeedback;

        static string CurrentPalier()
        {
            var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
            return zone ? zone.title : "Salle d'attente";
        }

        void Say(string text, NoticeKind kind = NoticeKind.Info)
        {
            Log?.Invoke(text);
            NotificationCenter.Post(kind, text, Color.white, null, 3f);
        }

        static string Name(CharacterId id)
        {
            var d = CharacterRoster.Load().Get(id);
            return d ? d.displayName : id.ToString();
        }

        public static string Key(CharacterId id) => id.ToString().ToLowerInvariant();

        public static bool TryParse(string key, out CharacterId id)
        {
            foreach (CharacterId v in Enum.GetValues(typeof(CharacterId)))
                if (string.Equals(Key(v), key, StringComparison.OrdinalIgnoreCase)) { id = v; return true; }
            id = CharacterId.Caleo;
            return false;
        }
    }
}
