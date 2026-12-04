using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Ce dont le salon des téléphones (PhoneLobby) a besoin d'un transport : des événements ouverture / message / fermeture par
    /// identifiant de connexion, et l'envoi vers un téléphone, vers tous, ou la déconnexion d'un téléphone.
    /// Mac : <see cref="PhoneControllerServer"/> (serveur local). Navigateur (WebGL) : <see cref="RelayTransport"/> (relais public).
    /// </summary>
    public interface IPhoneTransport : IDisposable
    {
        bool IsRunning { get; }
        int Port { get; }
        int ConnectionCount { get; }
        /// <summary>Adresse à ouvrir sur un téléphone pour rejoindre cette partie (celle du QR code) ; vide tant qu'elle n'est pas prête.</summary>
        string JoinUrl { get; }
        /// <summary>Code court de la partie, affiché sous le QR code (vide sur Mac).</summary>
        string RoomCode { get; }
        bool TryDequeue(out NetEvent e);
        bool Send(int connection, string text);
        void Broadcast(string text);
        void Disconnect(int connection);
    }

    /// <summary>
    /// Version navigateur (WebGL) : un navigateur ne peut pas héberger le serveur des téléphones, la télévision se connecte donc à
    /// un relais WebSocket public (relay/server.mjs, en wss://). Le relais lui donne un code de salon et une clé d'accès ; le QR
    /// code ouvre la page manette publiée avec le jeu (manette/?salon=CODE&amp;acces=CLE), qui rejoint ce même salon. Les messages
    /// des téléphones arrivent tels quels (format JSON inchangé), avec l'identifiant de connexion attribué par le relais.
    /// Adresse du relais : window.CHAMELEO_RELAY (fichier config.js à côté du jeu, modifiable sans recompiler) ou ?relais= dans
    /// l'adresse de la page. Si la connexion tombe, elle est rétablie et le salon retrouvé (mêmes téléphones, même QR code).
    /// </summary>
    public sealed class RelayTransport : IPhoneTransport
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void ChameleoRelayConnect(string url);
        [DllImport("__Internal")] static extern int ChameleoRelayState();
        [DllImport("__Internal")] static extern string ChameleoRelayPoll();
        [DllImport("__Internal")] static extern void ChameleoRelaySend(string text);
        [DllImport("__Internal")] static extern string ChameleoPageUrl();
        [DllImport("__Internal")] static extern string ChameleoRelayConfigured();
#else
        static void ChameleoRelayConnect(string url) { }
        static int ChameleoRelayState() => 0;
        static string ChameleoRelayPoll() => null;
        static void ChameleoRelaySend(string text) { }
        static string ChameleoPageUrl() => "";
        static string ChameleoRelayConfigured() => "";
