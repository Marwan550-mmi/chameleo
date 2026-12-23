using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Chameleo.AR
{
    /// <summary>
    /// Liaison avec le serveur autoritaire : connexion, découverte sur le Wi-Fi, reconnexion à la même place, latence. Rien d'autre
    /// que des positions, des plans et des appuis de boutons ne part du téléphone : jamais une image de la caméra.
    /// </summary>
    public class MultiplayerManager : MonoBehaviour
    {
        const string SavedServer = "chameleo.ar.serveur";
        const int DiscoveryPort = 8091;

        public enum Link { Off, Connecting, On, Retrying }
        public Link State { get; private set; }
        public HelloMsg Hello { get; private set; }
        public int Rtt { get; private set; }
        public string Server { get; private set; } = "";
        public int MyId => Hello?.id ?? 0;

        public event Action<HelloMsg> Joined;
        public event Action<LobbyMsg> LobbyChanged;
        public event Action<Snapshot> Snapshot;
        public event Action<RefusalMsg> Refused;
        public event Action<string> Lost;

        readonly ConcurrentQueue<(int session, string text)> inbox = new ConcurrentQueue<(int, string)>();
        BlockingCollection<string> outbox;
        CancellationTokenSource cancel;
        volatile string found;
        int session, tries;
        string playerName, room, token;
        float retryAt, pingAt;

        void Awake() => Server = PlayerPrefs.GetString(SavedServer, "");
        void OnDestroy() => Close();

        // ------------------------------------------------------------------ découverte

        /// <summary>Appelle le serveur du même Wi-Fi ; sa réponse remplit l'adresse, personne ne recopie d'IP.</summary>
        public void Discover()
        {
            Task.Run(() =>
            {
                try
                {
                    using var udp = new UdpClient(0) { EnableBroadcast = true };
                    udp.Client.ReceiveTimeout = 700;
                    var ask = Encoding.ASCII.GetBytes("CHAMELEO_AR?");
                    for (int i = 0; i < 6; i++)
                    {
                        udp.Send(ask, ask.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));
                        try
                        {
                            var from = new IPEndPoint(IPAddress.Any, 0);
                            var parts = Encoding.ASCII.GetString(udp.Receive(ref from)).Split(' ');
                            if (parts.Length == 2 && parts[0] == "CHAMELEO_AR" && int.TryParse(parts[1], out int port)) { found = $"ws://{from.Address}:{port}"; return; }
                        }
                        catch (SocketException) { }
                    }
                }
                catch (Exception e) { Debug.LogWarning("CHAMELEO_AR découverte impossible : " + e.Message); }
            });
        }

        public void SetServer(string address)
        {
            address = (address ?? "").Trim().TrimEnd('/');
            if (address.Length > 0 && !address.Contains("://")) address = "ws://" + address;
            Server = address;
            PlayerPrefs.SetString(SavedServer, address);
        }

        // ------------------------------------------------------------------ connexion

        /// <summary>Crée un salon (code vide) ou rejoint celui du code.</summary>
        public void Join(string who, string code)
        {
            Close();
            playerName = who;
            room = code;
            token = null;
            tries = 0;
            Open();
        }

        void Open()
        {
            State = tries == 0 ? Link.Connecting : Link.Retrying;
            int id = ++session;
            var stop = cancel = new CancellationTokenSource();
            var queue = outbox = new BlockingCollection<string>(256);
            string url = $"{Server}/?v={Protocol.Version}&name={Uri.EscapeDataString(playerName)}";
            if (!string.IsNullOrEmpty(room)) url += "&room=" + Uri.EscapeDataString(room);
            if (!string.IsNullOrEmpty(token)) url += "&token=" + Uri.EscapeDataString(token);
            Task.Run(() => Run(id, url, queue, stop.Token));
        }

        async Task Run(int id, string url, BlockingCollection<string> queue, CancellationToken stop)
        {
            string why = "";
            try
            {
                using var ws = new ClientWebSocket();
                using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop))
                {
                    limit.CancelAfter(8000);
                    await ws.ConnectAsync(new Uri(url), limit.Token);
                }
                var sender = Task.Run(async () =>
                {
                    foreach (var text in queue.GetConsumingEnumerable(stop))
                        await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(text)), WebSocketMessageType.Text, true, stop);
                }, stop);
                var buffer = new byte[32 * 1024];
                var whole = new System.IO.MemoryStream();
                while (ws.State == WebSocketState.Open)
                {
                    var r = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), stop);
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    whole.Write(buffer, 0, r.Count);
                    if (!r.EndOfMessage) continue;
                    inbox.Enqueue((id, Encoding.UTF8.GetString(whole.GetBuffer(), 0, (int)whole.Length)));
                    whole.SetLength(0);
                }
            }
            catch (Exception e) { why = e is OperationCanceledException ? "le serveur ne répond pas" : e.Message; }
            queue.CompleteAdding();
            inbox.Enqueue((id, "!" + why));
        }

        public void Close()
        {
            session++;
            cancel?.Cancel();
            outbox?.CompleteAdding();
            cancel = null;
            Hello = null;
            State = Link.Off;
        }

        public void Leave()
        {
            if (State == Link.On) Send("{\"t\":\"leave\"}");
            int s = session;
            _ = Task.Delay(200).ContinueWith(_ => inbox.Enqueue((s, "?")));      // laisse partir le message avant de fermer
        }

        public void Send(object message) => Send(JsonUtility.ToJson(message));
        void Send(string text)
        {
            if (State != Link.On || outbox == null || outbox.IsAddingCompleted) return;
            try { outbox.TryAdd(text); } catch (InvalidOperationException) { }      // la liaison vient de se fermer
        }

        void Update()
        {
            if (found != null) { if (State == Link.Off) SetServer(found); found = null; }
            while (inbox.TryDequeue(out var m)) if (m.session == session) Receive(m.text);
            if (State == Link.Retrying && retryAt > 0f && Time.unscaledTime > retryAt) { retryAt = 0f; Open(); }
            if (State == Link.On && Time.unscaledTime > pingAt)
            {
                pingAt = Time.unscaledTime + 1f;
                Send(new PingOut { c = Time.realtimeSinceStartupAsDouble, rtt = Rtt });
            }
        }

        void Receive(string text)
        {
            if (text[0] == '?') { Close(); return; }
            if (text[0] == '!') { Dropped(text.Substring(1)); return; }
            switch (JsonUtility.FromJson<Header>(text).t)
            {
                case "s": Snapshot?.Invoke(JsonUtility.FromJson<Snapshot>(text)); break;
                case "lobby": LobbyChanged?.Invoke(JsonUtility.FromJson<LobbyMsg>(text)); break;
                case "no": Refused?.Invoke(JsonUtility.FromJson<RefusalMsg>(text)); break;
                case "pong": Rtt = Mathf.RoundToInt((float)((Time.realtimeSinceStartupAsDouble - JsonUtility.FromJson<PongMsg>(text).c) * 1000)); break;
                case "hello":
                    Hello = JsonUtility.FromJson<HelloMsg>(text);
                    room = Hello.code;
                    token = Hello.token;
                    tries = 0;
                    State = Link.On;
                    Joined?.Invoke(Hello);
                    break;
                case "refus":
                    string why = JsonUtility.FromJson<RefusalMsg>(text).why;
                    Close();
                    Lost?.Invoke(why);
                    break;
            }
        }

        void Dropped(string why)
        {
            if (!string.IsNullOrEmpty(token) && tries < 12)                          // en partie : on revient à la même place (gardée 45 s)
            {
                tries++;
                State = Link.Retrying;
                retryAt = Time.unscaledTime + Mathf.Min(0.5f * tries, 4f);
                return;
            }
            Close();
            Lost?.Invoke(string.IsNullOrEmpty(why) ? "connexion fermée" : "Connexion impossible : " + why);
        }

        void OnApplicationPause(bool paused) { if (!paused && State == Link.Retrying) retryAt = Time.unscaledTime; }
    }
}
