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

        IPhoneTransport server;                 // Mac : serveur local ; navigateur (WebGL) : relais public
        readonly Dictionary<string, Player> byToken = new Dictionary<string, Player>();
        readonly Dictionary<int, Player> byConnection = new Dictionary<int, Player>();
        float nextState;

        public bool IsRunning => server != null && server.IsRunning;
        public int Port => server != null ? server.Port : 0;
        /// <summary>Adresse du QR code (vide tant que le serveur ou le relais n'est pas prêt) et code court de la partie (WebGL).</summary>
        public string JoinUrl => server != null ? server.JoinUrl : "";
        public string RoomCode => server != null ? server.RoomCode : "";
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
#if UNITY_WEBGL && !UNITY_EDITOR
            server = RelayTransport.Start(out var relayError);      // navigateur : pas de serveur possible, relais public
            if (server != null) return;
            LastError = relayError;
            Debug.LogWarning($"[Chaméléo] Relais des téléphones indisponible : {relayError}");
#else
            var html = Resources.Load<TextAsset>("Chameleo/controller");
            var local = new PhoneControllerServer(html ? html.text : null);
            if (local.Start(port, out var error)) { server = local; return; }
            LastError = error;
            Debug.LogWarning($"[Chaméléo] Serveur des téléphones indisponible sur le port {port} : {error}");
