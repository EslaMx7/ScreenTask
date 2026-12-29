using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ScreenTask.Core.Capture;
using ScreenTask.Core.Network;
using ScreenTask.Core.Streaming;
using ScreenTask.WebServer;
using Xunit;

namespace ScreenTask.Tests.Integration
{
    public class EmbeddedWebServerIntegrationTests : IAsyncLifetime
    {
        private readonly StreamBroadcaster _broadcaster;
        private readonly ScreenCaptureEngine _captureEngine;
        private readonly EmbeddedWebServer _server;
        private readonly HttpClient _http;
        private readonly int _testPort = 7892;

        public EmbeddedWebServerIntegrationTests()
        {
            _broadcaster = new StreamBroadcaster(75);
            _captureEngine = new ScreenCaptureEngine(_broadcaster);
            _server = new EmbeddedWebServer(_broadcaster, _captureEngine);
            _http = new HttpClient();
        }

        public async Task InitializeAsync()
        {
            await _server.StartAsync("127.0.0.1", _testPort);
        }

        public async Task DisposeAsync()
        {
            _http.Dispose();
            await _server.DisposeAsync();
            _captureEngine.Dispose();
            _broadcaster.Dispose();
        }

        [Fact]
        public async Task Stop_WaitsForSlowViewerToReceiveTheEndMessage()
        {
            using var host = new StreamBroadcaster(80);
            using var engine = new ScreenCaptureEngine(host);
            await using var server = new EmbeddedWebServer(host, engine);
            await server.StartAsync("127.0.0.1", 0);
            using var viewer = new ClientWebSocket();
            await viewer.ConnectAsync(new Uri($"ws://127.0.0.1:{server.Port}/stream/ws"), CancellationToken.None);
            while (host.ConnectedSessions.Count == 0) await Task.Delay(10);

            var stop = server.StopAsync();
            await Task.Delay(200);
            Assert.False(stop.IsCompleted);
            var result = await viewer.ReceiveAsync(new byte[1024], CancellationToken.None);
            Assert.Equal(WebSocketMessageType.Close, result.MessageType);
            Assert.Equal("Sharing ended", viewer.CloseStatusDescription);
            await viewer.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None);
            await stop.WaitAsync(TimeSpan.FromSeconds(5));
        }

        [Fact]
        public async Task Viewer_ReceivesFreezeStatusAndExplicitHostStop()
        {
            using var socket = new ClientWebSocket();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{_testPort}/stream/ws"), timeout.Token);
            _captureEngine.IsFrozen = true;
            using var status = JsonDocument.Parse(await _http.GetStringAsync($"http://127.0.0.1:{_testPort}/api/status", timeout.Token));
            Assert.True(status.RootElement.GetProperty("frozen").GetBoolean());
            while (_broadcaster.ConnectedClientsCount == 0) await Task.Delay(10, timeout.Token);
            var closed = socket.ReceiveAsync(new ArraySegment<byte>(new byte[256]), timeout.Token);
            await _server.StopAsync();
            var result = await closed;
            Assert.Equal(WebSocketMessageType.Close, result.MessageType);
            Assert.Equal("Sharing ended", result.CloseStatusDescription);
        }

        [Fact]
        public async Task GetIndexPage_ReturnsHttp200AndValidHtml()
        {
            var res = await _http.GetAsync($"http://127.0.0.1:{_testPort}/");

            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            Assert.Contains("text/html", res.Content.Headers.ContentType?.ToString());

            var html = await res.Content.ReadAsStringAsync();
            Assert.Contains("ScreenTask", html);
            Assert.Contains("screenCanvas", html);
            foreach (string control in new[] { "btnAudio", "btnZoom", "btnResetZoom", "btnScreenshot", "btnFullscreen", "btnDetails", "btnHide", "btnAudioDiag" })
                Assert.Contains($"id=\"{control}\"", html);
            Assert.Contains("aria-controls=\"streamDetails\"", html);
            Assert.Contains("id=\"streamDetails\" hidden", html);
        }

        [Fact]
        public async Task GetViewerCss_ReturnsHttp200AndCssContentType()
        {
            var res = await _http.GetAsync($"http://127.0.0.1:{_testPort}/viewer.css");

            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            Assert.Contains("text/css", res.Content.Headers.ContentType?.ToString());

            var css = await res.Content.ReadAsStringAsync();
            Assert.Contains(".simulated-fullscreen", css);
            Assert.Contains(".floating-toolbar", css);
            Assert.Contains("100dvh", css);
        }

