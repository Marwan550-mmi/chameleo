using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Chameleo
{
    /// <summary>Événement réseau transmis au fil principal de Unity.</summary>
    public struct NetEvent
    {
        public enum Kind { Open, Message, Close }
        public Kind kind;
        public int connection;
        public string text;
    }

    /// <summary>
    /// Serveur HTTP + WebSocket minimal hébergé par le jeu (aucune dépendance) : il sert la manette web aux
    /// téléphones (http://IP:port/) et reçoit leurs commandes (ws://IP:port/ws). Les sockets tournent sur des fils
    /// d'arrière-plan ; les messages sont lus dans le fil principal via <see cref="TryDequeue"/>.
    /// </summary>
    public sealed class PhoneControllerServer : IPhoneTransport
    {
        const string WebSocketGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
        const int MaxHeader = 16 * 1024;
        const int MaxPayload = 64 * 1024;

        sealed class Connection
        {
            public int id;
            public TcpClient client;
            public NetworkStream stream;
            public readonly object sendLock = new object();
        }

        readonly ConcurrentQueue<NetEvent> inbox = new ConcurrentQueue<NetEvent>();
        readonly Dictionary<int, Connection> connections = new Dictionary<int, Connection>();
        readonly string html;
        TcpListener listener;
        Thread acceptThread;
        volatile bool running;
        int nextId;

        public int Port { get; private set; }
        public bool IsRunning => running;
        public int ConnectionCount { get { lock (connections) return connections.Count; } }
        /// <summary>Adresse de la manette sur le Wi-Fi local (même réseau que la télévision).</summary>
        public string JoinUrl => IsRunning ? $"http://{LocalAddress()}:{Port}" : "";
        public string RoomCode => "";

        public PhoneControllerServer(string controllerHtml) { html = controllerHtml ?? "<h1>Chaméléo</h1>"; }

        public bool Start(int port, out string error)
        {
            error = null;
            try
            {
                listener = new TcpListener(IPAddress.Any, port);
                listener.Start();
                Port = ((IPEndPoint)listener.LocalEndpoint).Port;
                running = true;
                acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "Chameleo-Accept" };
                acceptThread.Start();
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                running = false;
                return false;
            }
        }

        public bool TryDequeue(out NetEvent e) => inbox.TryDequeue(out e);

        void AcceptLoop()
        {
            while (running)
            {
                try
                {
                    var client = listener.AcceptTcpClient();
                    client.NoDelay = true;
                    new Thread(() => Handle(client)) { IsBackground = true, Name = "Chameleo-Client" }.Start();
                }
                catch (Exception)
                {
                    if (!running) return;
                }
            }
        }

        void Handle(TcpClient client)
        {
            Connection conn = null;
            try
            {
                var stream = client.GetStream();
                stream.ReadTimeout = 10000;
                string header = ReadHeader(stream);
                if (header == null) return;
                var lines = header.Split(new[] { "\r\n" }, StringSplitOptions.None);
                var request = lines[0].Split(' ');
                string path = request.Length > 1 ? request[1] : "/";
                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 1; i < lines.Length; i++)
                {
                    int c = lines[i].IndexOf(':');
                    if (c > 0) headers[lines[i].Substring(0, c).Trim()] = lines[i].Substring(c + 1).Trim();
                }
                if (path.StartsWith("/ws") && headers.TryGetValue("Upgrade", out var up) && up.ToLowerInvariant() == "websocket"
                    && headers.TryGetValue("Sec-WebSocket-Key", out var key))
                {
                    Handshake(stream, key);
                    stream.ReadTimeout = Timeout.Infinite;
                    conn = new Connection { id = Interlocked.Increment(ref nextId), client = client, stream = stream };
                    lock (connections) connections[conn.id] = conn;
                    inbox.Enqueue(new NetEvent { kind = NetEvent.Kind.Open, connection = conn.id });
                    ReadFrames(conn);
                }
                else if (path == "/" || path.StartsWith("/?") || path.StartsWith("/index") || path.StartsWith("/manette"))
                    WriteHttp(stream, "200 OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(html));
                else WriteHttp(stream, "404 Not Found", "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Introuvable"));
            }
            catch (Exception) { /* connexion fermée ou requête invalide : nettoyage ci-dessous */ }
            finally
            {
                if (conn != null)
                {
                    lock (connections) connections.Remove(conn.id);
                    inbox.Enqueue(new NetEvent { kind = NetEvent.Kind.Close, connection = conn.id });
                }
                try { client.Close(); } catch (Exception) { }
            }
        }

        static string ReadHeader(NetworkStream stream)
        {
            var buffer = new List<byte>(1024);
            int b, match = 0;
            while ((b = stream.ReadByte()) >= 0)
            {
                buffer.Add((byte)b);
                bool expectedCr = b == '\r' && (match == 0 || match == 2);
                bool expectedLf = b == '\n' && (match == 1 || match == 3);
                match = expectedCr || expectedLf ? match + 1 : (b == '\r' ? 1 : 0);
                if (match == 4) return Encoding.ASCII.GetString(buffer.ToArray());
                if (buffer.Count > MaxHeader) return null;
            }
            return null;
        }

        static void Handshake(NetworkStream stream, string key)
        {
            string accept;
            using (var sha = SHA1.Create())
                accept = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key + WebSocketGuid)));
            var response = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n" +
                           $"Sec-WebSocket-Accept: {accept}\r\n\r\n";
            var bytes = Encoding.ASCII.GetBytes(response);
            stream.Write(bytes, 0, bytes.Length);
        }

        static void WriteHttp(NetworkStream stream, string status, string type, byte[] body)
        {
            var head = Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\n" +
                                               "Cache-Control: no-store\r\nConnection: close\r\n\r\n");
            stream.Write(head, 0, head.Length);
            stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        void ReadFrames(Connection conn)
        {
            var s = conn.stream;
            var head = new byte[2];
            var message = new MemoryStream();
            while (running)
            {
                ReadExactly(s, head, 2);
                bool fin = (head[0] & 0x80) != 0;
                int opcode = head[0] & 0x0F;
                bool masked = (head[1] & 0x80) != 0;
                long len = head[1] & 0x7F;
                if (len == 126) { var ext = new byte[2]; ReadExactly(s, ext, 2); len = (ext[0] << 8) | ext[1]; }
                else if (len == 127) { var ext = new byte[8]; ReadExactly(s, ext, 8); len = 0; for (int i = 0; i < 8; i++) len = (len << 8) | ext[i]; }
                if (len > MaxPayload) throw new IOException("message trop long");
                var mask = new byte[4];
                if (masked) ReadExactly(s, mask, 4);
                var payload = new byte[len];
                if (len > 0) ReadExactly(s, payload, (int)len);
                if (masked) for (int i = 0; i < payload.Length; i++) payload[i] ^= mask[i % 4];
                switch (opcode)
                {
                    case 0x0:
                    case 0x1:
                        message.Write(payload, 0, payload.Length);
                        if (!fin) break;
                        inbox.Enqueue(new NetEvent { kind = NetEvent.Kind.Message, connection = conn.id, text = Encoding.UTF8.GetString(message.ToArray()) });
                        message.SetLength(0);
                        break;
                    case 0x8: SendFrame(conn, 0x8, new byte[0]); return;
                    case 0x9: SendFrame(conn, 0xA, payload); break;
                }
            }
        }

        static void ReadExactly(Stream s, byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = s.Read(buffer, read, count - read);
                if (n <= 0) throw new IOException("connexion fermée");
                read += n;
            }
        }

        public bool Send(int connection, string text)
        {
            Connection conn;
            lock (connections) connections.TryGetValue(connection, out conn);
            if (conn == null) return false;
            try { SendFrame(conn, 0x1, Encoding.UTF8.GetBytes(text)); return true; }
            catch (Exception) { return false; }
        }

        public void Broadcast(string text)
        {
            int[] ids;
            lock (connections) { ids = new int[connections.Count]; connections.Keys.CopyTo(ids, 0); }
            foreach (var id in ids) Send(id, text);
        }

        static void SendFrame(Connection conn, int opcode, byte[] payload)
        {
            lock (conn.sendLock)
            {
                var header = new List<byte> { (byte)(0x80 | opcode) };
                if (payload.Length < 126) header.Add((byte)payload.Length);
                else if (payload.Length <= ushort.MaxValue) { header.Add(126); header.Add((byte)(payload.Length >> 8)); header.Add((byte)payload.Length); }
                else { header.Add(127); for (int i = 7; i >= 0; i--) header.Add((byte)((long)payload.Length >> (8 * i))); }
                var h = header.ToArray();
                conn.stream.Write(h, 0, h.Length);
                conn.stream.Write(payload, 0, payload.Length);
                conn.stream.Flush();
            }
        }

        public void Disconnect(int connection)
        {
            Connection conn;
            lock (connections) connections.TryGetValue(connection, out conn);
            try { conn?.client.Close(); } catch (Exception) { }
        }

        public void Dispose()
        {
            running = false;
            try { listener?.Stop(); } catch (Exception) { }
            lock (connections)
            {
                foreach (var c in connections.Values) try { c.client.Close(); } catch (Exception) { }
                connections.Clear();
            }
        }

        /// <summary>Adresse IPv4 du réseau local à afficher sur la télévision.</summary>
        public static string LocalAddress()
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address)) return ua.Address.ToString();
                }
                foreach (var a in Dns.GetHostAddresses(Dns.GetHostName()))
                    if (a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)) return a.ToString();
            }
            catch (Exception) { }
            return "127.0.0.1";
        }
    }
}