#endif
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
            string phase = CurrentPalier();
            if (phase != shownPhase) { shownPhase = phase; BroadcastLobby(); }   // début ou fin de partie : le téléphone passe seul en manette ou au salon
            int story = IntroVideo.IsPlaying ? IntroVideo.Current.PhonePage : NoStory;
            if (story != shownStory) { shownStory = story; BroadcastLobby(); }  // les deux boutons de l'histoire paraissent, suivent la page et s'en vont
        }

        int shownMap = -1;
        string shownPhase;
        const int NoStory = -2;
        int shownStory = NoStory;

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
                case "ping": server.Send(connection, "{\"t\":\"pong\"}"); break;     // signe de vie (sans relais : le jeu répond lui-même)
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
                case "next":                                                // « Page suivante » : la page que montrait ce téléphone (deux joueurs ensemble : une seule page)
                    if (p != null && IntroVideo.IsPlaying) IntroVideo.Current.RequestNext(m.b);
                    break;
                case "skip":                                                // « Passer l'histoire » du téléphone : un seul passage, même en double appui
                    if (p != null && IntroVideo.IsPlaying) IntroVideo.Current.RequestSkip();
                    break;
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

        // ------------------------------------------------------------------ places retrouvées quand la télé recharge sa page

        const string SavedSeats = "chameleo.places";

        /// <summary>
        /// Note qui joue quel caméléon, avec le code du salon : « CODE;jeton=caleo;jeton=calea ». Sans code (serveur local), rien n'est
        /// noté : le serveur s'arrête avec le jeu et les téléphones repassent de toute façon par le salon.
        /// </summary>
        void SaveSeats()
        {
            if (string.IsNullOrEmpty(RoomCode)) return;
            var sb = new StringBuilder(RoomCode);
            foreach (var p in byToken.Values)
                if (p.character.HasValue) sb.Append(';').Append(p.token).Append('=').Append(Key(p.character.Value));
            PlayerPrefs.SetString(SavedSeats, sb.ToString());
            PlayerPrefs.Save();
        }

        /// <summary>Caméléon que ce téléphone tenait avant le rechargement de la télé ; faux si le salon a changé ou s'il n'en avait pas.</summary>
        bool SavedSeat(string token, out CharacterId id)
        {
            id = CharacterId.Caleo;
            if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(RoomCode)) return false;
            var parts = PlayerPrefs.GetString(SavedSeats, "").Split(';');
            if (parts[0] != RoomCode) return false;
            for (int i = 1; i < parts.Length; i++)
                if (parts[i].StartsWith(token + "=", StringComparison.Ordinal)) return TryParse(parts[i].Substring(token.Length + 1), out id);
            return false;
        }

        void Hello(int connection, PhoneMessage m)
        {
            if (string.IsNullOrEmpty(m.token) || !byToken.TryGetValue(m.token, out var p))
            {
                bool known = SavedSeat(m.token, out var seat);
                p = new Player { token = known ? m.token : Guid.NewGuid().ToString("N").Substring(0, 8) };
                byToken[p.token] = p;
                if (known && GameSession.Instance && IsAvailable(seat, p))
                {
                    p.character = seat;
                    p.source = new PhoneInputSource();              // nommé et attribué plus bas, comme après une simple coupure
                }
            }
            if (p.connection >= 0 && p.connection != connection) byConnection.Remove(p.connection);
            p.connection = connection;
            p.name = CleanName(m.name);
            p.lastSeen = Time.unscaledTime;
            byConnection[connection] = p;
            if (p.character.HasValue && p.source != null)
            {
                p.source.Release();                                 // rien d'enfoncé tant que le téléphone n'a rien envoyé
                p.source.connected = true;
                p.source.name = p.name;
                GameSession.Instance?.Assign(p.character.Value, p.source, p.name);
                Say($"{p.name} est de retour avec {Name(p.character.Value)}", NoticeKind.Joined);
            }
            BroadcastLobby();
        }

        /// <summary>Prénom tapé par un joueur : 16 caractères au plus, sur une ligne, sans chevrons (une balise changerait le texte à l'écran).</summary>
        public static string CleanName(string typed)
        {
            var clean = new System.Text.StringBuilder();
            foreach (char c in typed ?? "")
                if (clean.Length < 16) clean.Append(c == '<' ? '(' : c == '>' ? ')' : char.IsControl(c) ? ' ' : c);
            string name = clean.ToString().Trim();
            return name.Length > 0 ? name : "Joueur";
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
            SaveSeats();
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
            SaveSeats();
            BroadcastLobby();
            ReadyChanged?.Invoke();
        }

        void MarkDisconnected(Player p)
        {
            if (p.connection >= 0) byConnection.Remove(p.connection);
            p.connection = -1;
            p.disconnectedAt = Time.unscaledTime;
            if (p.source != null)
            {
                p.source.connected = false;                         // le bot reprend la main tout de suite
                p.source.Release();                                 // boutons tenus pendant la coupure : relâchés
            }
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
                    story = IntroVideo.IsPlaying,
                    page = IntroVideo.IsPlaying ? IntroVideo.Current.PhonePage : 0,
                    lastPage = IntroVideo.IsPlaying && IntroVideo.Current.OnLastPage,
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
            foreach (var p in byConnection.Values)
            {
                if (!p.character.HasValue) continue;
                var c = ChameleonCharacter.Find(p.character.Value);
                if (!c) continue;
                var msg = new StateMessage
                {
                    c = Key(c.Id), st = c.State.ToString(), cd = c.Power ? c.Power.CooldownNormalized : 0f,
                    act = c.Power && c.Power.IsActive, camo = c.IsCamouflaged, rooted = c.State == CharacterState.Rooted,
                    lockCamo = c.Camouflage && c.Camouflage.Locked,
                    call = c.Power && c.Power.Senses
                };
                server.Send(p.connection, JsonUtility.ToJson(msg));
            }
        }

        /// <summary>Retour ponctuel (vibration, message) envoyé au seul téléphone qui tient ce caméléon.</summary>
        void OnFeedback(CharacterId id, FeedbackMessage msg)
        {
            if (server == null) return;
            // vibration et couleur du liseré seulement : le texte du retour reste côté jeu (anti-répétition, journal), jamais sur le téléphone
            string json = JsonUtility.ToJson(new FeedbackMessage { v = msg.v, k = msg.k, m = "" });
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