        [Fact]
        public async Task GetViewerJs_ReturnsHttp200AndJavaScriptContentType()
        {
            var res = await _http.GetAsync($"http://127.0.0.1:{_testPort}/viewer.js");

            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            Assert.True(
                res.Content.Headers.ContentType?.ToString().Contains("javascript") == true,
                $"Expected javascript Content-Type, got: {res.Content.Headers.ContentType}");

            var js = await res.Content.ReadAsStringAsync();
            Assert.Contains("screenCanvas", js);
            Assert.Contains("simulated-fullscreen", js);

            // Verify JavaScript has valid syntax via node if installed
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "node",
                    Arguments = "-c -",
                    RedirectStandardInput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                if (proc != null)
                {
                    await proc.StandardInput.WriteAsync(js);
                    proc.StandardInput.Close();
                    var err = await proc.StandardError.ReadToEndAsync();
                    await proc.WaitForExitAsync();
                    Assert.True(proc.ExitCode == 0, $"viewer.js has syntax error: {err}");
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Node.js not installed on test runner; skip node syntax check
            }
        }

        [Fact]
        public async Task GetViewerI18nJs_ReturnsHttp200AndIncludesAllSevenLocales()
        {
            var res = await _http.GetAsync($"http://127.0.0.1:{_testPort}/viewer-i18n.js");

            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            Assert.True(
                res.Content.Headers.ContentType?.ToString().Contains("javascript") == true,
                $"Expected javascript Content-Type, got: {res.Content.Headers.ContentType}");

            var js = await res.Content.ReadAsStringAsync();
            Assert.Contains("ScreenTaskI18n", js);
            Assert.Contains("'zh-Hans'", js);
            Assert.Contains("'zh-Hant'", js);
            Assert.Contains("dir: 'rtl'", js);
        }

        [Fact]
        public async Task GetStatusApi_ReturnsValidJsonMetrics()
        {
            var res = await _http.GetAsync($"http://127.0.0.1:{_testPort}/api/status");

            Assert.Equal(HttpStatusCode.OK, res.StatusCode);

            var json = await res.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            Assert.Equal("ScreenTask", root.GetProperty("appName").GetString());
            Assert.Equal("2.3.0", root.GetProperty("version").GetString());
            Assert.True(root.TryGetProperty("viewers", out _));
            Assert.True(root.TryGetProperty("fps", out _));
            Assert.True(root.TryGetProperty("language", out var langProp));
            Assert.False(string.IsNullOrWhiteSpace(langProp.GetString()));
        }

        [Fact]
        public async Task GetQrCodeApi_ReturnsValidPngImage()
        {
            var res = await _http.GetAsync($"http://127.0.0.1:{_testPort}/api/qrcode");

            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            Assert.Equal("image/png", res.Content.Headers.ContentType?.MediaType);

            var bytes = await res.Content.ReadAsByteArrayAsync();
            Assert.True(bytes.Length > 8);
            Assert.Equal(0x89, bytes[0]);
            Assert.Equal((byte)'P', bytes[1]);
        }