#endif
        const float RetryDelay = 2f;
        const string SavedRoom = "chameleo.relais.salon", SavedKey = "chameleo.relais.cle";

        [Serializable]
        class RelayMessage
        {
            public string t, code, acces, key, data, m;
            public int id;
        }

        readonly string relay;
        readonly string pageBase;
        readonly HashSet<int> phones = new HashSet<int>();
        readonly Queue<NetEvent> inbox = new Queue<NetEvent>();
        string code, acces, key;
        float retryAt;
        int lastState;

        public bool IsRunning => !string.IsNullOrEmpty(acces) && ChameleoRelayState() == 2;
        public int Port => 0;
        public int ConnectionCount => phones.Count;
        public string RoomCode => code ?? "";
        public string JoinUrl => string.IsNullOrEmpty(acces) ? "" : $"{pageBase}manette/?salon={code}&acces={Uri.EscapeDataString(acces)}";
        public string RelayUrl => relay;

        RelayTransport(string relayUrl, string pageUrl)
        {
            relay = relayUrl.TrimEnd('/');
            pageBase = PageBase(pageUrl);
        }

        /// <summary>Démarre la connexion au relais ; faux (avec la raison) si aucune adresse de relais n'est configurée.</summary>
        public static RelayTransport Start(out string error)
        {
            string page = ChameleoPageUrl();
            string relayUrl = QueryValue(page, "relais");
            if (string.IsNullOrEmpty(relayUrl)) relayUrl = ChameleoRelayConfigured();
            if (string.IsNullOrEmpty(relayUrl) || !(relayUrl.StartsWith("wss://") || relayUrl.StartsWith("ws://")))
            {
                error = "adresse du relais absente (config.js : window.CHAMELEO_RELAY)";
                return null;
            }
            error = null;
            var t = new RelayTransport(relayUrl, page);
            t.code = PlayerPrefs.GetString(SavedRoom, "");                 // page rechargée : on reprend le même salon (60 s)
            t.key = PlayerPrefs.GetString(SavedKey, "");
            t.Connect();
            return t;
        }

        void Connect()
        {
            string url = $"{relay}/?role=host";
            if (!string.IsNullOrEmpty(code) && !string.IsNullOrEmpty(key)) url += $"&room={code}&key={Uri.EscapeDataString(key)}";   // reprise du salon
            ChameleoRelayConnect(url);
            retryAt = Time.unscaledTime + RetryDelay;
        }

        /// <summary>Lit les messages reçus du relais et les traduit en événements du salon ; relance la connexion si elle est tombée.</summary>
        public bool TryDequeue(out NetEvent e)
        {
            Pump();
            if (inbox.Count > 0) { e = inbox.Dequeue(); return true; }
            e = default;
            return false;
        }

        void Pump()
        {
            int state = ChameleoRelayState();
            if (state == 3 && Time.unscaledTime >= retryAt)
            {
                if (lastState != 3) Debug.Log("CHAMELEO_RELAIS connexion perdue, reconnexion…");
                foreach (int id in phones) inbox.Enqueue(new NetEvent { kind = NetEvent.Kind.Close, connection = id });
                phones.Clear();
                Connect();
            }
            lastState = state;
            string raw;
            while ((raw = ChameleoRelayPoll()) != null)
            {
                RelayMessage m;
                try { m = JsonUtility.FromJson<RelayMessage>(raw); } catch (ArgumentException) { continue; }
                if (m == null) continue;
                switch (m.t)
                {
                    case "room":
                        bool first = code != m.code;
                        code = m.code;
                        acces = m.acces;
                        key = m.key;
                        Debug.Log($"CHAMELEO_RELAIS salon {code} {(first ? "ouvert" : "repris")} ; manette : {JoinUrl}");
                        PlayerPrefs.SetString(SavedRoom, code);
                        PlayerPrefs.SetString(SavedKey, key);
                        PlayerPrefs.Save();
                        break;
                    case "open":
                        phones.Add(m.id);
                        inbox.Enqueue(new NetEvent { kind = NetEvent.Kind.Open, connection = m.id });
                        Debug.Log($"CHAMELEO_RELAIS téléphone {m.id} connecté ({phones.Count})");
                        break;
                    case "msg":
                        inbox.Enqueue(new NetEvent { kind = NetEvent.Kind.Message, connection = m.id, text = m.data });
                        break;
                    case "close":
                        if (phones.Remove(m.id)) inbox.Enqueue(new NetEvent { kind = NetEvent.Kind.Close, connection = m.id });
                        Debug.Log($"CHAMELEO_RELAIS téléphone {m.id} parti ({phones.Count})");
                        break;
                    case "error":
                        Debug.LogWarning($"CHAMELEO_RELAIS refus du relais : {m.m}");
                        break;
                }
            }
        }

        public bool Send(int connection, string text)
        {
            if (!phones.Contains(connection)) return false;
            ChameleoRelaySend("{\"t\":\"send\",\"id\":" + connection + ",\"data\":" + Quote(text) + "}");
            return true;
        }

        public void Broadcast(string text) => ChameleoRelaySend("{\"t\":\"broadcast\",\"data\":" + Quote(text) + "}");

        public void Disconnect(int connection)
        {
            if (phones.Remove(connection)) ChameleoRelaySend("{\"t\":\"close\",\"id\":" + connection + "}");
        }

        public void Dispose() { }

        /// <summary>Chaîne JSON (guillemets et caractères spéciaux échappés).</summary>
        static string Quote(string s)
        {
            var b = new System.Text.StringBuilder(s.Length + 8);
            b.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    default:
                        if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4"));
                        else b.Append(c);
                        break;
                }
            }
            return b.Append('"').ToString();
        }

        /// <summary>Dossier de la page du jeu (https://site/chameleo/?demo -> https://site/chameleo/).</summary>
        internal static string PageBase(string url)
        {
            if (string.IsNullOrEmpty(url)) return "";
            int cut = url.IndexOfAny(new[] { '?', '#' });
            if (cut >= 0) url = url.Substring(0, cut);
            int slash = url.LastIndexOf('/');
            return slash >= 0 ? url.Substring(0, slash + 1) : url + "/";
        }

        internal static string QueryValue(string url, string name)
        {
            int q = url != null ? url.IndexOf('?') : -1;
            if (q < 0) return null;
            foreach (var part in url.Substring(q + 1).Split('#')[0].Split('&'))
            {
                var kv = part.Split('=');
                if (kv.Length == 2 && kv[0] == name) return Uri.UnescapeDataString(kv[1]);
            }
            return null;
        }
    }
}
