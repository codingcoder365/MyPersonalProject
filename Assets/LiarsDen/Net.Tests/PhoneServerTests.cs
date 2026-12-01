using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    /// <summary>Real loopback sockets: browser compatibility, shutdown, and untrusted protocol input.</summary>
    public class PhoneServerTests
    {
        PhoneServer server;
        string folder;
        const string Page = "<!doctype html><title>Phone controller</title>";

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "LiarsDen-NetTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "index.html"), Page, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(folder, "phone.js"), "window.phone = true;", new UTF8Encoding(false));
            server = new PhoneServer(folder);
            server.Start(0);
        }

        [TearDown]
        public void TearDown()
        {
            server?.Dispose();
            if (folder != null && Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        [Test]
        public void HttpClient_CanLoadPhonePageAndScript_WithRoomCodeQuery()
        {
            using (var http = new HttpClient(new HttpClientHandler { UseProxy = false }))
            {
                http.Timeout = TimeSpan.FromSeconds(3);
                var response = http.GetAsync("http://127.0.0.1:" + server.Port + "/?code=ABCD").GetAwaiter().GetResult();
                Assert.AreEqual(200, (int)response.StatusCode);
                Assert.AreEqual("text/html", response.Content.Headers.ContentType.MediaType);
                Assert.AreEqual(Page, response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                Assert.AreEqual("window.phone = true;", http.GetStringAsync("http://127.0.0.1:" + server.Port + "/phone.js").GetAwaiter().GetResult());
            }
        }

        [TestCase("/%2e%2e/secret.txt")]
        [TestCase("/..%5csecret.txt")]
        [TestCase("/C:%5cWindows%5cwin.ini")]
        [TestCase("/index.html%00")]
        [TestCase("/missing.js")]
        public void Http_RejectsTraversalAndMissingFiles(string path)
        {
            StringAssert.StartsWith("HTTP/1.1 404 ", Request("GET " + path + " HTTP/1.1\r\nHost: localhost\r\n\r\n"));
        }

        [Test]
        public void Http_HeadHasContentLengthWithoutBody_AndPostIsRejected()
        {
            string head = Request("HEAD / HTTP/1.1\r\nHost: localhost\r\n\r\n");
            StringAssert.Contains("Content-Length: " + Encoding.UTF8.GetByteCount(Page), head);
            Assert.AreEqual(head.IndexOf("\r\n\r\n", StringComparison.Ordinal) + 4, head.Length);
            StringAssert.StartsWith("HTTP/1.1 405 ", Request("POST / HTTP/1.1\r\nHost: localhost\r\n\r\n"));
        }

        [TestCase("POST", "13", "dGhlIHNhbXBsZSBub25jZQ==", "Upgrade")]
        [TestCase("GET", "12", "dGhlIHNhbXBsZSBub25jZQ==", "Upgrade")]
        [TestCase("GET", "13", "not-a-key", "Upgrade")]
        [TestCase("GET", "13", "dGhlIHNhbXBsZSBub25jZQ==", "keep-alive")]
        public void WebSocket_RejectsInvalidHandshake(string method, string version, string key, string connection)
        {
            string request = method + " /ws HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: " + connection +
                "\r\nSec-WebSocket-Version: " + version + "\r\nSec-WebSocket-Key: " + key + "\r\n\r\n";
            StringAssert.StartsWith("HTTP/1.1 400 ", Request(request));
            Assert.AreEqual(0, server.ConnectionCount);
        }

        [Test]
        public void ClientWebSocket_ExchangesUnicodeAndFragmentedMessages()
        {
            using (var ws = Connect())
            {
                int connection = WaitEvent(PhoneServer.EventKind.Connected).Connection;
                byte[] first = Encoding.UTF8.GetBytes("{\"op\":\"hello\",\"name\":\"");
                byte[] last = Encoding.UTF8.GetBytes(new string('x', 300) + "🦝\"}");
                Send(ws, first, false);
                Send(ws, last, true);
                var message = WaitEvent(PhoneServer.EventKind.Message);
                Assert.AreEqual(connection, message.Connection);
                Assert.AreEqual(Encoding.UTF8.GetString(first) + Encoding.UTF8.GetString(last), message.Text);
                server.Send(connection, "{\"op\":\"welcome\",\"name\":\"🦝\"}");
                Assert.AreEqual("{\"op\":\"welcome\",\"name\":\"🦝\"}", ReceiveText(ws));
            }
        }

        [Test]
        public void ServerClose_FlushesRejectionBeforeCloseFrame()
        {
            using (var ws = Connect())
            {
                int id = WaitEvent(PhoneServer.EventKind.Connected).Connection;
                server.Send(id, "{\"op\":\"reject\",\"reason\":\"Wrong room\"}");
                server.Close(id);
                Assert.AreEqual("{\"op\":\"reject\",\"reason\":\"Wrong room\"}", ReceiveText(ws));
                using (var timeout = new CancellationTokenSource(3000))
                {
                    var result = ws.ReceiveAsync(new ArraySegment<byte>(new byte[128]), timeout.Token).GetAwaiter().GetResult();
                    Assert.AreEqual(WebSocketMessageType.Close, result.MessageType);
                    Assert.AreEqual(WebSocketCloseStatus.NormalClosure, result.CloseStatus);
                }
                Assert.AreEqual(id, WaitEvent(PhoneServer.EventKind.Disconnected).Connection);
            }
        }

        [Test]
        public void ClientClose_CompletesBrowserCloseHandshake()
        {
            using (var ws = Connect())
            using (var timeout = new CancellationTokenSource(3000))
            {
                int id = WaitEvent(PhoneServer.EventKind.Connected).Connection;
                ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "leaving", timeout.Token).GetAwaiter().GetResult();
                Assert.AreEqual(WebSocketState.Closed, ws.State);
                Assert.AreEqual(id, WaitEvent(PhoneServer.EventKind.Disconnected).Connection);
            }
        }

        [Test]
        public void Stop_ClosesPendingHttpAndWebSocket_ThenRestartAcceptsFreshClients()
        {
            using (var pending = new TcpClient())
            using (var ws = Connect())
            {
                int id = WaitEvent(PhoneServer.EventKind.Connected).Connection;
                pending.Connect("127.0.0.1", server.Port);
                pending.GetStream().ReadTimeout = 3000;
                byte[] partial = Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\n");
                pending.GetStream().Write(partial, 0, partial.Length);
                server.Stop();
                Assert.IsFalse(server.Running);
                Assert.AreEqual(0, server.ConnectionCount);
                Assert.AreEqual(id, WaitEvent(PhoneServer.EventKind.Disconnected).Connection);
                try { Assert.AreEqual(-1, pending.GetStream().ReadByte()); }
                catch (IOException) { /* Closing unread input can reset a TCP socket on Windows. */ }
                server.Start(0);
                StringAssert.Contains(Page, Request("GET / HTTP/1.1\r\nHost: localhost\r\n\r\n"));
                using (var fresh = Connect())
                    Assert.Greater(WaitEvent(PhoneServer.EventKind.Connected).Connection, id);
            }
        }

        [Test]
        public void Ping_ContinuesWhileStatesStream_AndPongsKeepSpectatorAlive()
        {
            server.PingIntervalMs = 60;
            server.ReceiveTimeoutMs = 400;
            using (var client = ConnectRaw())
            {
                int id = WaitEvent(PhoneServer.EventKind.Connected).Connection;
                var stream = client.GetStream();
                var clock = Stopwatch.StartNew();
                int pings = 0;
                while (clock.ElapsedMilliseconds < 650)
                {
                    server.Send(id, "{\"op\":\"state\"}");
                    var frame = ReadFrame(stream, out int opcode);
                    if (opcode == 9)
                    {
                        pings++;
                        WriteFrame(stream, 10, frame);
                    }
                    else Assert.AreEqual(1, opcode);
                    Thread.Sleep(8);
                }
                Assert.GreaterOrEqual(pings, 3, "outgoing state traffic must not postpone heartbeat pings");
                Assert.AreEqual(1, server.ConnectionCount, "pongs kept the incoming read alive beyond its timeout");
            }
        }

        [TestCase(0, true, true, 0, 1002)] // continuation without a starting text fragment
        [TestCase(1, true, false, 0, 1002)] // browsers must mask frames
        [TestCase(1, true, true, 64, 1002)] // no compression extension was negotiated
        [TestCase(9, false, true, 0, 1002)] // fragmented control frame
        public void WebSocket_RejectsMalformedFrames(int opcode, bool final, bool masked, int reserved, int status)
        {
            using (var client = ConnectRaw())
            {
                WaitEvent(PhoneServer.EventKind.Connected);
                WriteFrame(client.GetStream(), opcode, new byte[0], final, masked, reserved);
                byte[] frame = ReadFrame(client.GetStream(), out int received);
                Assert.AreEqual(8, received);
                Assert.AreEqual(status, frame[0] * 256 + frame[1]);
                WaitEvent(PhoneServer.EventKind.Disconnected);
            }
        }

        [Test]
        public void WebSocket_RejectsInvalidUtf8()
        {
            using (var client = ConnectRaw())
            {
                WaitEvent(PhoneServer.EventKind.Connected);
                WriteFrame(client.GetStream(), 1, new byte[] { 0xC3, 0x28 });
                byte[] frame = ReadFrame(client.GetStream(), out int opcode);
                Assert.AreEqual(8, opcode);
                Assert.AreEqual(1007, frame[0] * 256 + frame[1]);
            }
        }

        [Test]
        public void MessageLimit_AppliesAcrossFragments_ButNotToInterleavedPing()
        {
            server.MaxMessageBytes = 32;
            using (var client = ConnectRaw())
            {
                WaitEvent(PhoneServer.EventKind.Connected);
                var stream = client.GetStream();
                WriteFrame(stream, 1, Encoding.UTF8.GetBytes(new string('a', 16)), false);
                WriteFrame(stream, 9, new byte[125]);
                Assert.AreEqual(125, ReadFrame(stream, out int opcode).Length);
                Assert.AreEqual(10, opcode);
                WriteFrame(stream, 0, Encoding.UTF8.GetBytes(new string('b', 16)));
                Assert.AreEqual(new string('a', 16) + new string('b', 16), WaitEvent(PhoneServer.EventKind.Message).Text);
                WriteFrame(stream, 1, new byte[20], false);
                WriteFrame(stream, 0, new byte[20]);
                byte[] close = ReadFrame(stream, out opcode);
                Assert.AreEqual(8, opcode);
                Assert.AreEqual(1009, close[0] * 256 + close[1]);
            }
        }

        string Request(string request)
        {
            using (var client = new TcpClient("127.0.0.1", server.Port))
            {
                var stream = client.GetStream();
                stream.ReadTimeout = 3000;
                byte[] bytes = Encoding.ASCII.GetBytes(request);
                stream.Write(bytes, 0, bytes.Length);
                using (var output = new MemoryStream())
                {
                    stream.CopyTo(output);
                    return Encoding.UTF8.GetString(output.ToArray());
                }
            }
        }

        ClientWebSocket Connect()
        {
            var ws = new ClientWebSocket();
            using (var timeout = new CancellationTokenSource(3000))
                ws.ConnectAsync(new Uri("ws://127.0.0.1:" + server.Port + "/ws"), timeout.Token).GetAwaiter().GetResult();
            return ws;
        }

        TcpClient ConnectRaw()
        {
            var client = new TcpClient("127.0.0.1", server.Port);
            var stream = client.GetStream();
            stream.ReadTimeout = 3000;
            byte[] request = Encoding.ASCII.GetBytes("GET /ws HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: keep-alive, Upgrade\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n");
            stream.Write(request, 0, request.Length);
            var header = new StringBuilder();
            while (!header.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
            {
                int b = stream.ReadByte();
                Assert.GreaterOrEqual(b, 0, "handshake ended unexpectedly");
                header.Append((char)b);
            }
            StringAssert.StartsWith("HTTP/1.1 101 ", header.ToString());
            StringAssert.Contains("Sec-WebSocket-Accept: s3pPLMBiTxaQ9kYGzzhZRbK+xOo=", header.ToString());
            return client;
        }

        PhoneServer.Event WaitEvent(PhoneServer.EventKind kind)
        {
            var clock = Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < 3000)
            {
                while (server.TryDequeue(out var e)) if (e.Kind == kind) return e;
                Thread.Sleep(5);
            }
            Assert.Fail("Timed out waiting for " + kind);
            return default;
        }

        static void Send(ClientWebSocket ws, byte[] bytes, bool final)
        {
            using (var timeout = new CancellationTokenSource(3000))
                ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, final, timeout.Token).GetAwaiter().GetResult();
        }

        static string ReceiveText(ClientWebSocket ws)
        {
            using (var timeout = new CancellationTokenSource(3000))
            using (var output = new MemoryStream())
            {
                var buffer = new byte[512];
                WebSocketReceiveResult result;
                do
                {
                    result = ws.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token).GetAwaiter().GetResult();
                    Assert.AreEqual(WebSocketMessageType.Text, result.MessageType);
                    output.Write(buffer, 0, result.Count);
                } while (!result.EndOfMessage);
                return Encoding.UTF8.GetString(output.ToArray());
            }
        }

        static void WriteFrame(Stream stream, int opcode, byte[] payload, bool final = true, bool masked = true, int reserved = 0)
        {
            Assert.LessOrEqual(payload.Length, 125, "this raw fixture only writes short frames");
            byte[] frame = new byte[2 + (masked ? 4 : 0) + payload.Length];
            frame[0] = (byte)(opcode | reserved | (final ? 128 : 0));
            frame[1] = (byte)(payload.Length | (masked ? 128 : 0));
            byte[] mask = { 1, 2, 3, 4 };
            if (masked) Buffer.BlockCopy(mask, 0, frame, 2, 4);
            for (int i = 0; i < payload.Length; i++) frame[2 + (masked ? 4 : 0) + i] = (byte)(payload[i] ^ (masked ? mask[i & 3] : 0));
            stream.Write(frame, 0, frame.Length);
        }

        static byte[] ReadFrame(Stream stream, out int opcode)
        {
            int first = stream.ReadByte(), second = stream.ReadByte();
            Assert.GreaterOrEqual(first, 0, "socket closed before a WebSocket frame");
            Assert.GreaterOrEqual(second, 0);
            opcode = first & 15;
            Assert.AreEqual(0, second & 128, "server frames must not be masked");
            int length = second & 127;
            if (length == 126) length = stream.ReadByte() * 256 + stream.ReadByte();
            Assert.Less(length, 65536);
            byte[] payload = new byte[length];
            int offset = 0;
            while (offset < length)
            {
                int read = stream.Read(payload, offset, length - offset);
                Assert.Greater(read, 0);
                offset += read;
            }
            return payload;
        }
    }
}