        [Fact]
        public async Task WebSocketStream_HandshakesAndReceivesBroadcastedFrame()
        {
            using var ws = new ClientWebSocket();
            var uri = new Uri($"ws://127.0.0.1:{_testPort}/stream/ws");

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await ws.ConnectAsync(uri, cts.Token);
            Assert.Equal(WebSocketState.Open, ws.State);

            // Wait until the server registers the connected client
            var waitStart = Environment.TickCount64;
            while (_broadcaster.ConnectedClientsCount == 0 && Environment.TickCount64 - waitStart < 2000)
            {
                await Task.Delay(10);
            }

            // Broadcast a dummy test bitmap
            using var bmp = new Bitmap(64, 64);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Red);
            }
            await _broadcaster.BroadcastBitmapAsync(bmp);

            // Receive packet over WebSocket
            var buffer = new byte[64 * 1024];
            var receiveResult = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);

            Assert.True(receiveResult.Count > 1);
            Assert.Equal(WebSocketMessageType.Binary, receiveResult.MessageType);

            // Byte 0 must be 0x01 (Video frame packet type)
            Assert.Equal(0x01, buffer[0]);

            // Following bytes should be a valid JPEG (0xFF, 0xD8)
            Assert.Equal(0xFF, buffer[1]);
            Assert.Equal(0xD8, buffer[2]);

            // Close gracefully
            await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", CancellationToken.None);
        }

        [Fact]
        public async Task PinAuthentication_RejectsInvalidAndAcceptsValidPin()
        {
            _server.RequirePin = true;
            _server.PinCode = "4321";

            // Test incorrect PIN
            var badContent = new StringContent("{\"pin\":\"9999\"}", Encoding.UTF8, "application/json");
            var badRes = await _http.PostAsync($"http://127.0.0.1:{_testPort}/api/auth", badContent);
            var badJson = await badRes.Content.ReadAsStringAsync();
            using var badDoc = JsonDocument.Parse(badJson);
            Assert.False(badDoc.RootElement.GetProperty("success").GetBoolean());
            Assert.Equal("invalid_pin", badDoc.RootElement.GetProperty("errorCode").GetString());

            // Test correct PIN
            var goodContent = new StringContent("{\"pin\":\"4321\"}", Encoding.UTF8, "application/json");
            var goodRes = await _http.PostAsync($"http://127.0.0.1:{_testPort}/api/auth", goodContent);
            var goodJson = await goodRes.Content.ReadAsStringAsync();
            using var goodDoc = JsonDocument.Parse(goodJson);
            Assert.True(goodDoc.RootElement.GetProperty("success").GetBoolean());
        }

        [Fact]
        public async Task WebSocket_WithInvalidPin_ClosesWithPolicyViolation()
        {
            _server.RequirePin = true;
            _server.PinCode = "5678";

            using var ws = new ClientWebSocket();
            await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{_testPort}/stream/ws?pin=wrong"), CancellationToken.None);

            var buffer = new byte[256];
            var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

            // Expect server to close socket with PolicyViolation (1008)
            Assert.Equal(WebSocketMessageType.Close, result.MessageType);
            Assert.Equal(WebSocketCloseStatus.PolicyViolation, ws.CloseStatus);
        }

        [Fact]
        public async Task WebSocket_WithValidPin_ConnectsSuccessfully()
        {
            _server.RequirePin = true;
            _server.PinCode = "5678";

            using var ws = new ClientWebSocket();
            await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{_testPort}/stream/ws?pin=5678"), CancellationToken.None);

            Assert.Equal(WebSocketState.Open, ws.State);

            await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", CancellationToken.None);
        }

        [Fact]
        public async Task UpdateSecurity_DynamicallyKicksConnectedClientsWhenPinEnabled()
        {
            _server.RequirePin = false;

            using var ws = new ClientWebSocket();
            await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{_testPort}/stream/ws"), CancellationToken.None);
            Assert.Equal(WebSocketState.Open, ws.State);

            // Wait until the server registers the connected client
            var waitStart = Environment.TickCount64;
            while (_broadcaster.ConnectedClientsCount == 0 && Environment.TickCount64 - waitStart < 2000)
            {
                await Task.Delay(10);
            }

            // Dynamically enable PIN while client is connected
            _server.UpdateSecurity(true, "9999");

            var buffer = new byte[256];
            var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

            // Client should be kicked with PolicyViolation
            Assert.Equal(WebSocketMessageType.Close, result.MessageType);
            Assert.Equal(WebSocketCloseStatus.PolicyViolation, ws.CloseStatus);
        }

        [Fact]
        public async Task AudioWebSocketStream_HandshakesAndReceivesFormatAndPcm()
        {
            _server.RequirePin = false;
            await _broadcaster.BroadcastAudioFormatAsync(48000, 2, 16);

            using var ws = new ClientWebSocket();
            var uri = new Uri($"ws://127.0.0.1:{_testPort}/stream/audio");

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await ws.ConnectAsync(uri, cts.Token);
            Assert.Equal(WebSocketState.Open, ws.State);

            // AddAudioClient immediately sends the cached audio format packet (0x03)
            var formatBuffer = new byte[256];
            var formatResult = await ws.ReceiveAsync(new ArraySegment<byte>(formatBuffer), cts.Token);

            Assert.Equal(WebSocketMessageType.Binary, formatResult.MessageType);
            Assert.Equal(9, formatResult.Count);
            Assert.Equal(0x03, formatBuffer[0]); // Audio format packet
            Assert.Equal(48000, BitConverter.ToInt32(formatBuffer, 1));
            Assert.Equal(2, BitConverter.ToInt16(formatBuffer, 5));
            Assert.Equal(16, BitConverter.ToInt16(formatBuffer, 7));

            // Now broadcast a PCM audio chunk
            var dummyPcm = new byte[] { 0x01, 0x02, 0x03, 0x04 };
            await _broadcaster.BroadcastAudioChunkAsync(dummyPcm);

            var pcmBuffer = new byte[256];
            var pcmResult = await ws.ReceiveAsync(new ArraySegment<byte>(pcmBuffer), cts.Token);

            Assert.Equal(WebSocketMessageType.Binary, pcmResult.MessageType);
            Assert.Equal(1 + dummyPcm.Length, pcmResult.Count);
            Assert.Equal(0x02, pcmBuffer[0]); // Audio chunk packet
            Assert.Equal(0x01, pcmBuffer[1]);
            Assert.Equal(0x02, pcmBuffer[2]);
            Assert.Equal(0x03, pcmBuffer[3]);
            Assert.Equal(0x04, pcmBuffer[4]);

            await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", CancellationToken.None);
        }

        [Fact]
        public async Task PinProtectedSession_HidesPictureAndDetailsUntilAuthorized()
        {
            using (var frame = new Bitmap(16, 16)) await _broadcaster.BroadcastBitmapAsync(frame);
            _server.RequirePin = true;
            _server.PinCode = "7777";
            string root = $"http://127.0.0.1:{_testPort}";

            Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync($"{root}/ScreenTask.jpg")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync($"{root}/ScreenTask.jpg?pin=1111")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync($"{root}/ScreenTask.jpg?pin=7777")).StatusCode);

            using var hidden = JsonDocument.Parse(await _http.GetStringAsync($"{root}/api/status"));
            Assert.True(hidden.RootElement.GetProperty("requirePin").GetBoolean());
            Assert.False(hidden.RootElement.GetProperty("authorized").GetBoolean());
            foreach (string name in new[] { "sourceName", "viewers", "audioEnabled", "frozen" })
                Assert.False(hidden.RootElement.TryGetProperty(name, out _), name);

            using var request = new HttpRequestMessage(HttpMethod.Get, $"{root}/api/status");
            request.Headers.Add("X-ScreenTask-Pin", "7777");
            using var shown = JsonDocument.Parse(await (await _http.SendAsync(request)).Content.ReadAsStringAsync());
            Assert.True(shown.RootElement.TryGetProperty("sourceName", out _));
        }

        [Fact]
        public async Task ViewerMuteAndDisconnect_ReachBothSockets()
        {
            _server.RequirePin = false;
            string id = Guid.NewGuid().ToString("N");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            using var video = new ClientWebSocket();
            using var audio = new ClientWebSocket();
            await video.ConnectAsync(new Uri($"ws://127.0.0.1:{_testPort}/stream/ws?session={id}"), timeout.Token);
            await audio.ConnectAsync(new Uri($"ws://127.0.0.1:{_testPort}/stream/audio?session={id}"), timeout.Token);
            while (_broadcaster.ConnectedClientsCount == 0) await Task.Delay(10, timeout.Token);
            // The format reply proves that the audio connection is registered.
            var buffer = new byte[256];
            var format = audio.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
            while (!format.IsCompleted)
            {
                await _broadcaster.BroadcastAudioFormatAsync(48000, 2, 16);
                await Task.Delay(10, timeout.Token);
            }

            _broadcaster.SetClientAudioMuted(id, true);
            await _broadcaster.BroadcastAudioChunkAsync([1, 1]);
            _broadcaster.SetClientAudioMuted(id, false);
            await _broadcaster.BroadcastAudioChunkAsync([2, 2]);
            WebSocketReceiveResult next;
            do next = await audio.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
            while (buffer[0] == 0x03);
            Assert.Equal(0x02, buffer[0]);
            Assert.Equal(2, buffer[1]);

            var kick = _broadcaster.KickClientAsync(id);
            foreach (var socket in new[] { video, audio })
            {
                do next = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
                while (next.MessageType != WebSocketMessageType.Close);
                Assert.Equal("Kicked by host", next.CloseStatusDescription);
            }
            await kick;
            Assert.Empty(_broadcaster.ConnectedSessions);
        }

        [Fact]
        public async Task AudioWebSocket_WithInvalidPin_ClosesWithPolicyViolation()
        {
            _server.RequirePin = true;
            _server.PinCode = "7777";

            using var ws = new ClientWebSocket();
            await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{_testPort}/stream/audio?pin=wrong"), CancellationToken.None);

            var buffer = new byte[256];
            var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

            Assert.Equal(WebSocketMessageType.Close, result.MessageType);
            Assert.Equal(WebSocketCloseStatus.PolicyViolation, ws.CloseStatus);
        }

        [Fact]
        public async Task AudioWebSocket_WithValidPin_ConnectsSuccessfully()
        {
            _server.RequirePin = true;
            _server.PinCode = "7777";

            using var ws = new ClientWebSocket();
            await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{_testPort}/stream/audio?pin=7777"), CancellationToken.None);

            Assert.Equal(WebSocketState.Open, ws.State);

            await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", CancellationToken.None);
        }

        [Fact]
        public async Task StaticAssets_FaviconSvgAndEmbeddedResources_ArePresent()
        {
            var response = await _http.GetAsync($"http://127.0.0.1:{_testPort}/favicon.svg");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("image/svg+xml", response.Content.Headers.ContentType?.ToString() ?? "");

            // Verify WebServer assets are also embedded in the assembly for single-file portability
            var assembly = typeof(EmbeddedWebServer).Assembly;
            var resources = assembly.GetManifestResourceNames();
            Assert.Contains(resources, r => r.EndsWith(".WebServer.index.html", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(resources, r => r.EndsWith(".WebServer.viewer-i18n.js", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(resources, r => r.EndsWith(".WebServer.viewer.js", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(resources, r => r.EndsWith(".WebServer.viewer.css", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void ResolveListenAddresses_ReturnsExpectedEndpointsForSelectedLoopbackAndAllAdapters()
        {
            var specific = EmbeddedWebServer.ResolveListenAddresses("192.168.1.50");
            Assert.Equal(2, specific.Count);
            Assert.Equal(IPAddress.Parse("192.168.1.50"), specific[0]);
            Assert.Equal(IPAddress.Loopback, specific[1]);

            var loopback = EmbeddedWebServer.ResolveListenAddresses("127.0.0.1");
            Assert.Equal(new[] { IPAddress.Loopback }, loopback);

            var allAdapters = EmbeddedWebServer.ResolveListenAddresses(NetworkHelper.AllAdaptersIp);
            Assert.Equal(new[] { IPAddress.Any }, allAdapters);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not-an-ip")]
        [InlineData("::1")]
        [InlineData("fe80::1")]
        public async Task StartAsync_InvalidOrIpv6Address_ThrowsArgumentExceptionAndLeavesStopped(string invalidIp)
        {
            using var broadcaster = new StreamBroadcaster(75);
            using var engine = new ScreenCaptureEngine(broadcaster);
            await using var server = new EmbeddedWebServer(broadcaster, engine);

            await Assert.ThrowsAsync<ArgumentException>(() => server.StartAsync(invalidIp, 0));
            Assert.False(server.IsRunning);
            Assert.Empty(server.BoundAddresses);
        }

        [Fact]
        public async Task StartAsync_LoopbackOnlyMode_BindsLoopbackAndRejectsOtherAdapters()
        {
            using var broadcaster = new StreamBroadcaster(75);
            using var engine = new ScreenCaptureEngine(broadcaster);
            await using var server = new EmbeddedWebServer(broadcaster, engine);

            await server.StartAsync("127.0.0.1", 0);

            Assert.True(server.IsRunning);
            Assert.False(server.IsListeningOnAllAdapters);
            Assert.Equal("127.0.0.1", server.BindIp);
            Assert.Equal("127.0.0.1", server.HostIp);
            Assert.True(server.Port > 0);
            Assert.Single(server.BoundAddresses);
            Assert.Equal($"http://127.0.0.1:{server.Port}", server.BoundAddresses[0]);

            var okResponse = await _http.GetAsync($"http://127.0.0.1:{server.Port}/api/status");
            Assert.Equal(HttpStatusCode.OK, okResponse.StatusCode);

            var otherLanIp = NetworkHelper.GetAvailableAdapters()
                .FirstOrDefault(a => a.IpAddress != "127.0.0.1" && a.IpAddress != NetworkHelper.AllAdaptersIp)?.IpAddress;
            if (otherLanIp != null)
            {
                using var shortTimeoutClient = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
                await Assert.ThrowsAnyAsync<Exception>(() =>
                    shortTimeoutClient.GetAsync($"http://{otherLanIp}:{server.Port}/api/status"));
            }
        }

        [Fact]
        public async Task StartAsync_SelectedLanAdapter_BindsChosenIpAndLoopbackNotAny()
        {
            var lanAdapter = NetworkHelper.GetAvailableAdapters()
                .FirstOrDefault(a => a.IpAddress != "127.0.0.1" && a.IpAddress != NetworkHelper.AllAdaptersIp);
            if (lanAdapter == null)
            {
                return;
            }

            using var broadcaster = new StreamBroadcaster(75);
            using var engine = new ScreenCaptureEngine(broadcaster);
            await using var server = new EmbeddedWebServer(broadcaster, engine);

            await server.StartAsync(lanAdapter.IpAddress, 0);

            Assert.True(server.IsRunning);
            Assert.False(server.IsListeningOnAllAdapters);
            Assert.Equal(lanAdapter.IpAddress, server.BindIp);
            Assert.Equal(lanAdapter.IpAddress, server.HostIp);
            Assert.True(server.Port > 0);
            Assert.Equal(2, server.BoundAddresses.Count);
            Assert.Contains($"http://{lanAdapter.IpAddress}:{server.Port}", server.BoundAddresses);
            Assert.Contains($"http://127.0.0.1:{server.Port}", server.BoundAddresses);
            Assert.DoesNotContain(server.BoundAddresses, addr => addr.Contains("0.0.0.0", StringComparison.Ordinal));

            var lanRes = await _http.GetAsync($"http://{lanAdapter.IpAddress}:{server.Port}/api/status");
            var loopbackRes = await _http.GetAsync($"http://127.0.0.1:{server.Port}/api/status");
            Assert.Equal(HttpStatusCode.OK, lanRes.StatusCode);
            Assert.Equal(HttpStatusCode.OK, loopbackRes.StatusCode);
        }

        [Fact]
        public async Task StartAsync_AllAdaptersMode_BindsAnyAndUsesReachableDisplayHostIp()
        {
            using var broadcaster = new StreamBroadcaster(75);
            using var engine = new ScreenCaptureEngine(broadcaster);
            await using var server = new EmbeddedWebServer(broadcaster, engine);

            await server.StartAsync(NetworkHelper.AllAdaptersIp, 0, "192.168.1.50");

            Assert.True(server.IsRunning);
            Assert.True(server.IsListeningOnAllAdapters);
            Assert.Equal(NetworkHelper.AllAdaptersIp, server.BindIp);
            Assert.Equal("192.168.1.50", server.HostIp);
            Assert.Equal($"http://192.168.1.50:{server.Port}", server.ServerUrl);
            Assert.Single(server.BoundAddresses);
            Assert.Contains("0.0.0.0", server.BoundAddresses[0]);

            var loopbackRes = await _http.GetAsync($"http://127.0.0.1:{server.Port}/api/status");
            Assert.Equal(HttpStatusCode.OK, loopbackRes.StatusCode);

            var otherLanIp = NetworkHelper.GetAvailableAdapters()
                .FirstOrDefault(a => a.IpAddress != "127.0.0.1" && a.IpAddress != NetworkHelper.AllAdaptersIp)?.IpAddress;
            if (otherLanIp != null)
            {
                var lanRes = await _http.GetAsync($"http://{otherLanIp}:{server.Port}/api/status");
                Assert.Equal(HttpStatusCode.OK, lanRes.StatusCode);
            }
        }

        [Fact]
        public async Task StartAsync_PortAlreadyInUse_CleansUpAndAllowsSubsequentStart()
        {
            using var blocker = new TcpListener(IPAddress.Loopback, 0);
            blocker.Start();
            int occupiedPort = ((IPEndPoint)blocker.LocalEndpoint).Port;

            using var broadcaster = new StreamBroadcaster(75);
            using var engine = new ScreenCaptureEngine(broadcaster);
            await using var server = new EmbeddedWebServer(broadcaster, engine);

            await Assert.ThrowsAnyAsync<IOException>(() => server.StartAsync("127.0.0.1", occupiedPort));
            Assert.False(server.IsRunning);
            Assert.Empty(server.BoundAddresses);

            await server.StartAsync("127.0.0.1", 0);
            Assert.True(server.IsRunning);
            Assert.Single(server.BoundAddresses);
        }
    }
}
