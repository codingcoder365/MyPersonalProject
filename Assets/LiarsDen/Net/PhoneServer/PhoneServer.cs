using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace LiarsDen.Net
{
    /// <summary>
    /// Tiny embedded HTTP + WebSocket server for phone controllers on the local network.
    /// <list type="bullet">
    /// <item><c>GET /anything</c> serves a static file from <see cref="WebRoot"/> (the phone page in StreamingAssets).</item>
    /// <item><c>GET /ws</c> with an Upgrade header becomes a WebSocket (RFC 6455, text frames only).</item>
    /// </list>
    /// Socket work happens on background threads. The game thread calls <see cref="TryDequeue"/> each frame to
    /// receive Connected / Message / Disconnected events, and <see cref="Send"/> / <see cref="Close"/>, which only queue.
    /// No dependencies beyond System.*, so it runs under Mono and IL2CPP and in EditMode tests.
    /// </summary>
    public sealed class PhoneServer : IPeerTransport, IDisposable
    {
        public enum EventKind { Connected, Message, Disconnected }

        public struct Event
        {
            public EventKind Kind;
            public int Connection;
            public string Text;
            // Monotonic receipt time is trusted transport metadata, never supplied in client JSON.
            internal long ReceivedTimestamp, HelloSequence;
            internal string HelloId, HelloCode;
        }

        const string WsGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

        static readonly Dictionary<string, string> ContentTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { ".html", "text/html; charset=utf-8" }, { ".js", "text/javascript; charset=utf-8" }, { ".css", "text/css; charset=utf-8" },
            { ".json", "application/json" }, { ".svg", "image/svg+xml" }, { ".png", "image/png" }, { ".ico", "image/x-icon" },
            { ".webmanifest", "application/manifest+json" }, { ".txt", "text/plain; charset=utf-8" },
        };

        readonly ConcurrentQueue<Event> events = new ConcurrentQueue<Event>();
        readonly ConcurrentDictionary<long, Event> pendingHellos = new ConcurrentDictionary<long, Event>();
        readonly ConcurrentDictionary<int, Conn> conns = new ConcurrentDictionary<int, Conn>();
        readonly ConcurrentDictionary<int, TcpClient> clients = new ConcurrentDictionary<int, TcpClient>();
        readonly object lifecycle = new object();
        TcpListener listener;
        Thread acceptThread;
        volatile bool running;
        int nextId, queuedMessages, queuedEvents;
        long nextHelloSequence;
        internal const int MaxPendingMessages = 512, MaxPendingEvents = 1024, MaxClients = 64;

        /// <summary>Folder the phone page is served from.</summary>
        public string WebRoot { get; }
        /// <summary>The port actually bound (after <see cref="Start"/>).</summary>
        public int Port { get; private set; }
        public bool Running => running;
        /// <summary>Largest WebSocket message accepted from a client (the prototype's relay used 32 KB).</summary>
        public int MaxMessageBytes = 32 * 1024;
        // Kept internal so transport tests can exercise the heartbeat without waiting 45 seconds.
        internal int PingIntervalMs = 15000, ReceiveTimeoutMs = 45000;
        /// <summary>Optional diagnostics sink (called from background threads).</summary>
        public Action<string> Log;

        public PhoneServer(string webRoot)
        {
            WebRoot = Path.GetFullPath(webRoot);
        }

        /// <summary>
        /// Listen on all interfaces. Tries <paramref name="port"/> then the next few ports if it's taken.
        /// Pass 0 for any free port (tests).
        /// </summary>
        public void Start(int port = 3000, int attempts = 10)
        {
            lock (lifecycle)
            {
                if (running) return;
                if (port < 0 || port > 65535) throw new ArgumentOutOfRangeException(nameof(port));
                Exception last = null;
                for (int i = 0; i < Math.Max(1, attempts); i++)
                {
                    int p = port == 0 ? 0 : port + i;
                    if (p > 65535) break;
                    try
                    {
                        listener = new TcpListener(IPAddress.Any, p);
                        listener.Start();
                        Port = ((IPEndPoint)listener.LocalEndpoint).Port;
                        running = true;
                        var boundListener = listener;
                        acceptThread = new Thread(() => AcceptLoop(boundListener)) { IsBackground = true, Name = "LiarsDen PhoneServer accept" };
                        acceptThread.Start();
                        return;
                    }
                    catch (SocketException e)
                    {
                        last = e;
                        try { listener?.Stop(); } catch { }
                        if (port == 0) break;
                    }
                }
                throw new InvalidOperationException("Couldn't open a port for phones.", last);
            }
        }

        public void Stop()
        {
            Thread oldAccept;
            lock (lifecycle)
            {
                if (!running) return;
                running = false;
                try { listener.Stop(); } catch { }
                listener = null;
                Port = 0;
                oldAccept = acceptThread;
                foreach (var c in conns.Values) c.Kill();
                // Include sockets still reading HTTP headers, before they become WebSockets.
                foreach (var c in clients.Values) try { c.Close(); } catch { }
            }
            if (oldAccept != null && oldAccept != Thread.CurrentThread) oldAccept.Join(1000);
        }

        public void Dispose() => Stop();

        public bool TryDequeue(out Event e)
        {
            if (!events.TryDequeue(out e)) return false;
            if (e.HelloSequence != 0) pendingHellos.TryRemove(e.HelloSequence, out _);
            Interlocked.Decrement(ref queuedEvents);
            if (e.Kind == EventKind.Message) Interlocked.Decrement(ref queuedMessages);
            return true;
        }

        // Only hello metadata is snapshotted; its count cannot exceed the bounded message queue.
        internal KeyValuePair<long, Event>[] PendingHellos() => pendingHellos.ToArray();
        internal int PendingMessageCount => Volatile.Read(ref queuedMessages);

        internal bool Post(EventKind kind, int connection, string text = null, long receivedTimestamp = 0)
        {
            if (kind == EventKind.Message && Interlocked.Increment(ref queuedMessages) > MaxPendingMessages)
            { Interlocked.Decrement(ref queuedMessages); return false; }
            var e = new Event { Kind=kind,Connection=connection,Text=text,
                ReceivedTimestamp=receivedTimestamp == 0 ? System.Diagnostics.Stopwatch.GetTimestamp() : receivedTimestamp };
            if (kind == EventKind.Message)
            {
                // Parse just once on the reader for the small reconnect look-ahead. Main-thread authority
                // still validates the original message; no room or game state is touched here.
                var m = JsonReader.TryParseObject(text);
                if (m != null && m.TryGetValue("op",out var op) && op is string operation && operation == "hello"
                    && m.TryGetValue("id",out var rawId) && rawId is string id && id.Length > 0)
                {
                    e.HelloId = id.Length > 64 ? id.Substring(0,64) : id;
                    m.TryGetValue("code",out var code); e.HelloCode=Protocol.CleanCode(code);
                    e.HelloSequence = Interlocked.Increment(ref nextHelloSequence);
                    pendingHellos.TryAdd(e.HelloSequence,e);
                }
            }
            Interlocked.Increment(ref queuedEvents);
            events.Enqueue(e);
            return true;
        }

        public int ConnectionCount => conns.Count;

        public void Send(int connection, string text)
        {
            if (conns.TryGetValue(connection, out var c)) c.Enqueue(Frame(0x1, Encoding.UTF8.GetBytes(text)));
        }

        public void Close(int connection)
        {
            if (conns.TryGetValue(connection, out var c)) c.CloseAfterFlush();
        }

        // ---------- accept + HTTP ----------

        void AcceptLoop(TcpListener boundListener)
        {
            while (running && ReferenceEquals(listener, boundListener))
            {
                TcpClient client;
                try { client = boundListener.AcceptTcpClient(); }
                catch { return; }
                int id;
                lock (lifecycle)
                {
                    if (!running || !ReferenceEquals(listener, boundListener)) { client.Close(); return; }
                    // Bound readers and lifecycle-event backlog as well as messages; ordinary browser asset
                    // parallelism fits comfortably. Rejected sockets never enter room/session state.
                    if (clients.Count >= MaxClients || Volatile.Read(ref queuedEvents) >= MaxPendingEvents)
                    { client.Close(); continue; }
                    id = Interlocked.Increment(ref nextId);
                    clients[id] = client;
                }
                var t = new Thread(() => HandleClient(id, client, boundListener)) { IsBackground = true, Name = "LiarsDen PhoneServer client" };
                t.Start();
            }
        }

        void HandleClient(int id, TcpClient client, TcpListener boundListener)
        {
            Conn conn = null;
            try
            {
                client.NoDelay = true;
                var stream = client.GetStream();
                stream.ReadTimeout = 10000;
                stream.WriteTimeout = 10000;
                var request = ReadRequest(stream);
                if (request == null) { client.Close(); return; }

                if (request.Path == "/ws")
                {
                    var key = request.Header("sec-websocket-key");
                    bool validKey;
                    try { validKey = Convert.FromBase64String(key).Length == 16; } catch { validKey = false; }
                    if (request.Method != "GET" || request.Version != "HTTP/1.1" || !validKey ||
                        request.Header("sec-websocket-version") != "13" ||
                        !request.Header("upgrade").Equals("websocket", StringComparison.OrdinalIgnoreCase) ||
                        !Array.Exists(request.Header("connection").Split(','), x => x.Trim().Equals("upgrade", StringComparison.OrdinalIgnoreCase)))
                    { Respond(stream, 400, "Bad Request", "text/plain", Encoding.UTF8.GetBytes("Bad WebSocket request")); return; }
                    string accept;
                    using (var sha = SHA1.Create()) accept = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key.Trim() + WsGuid)));
                    var hs = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n";
                    var bytes = Encoding.ASCII.GetBytes(hs);
                    stream.Write(bytes, 0, bytes.Length);

                    lock (lifecycle)
                    {
                        if (!running || !ReferenceEquals(listener, boundListener)) return;
                        conn = new Conn(this, id, client, stream);
                        conns[id] = conn;
                        Post(EventKind.Connected,id);
                        conn.StartWriter();
                    }
                    stream.ReadTimeout = ReceiveTimeoutMs; // fixed-timer pings elicit pongs even from spectators
                    ReadFrames(conn, stream);
                }
                else
                {
                    ServeFile(stream, request);
                    client.Close();
                }
            }
            catch (Exception e)
            {
                if (running && !(e is IOException) && !(e is ObjectDisposedException) && !(e is SocketException)) Log?.Invoke("PhoneServer: " + e.Message);
            }
            finally
            {
                // A graceful close belongs to the writer: it must flush queued errors and the close response.
                if (conn != null)
                {
                    conn.FinishReading();
                    if (!conn.Closing) conn.Kill();
                }
                else try { client.Close(); } catch { }
                clients.TryRemove(id, out _);
            }
        }

        sealed class Request
        {
            public string Method, Path, Version;
            public readonly Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public string Header(string name) => Headers.TryGetValue(name, out var v) ? v : "";
        }

        static Request ReadRequest(Stream stream)
        {
            var buf = new List<byte>(1024);
            bool ended = false;
            while (buf.Count < 8192)
            {
                int b = stream.ReadByte();
                if (b < 0) return null;
                buf.Add((byte)b);
                int n = buf.Count;
                if (n >= 4 && buf[n - 4] == '\r' && buf[n - 3] == '\n' && buf[n - 2] == '\r' && buf[n - 1] == '\n')
                {
                    ended = true;
                    break;
                }
            }
            if (!ended) return null; // headers too big or truncated
            var lines = Encoding.ASCII.GetString(buf.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
            var first = lines[0].Split(' ');
            if (first.Length != 3) return null;
            var req = new Request { Method = first[0], Path = first[1], Version = first[2] };
            int q = req.Path.IndexOf('?');
            if (q >= 0) req.Path = req.Path.Substring(0, q);
            for (int i = 1; i < lines.Length; i++)
            {
                int c = lines[i].IndexOf(':');
                if (c > 0) req.Headers[lines[i].Substring(0, c).Trim()] = lines[i].Substring(c + 1).Trim();
            }
            return req;
        }

        void ServeFile(Stream stream, Request req)
        {
            if (req.Method != "GET" && req.Method != "HEAD")
            {
                Respond(stream, 405, "Method Not Allowed", "text/plain", Encoding.UTF8.GetBytes("GET only"));
                return;
            }
            string path;
            try { path = Uri.UnescapeDataString(req.Path); } catch { path = "/"; }
            if (path == "/" || path.Length == 0) path = "/index.html";
            var full = ResolveFile(path);
            if (full == null)
            {
                Respond(stream, 404, "Not Found", "text/plain", Encoding.UTF8.GetBytes("Not found"));
                return;
            }
            ContentTypes.TryGetValue(Path.GetExtension(full), out var type);
            var body = File.ReadAllBytes(full);
            Respond(stream, 200, "OK", type ?? "application/octet-stream", req.Method == "HEAD" ? null : body, body.Length);
        }

        /// <summary>Map a URL path to a file inside <see cref="WebRoot"/>, or null (missing, or an escape attempt).</summary>
        internal string ResolveFile(string urlPath)
        {
            if (urlPath.IndexOf('\0') >= 0 || urlPath.Contains("..") || urlPath.Contains("\\") || urlPath.Contains(":")) return null;
            string rel = urlPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            string full;
            try { full = Path.GetFullPath(Path.Combine(WebRoot, rel)); } catch { return null; }
            string root = WebRoot.EndsWith(Path.DirectorySeparatorChar.ToString()) ? WebRoot : WebRoot + Path.DirectorySeparatorChar;
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return null;
            return File.Exists(full) ? full : null;
        }

        static void Respond(Stream stream, int code, string reason, string type, byte[] body, int length = -1)
        {
            int len = length >= 0 ? length : body?.Length ?? 0;
            var head = $"HTTP/1.1 {code} {reason}\r\nContent-Type: {type}\r\nContent-Length: {len}\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n";
            var h = Encoding.ASCII.GetBytes(head);
            stream.Write(h, 0, h.Length);
            if (body != null) stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        // ---------- WebSocket frames ----------

        void ReadFrames(Conn conn, Stream stream)
        {
            using (var message = new MemoryStream())
            {
                var header = new byte[14];
                var utf8 = new UTF8Encoding(false, true);
                bool fragmented = false;
                while (running && conn.Alive)
                {
                    ReadExactly(stream, header, 0, 2);
                    if (conn.Closing) return;
                    bool fin = (header[0] & 0x80) != 0;
                    int opcode = header[0] & 0x0F;
                    bool masked = (header[1] & 0x80) != 0;
                    long len = header[1] & 0x7F;
                    if ((header[0] & 0x70) != 0 || !masked ||
                        (opcode != 0 && opcode != 1 && opcode != 8 && opcode != 9 && opcode != 10))
                    { conn.CloseAfterFlush(1002); return; }
                    if (len == 126) { ReadExactly(stream, header, 0, 2); len = (header[0] << 8) | header[1]; }
                    else if (len == 127)
                    {
                        ReadExactly(stream, header, 0, 8);
                        len = 0;
                        for (int i = 0; i < 8; i++) len = (len << 8) | header[i];
                    }
                    bool control = opcode >= 8;
                    if (len < 0 || (control && (!fin || len > 125)) ||
                        (opcode == 0 && !fragmented) || (opcode == 1 && fragmented))
                    { conn.CloseAfterFlush(1002); return; }
                    if (!control && (len > MaxMessageBytes || message.Length + len > MaxMessageBytes))
                    { conn.CloseAfterFlush(1009); return; }
                    var mask = new byte[4];
                    ReadExactly(stream, mask, 0, 4);
                    var payload = new byte[len];
                    ReadExactly(stream, payload, 0, (int)len);
                    for (int i = 0; i < payload.Length; i++) payload[i] ^= mask[i & 3];

                    switch (opcode)
                    {
                        case 0x0: // continuation
                        case 0x1: // text
                            if (opcode == 0x1) message.SetLength(0);
                            message.Write(payload, 0, payload.Length);
                            fragmented = !fin;
                            if (fin)
                            {
                                string text;
                                try { text = utf8.GetString(message.GetBuffer(), 0, (int)message.Length); }
                                catch (DecoderFallbackException) { conn.CloseAfterFlush(1007); return; }
                                message.SetLength(0);
                                if (!Post(EventKind.Message,conn.Id,text)) { conn.CloseAfterFlush(1008); return; }
                            }
                            break;
                        case 0x8: // close: answer with a close frame, then hang up
                            if (payload.Length == 1) { conn.CloseAfterFlush(1002); return; }
                            if (payload.Length >= 2)
                            {
                                int code = payload[0] * 256 + payload[1];
                                if (code < 1000 || code >= 5000 || code == 1004 || code == 1005 || code == 1006 ||
                                    (code >= 1015 && code < 3000)) { conn.CloseAfterFlush(1002); return; }
                                try { utf8.GetString(payload, 2, payload.Length - 2); }
                                catch (DecoderFallbackException) { conn.CloseAfterFlush(1007); return; }
                            }
                            conn.CloseAfterFlush(1000, payload);
                            return;
                        case 0x9: // ping
                            conn.Enqueue(Frame(0xA, payload));
                            break;
                        case 0xA: // pong
                            break;
                        default: // binary or unknown: not part of our protocol
                            return;
                    }
                }
            }
        }

        static void ReadExactly(Stream s, byte[] buf, int offset, int count)
        {
            while (count > 0)
            {
                int n = s.Read(buf, offset, count);
                if (n <= 0) throw new IOException("connection closed");
                offset += n;
                count -= n;
            }
        }

        /// <summary>A server-to-client frame (never masked).</summary>
        internal static byte[] Frame(int opcode, byte[] payload)
        {
            int len = payload.Length;
            int headerLen = len < 126 ? 2 : len <= 0xFFFF ? 4 : 10;
            var f = new byte[headerLen + len];
            f[0] = (byte)(0x80 | opcode);
            if (len < 126) f[1] = (byte)len;
            else if (len <= 0xFFFF)
            {
                f[1] = 126;
                f[2] = (byte)(len >> 8);
                f[3] = (byte)len;
            }
            else
            {
                f[1] = 127;
                for (int i = 0; i < 8; i++) f[2 + i] = (byte)((long)len >> (56 - 8 * i));
            }
            Buffer.BlockCopy(payload, 0, f, headerLen, len);
            return f;
        }

        /// <summary>One WebSocket connection: a reader (the client thread) and a writer thread fed by a queue.</summary>
        sealed class Conn
        {
            const int MaxQueued = 256;
            readonly PhoneServer server;
            readonly TcpClient client;
            readonly Stream stream;
            readonly BlockingCollection<byte[]> outgoing = new BlockingCollection<byte[]>(new ConcurrentQueue<byte[]>());
            readonly object readerGate = new object();
            bool readerFinished;
            int dead;
            volatile bool closing;

            public readonly int Id;
            public bool Alive => dead == 0;
            public bool Closing => closing;

            public Conn(PhoneServer server, int id, TcpClient client, Stream stream)
            {
                this.server = server;
                Id = id;
                this.client = client;
                this.stream = stream;
            }

            public void StartWriter() => new Thread(WriteLoop) { IsBackground = true, Name = "LiarsDen PhoneServer writer " + Id }.Start();

            public void Enqueue(byte[] frame)
            {
                if (dead != 0 || closing || outgoing.IsAddingCompleted) return;
                if (outgoing.Count > MaxQueued) { Kill(); return; } // a client that stopped reading
                try { outgoing.Add(frame); } catch (InvalidOperationException) { }
            }

            /// <summary>Send what's queued, then a close frame, then hang up.</summary>
            public void CloseAfterFlush(int code = 1000, byte[] payload = null)
            {
                if (closing) return;
                closing = true;
                try
                {
                    outgoing.Add(Frame(0x8, payload ?? new[] { (byte)(code >> 8), (byte)code }));
                    outgoing.CompleteAdding();
                }
                catch (InvalidOperationException) { }
            }

            void WriteLoop()
            {
                // Ping on a fixed schedule even while states stream out: the client's pongs are what keep the
                // reader's 45 s timeout from firing on a phone that's just watching.
                int pingEveryMs = Math.Max(1, server.PingIntervalMs);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                long nextPing = pingEveryMs;
                try
                {
                    while (dead == 0)
                    {
                        int wait = (int)Math.Max(0, Math.Min(pingEveryMs, nextPing - clock.ElapsedMilliseconds));
                        if (outgoing.TryTake(out var frame, wait))
                        {
                            stream.Write(frame, 0, frame.Length);
                            stream.Flush();
                        }
                        else if (outgoing.IsCompleted) break;
                        if (!closing && clock.ElapsedMilliseconds >= nextPing)
                        {
                            var ping = Frame(0x9, new byte[0]);
                            stream.Write(ping, 0, ping.Length);
                            stream.Flush();
                            nextPing = clock.ElapsedMilliseconds + pingEveryMs;
                        }
                    }
                    if (closing && dead == 0)
                    {
                        // Flush the WebSocket close before half-closing TCP. Closing a socket with unread
                        // client bytes can produce an RST on Windows and discard that close frame.
                        client.Client.Shutdown(SocketShutdown.Send);
                        lock (readerGate)
                            if (!readerFinished) Monitor.Wait(readerGate, 1000);
                    }
                }
                catch { }
                finally { Kill(); }
            }

            public void FinishReading()
            {
                if (closing && dead == 0)
                {
                    // Only the reader owns incoming bytes. Drain the rejected frame/peer close, bounded
                    // so a misbehaving or sleeping phone cannot keep a shutdown connection alive.
                    try
                    {
                        stream.ReadTimeout = 250;
                        var clock = System.Diagnostics.Stopwatch.StartNew();
                        var discard = new byte[1024];
                        while (clock.ElapsedMilliseconds < 750 && stream.Read(discard, 0, discard.Length) > 0) { }
                    }
                    catch (IOException) { }
                    catch (ObjectDisposedException) { }
                }
                lock (readerGate)
                {
                    readerFinished = true;
                    Monitor.PulseAll(readerGate);
                }
            }

            public void Kill()
            {
                if (Interlocked.Exchange(ref dead, 1) != 0) return;
                try { outgoing.CompleteAdding(); } catch { }
                try { client.Close(); } catch { }
                server.conns.TryRemove(Id, out _);
                server.Post(EventKind.Disconnected,Id);
            }
        }
    }
}
