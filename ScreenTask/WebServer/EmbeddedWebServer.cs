using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ScreenTask.Core.Capture;
using ScreenTask.Core.Network;
using ScreenTask.Core.Streaming;
using ScreenTask.Localization;

namespace ScreenTask.WebServer
{
    public class EmbeddedWebServer : IAsyncDisposable
    {
        private WebApplication? _app;
        private readonly StreamBroadcaster _broadcaster;
        private readonly ScreenCaptureEngine _captureEngine;
        private CancellationTokenSource? _cts;

        public string BindIp { get; private set; } = "127.0.0.1";
        public string HostIp { get; private set; } = "127.0.0.1";
        public int Port { get; private set; } = 7070;
        public bool IsRunning { get; private set; }
        public bool IsListeningOnAllAdapters { get; private set; }
        public IReadOnlyList<string> BoundAddresses { get; private set; } = Array.Empty<string>();
        public bool RequirePin { get; set; }
        public string PinCode { get; set; } = "";

        public void UpdateSecurity(bool requirePin, string pinCode)
        {
            var oldRequirePin = RequirePin;
            var oldPin = PinCode;
            RequirePin = requirePin;
            PinCode = pinCode;

            if (requirePin && (!oldRequirePin || oldPin != pinCode))
            {
                // Disconnect existing viewers so they are prompted to enter the PIN
                _ = _broadcaster.KickAllClientsAsync(WebSocketCloseStatus.PolicyViolation, "PIN required");
            }
        }

        public string ServerUrl => $"http://{HostIp}:{Port}";

        public EmbeddedWebServer(StreamBroadcaster broadcaster, ScreenCaptureEngine captureEngine)
        {
            _broadcaster = broadcaster;
            _captureEngine = captureEngine;
        }

        internal static IReadOnlyList<IPAddress> ResolveListenAddresses(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip))
            {
                throw new ArgumentException("Bind IP address cannot be null or empty.", nameof(ip));
            }

            string trimmed = ip.Trim();
            if (!IPAddress.TryParse(trimmed, out var parsed) || parsed.AddressFamily != AddressFamily.InterNetwork)
            {
                throw new ArgumentException($"Bind IP address '{ip}' must be a valid IPv4 address.", nameof(ip));
            }

            if (parsed.Equals(IPAddress.Any))
            {
                return new[] { IPAddress.Any };
            }

            if (parsed.Equals(IPAddress.Loopback))
            {
                return new[] { IPAddress.Loopback };
            }

            return new[] { parsed, IPAddress.Loopback };
        }

        public async Task StartAsync(string ip, int port, string? displayHostIp = null)
        {
            if (port < 0 || port > 65535)
            {
                throw new ArgumentOutOfRangeException(nameof(port), "Port must be between 0 and 65535.");
            }

            var listenAddresses = ResolveListenAddresses(ip);
            var primaryBindAddress = listenAddresses[0];
            bool allAdapters = primaryBindAddress.Equals(IPAddress.Any);
            string resolvedHostIp = ResolveEffectiveDisplayHostIp(primaryBindAddress, allAdapters, displayHostIp);

            if (IsRunning) await StopAsync();

            int listenPort = port == 0 && listenAddresses.Count > 1
                ? AllocateSharedEphemeralPort()
                : port;

            string previousBindIp = BindIp;
            string previousHostIp = HostIp;
            int previousPort = Port;

            BindIp = primaryBindAddress.ToString();
            HostIp = resolvedHostIp;
            Port = listenPort;
            IsListeningOnAllAdapters = allAdapters;
            _cts = new CancellationTokenSource();

            var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions
            {
                EnvironmentName = Environments.Production
            });

            builder.WebHost.UseKestrel(options =>
            {
                foreach (var address in listenAddresses)
                {
                    options.Listen(address, listenPort);
                }
            });

            builder.Services.AddRouting();

            _app = builder.Build();

            _app.UseWebSockets(new WebSocketOptions
            {
                KeepAliveInterval = TimeSpan.FromSeconds(15)
            });

            ConfigureRoutes(_app);

            try
            {
                await _app.StartAsync(_cts.Token);

                var server = _app.Services.GetRequiredService<IServer>();
                var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses;
                BoundAddresses = addresses != null ? addresses.ToArray() : Array.Empty<string>();

                if (listenPort == 0 && BoundAddresses.Count > 0 && Uri.TryCreate(BoundAddresses[0], UriKind.Absolute, out var boundUri))
                {
                    Port = boundUri.Port;
                }

                IsRunning = true;
            }
            catch
            {
                await CleanupFailedStartAsync(previousBindIp, previousHostIp, previousPort);
                throw;
            }
        }

        private static int AllocateSharedEphemeralPort()
        {
            using var listener = new TcpListener(IPAddress.Any, 0);
            listener.Start();
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        private static string ResolveEffectiveDisplayHostIp(IPAddress primaryBindAddress, bool allAdapters, string? displayHostIp)
        {
            if (allAdapters && !string.IsNullOrWhiteSpace(displayHostIp))
            {
                string trimmedDisplay = displayHostIp.Trim();
                if (IPAddress.TryParse(trimmedDisplay, out var parsedDisplay) &&
                    parsedDisplay.AddressFamily == AddressFamily.InterNetwork &&
                    !parsedDisplay.Equals(IPAddress.Any))
                {
                    return parsedDisplay.ToString();
                }
            }

            if (allAdapters)
            {
                return NetworkHelper.ResolveDisplayHostIp(NetworkHelper.AllAdaptersIp, NetworkHelper.GetAvailableAdapters());
            }

            return primaryBindAddress.ToString();
        }

        private async Task CleanupFailedStartAsync(string previousBindIp, string previousHostIp, int previousPort)
        {
            try
            {
                _cts?.Cancel();
                if (_app != null)
                {
                    await _app.DisposeAsync();
                }
            }
            catch (Exception)
            {
                // Ignore secondary cleanup failures while propagating the original bind exception
            }
            finally
            {
                _app = null;
                _cts?.Dispose();
                _cts = null;
                BindIp = previousBindIp;
                HostIp = previousHostIp;
                Port = previousPort;
                BoundAddresses = Array.Empty<string>();
                IsListeningOnAllAdapters = false;
                IsRunning = false;
            }
        }

        public async Task StopAsync()
        {
            if (!IsRunning && _app == null) return;

            try
            {
                if (IsRunning) await _broadcaster.EndViewingAsync();
                _cts?.Cancel();
                if (_app != null)
                {
                    await _app.StopAsync(TimeSpan.FromSeconds(2));
                    await _app.DisposeAsync();
                }
            }
            catch (Exception)
            {
                // Ignore Kestrel shutdown errors when stopping the embedded server
            }
            finally
            {
                _app = null;
                _cts?.Dispose();
                _cts = null;
                BoundAddresses = Array.Empty<string>();
                IsListeningOnAllAdapters = false;
                IsRunning = false;
            }
        }

        private static readonly ConcurrentDictionary<string, byte[]?> _embeddedAssetCache = new(StringComparer.OrdinalIgnoreCase);

        private static byte[]? GetEmbeddedAssetBytes(string safeFileName)
        {
            return _embeddedAssetCache.GetOrAdd(safeFileName, static name =>
            {
                var assembly = typeof(EmbeddedWebServer).Assembly;
                string expectedSuffix = $".WebServer.{name}";
                string? resourceName = assembly.GetManifestResourceNames()
                    .FirstOrDefault(n => n.EndsWith(expectedSuffix, StringComparison.OrdinalIgnoreCase));

                if (resourceName == null) return null;

                using var stream = assembly.GetManifestResourceStream(resourceName);
                if (stream == null) return null;

                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                return ms.ToArray();
            });
        }

        private static async Task ServeFileAsync(HttpContext context, string fileName, string contentType)
        {
            string safeFileName = Path.GetFileName(fileName);
            if (!string.IsNullOrWhiteSpace(safeFileName))
            {
                var bytes = GetEmbeddedAssetBytes(safeFileName);
                if (bytes != null)
                {
                    context.Response.ContentType = contentType;
                    context.Response.ContentLength = bytes.Length;
                    context.Response.Headers.CacheControl = "no-cache";
                    await context.Response.Body.WriteAsync(bytes);
                    return;
                }
            }

            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsync($"File {safeFileName} not found");
        }

        // Browsers send the PIN in a header. Other clients can use the query string.
        private bool IsAuthorized(HttpContext context) => !RequirePin || string.IsNullOrEmpty(PinCode) ||
            context.Request.Headers["X-ScreenTask-Pin"] == PinCode || context.Request.Query["pin"] == PinCode;

        // The viewer sends one random id on both sockets, so mute and disconnect reach its audio too.
        private static string? GetViewerId(HttpContext context)
        {
            string id = context.Request.Query["session"].ToString();
            return id.Length == 32 && id.All(char.IsAsciiHexDigitLower) ? id : null;
        }

        private void ConfigureRoutes(WebApplication app)
        {
            // WebSocket stream endpoint (video frames)
            app.Map("/stream/ws", async (HttpContext context) =>
            {
                if (!context.WebSockets.IsWebSocketRequest)
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }

                using var webSocket = await context.WebSockets.AcceptWebSocketAsync();

                if (RequirePin && !string.IsNullOrEmpty(PinCode))
                {
                    var queryPin = context.Request.Query["pin"].ToString();
                    if (queryPin != PinCode)
                    {
                        await webSocket.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Invalid or missing PIN", CancellationToken.None);
                        return;
                    }
                }

                var clientId = GetViewerId(context);
                if (clientId == null || _broadcaster.ConnectedSessions.Any(session => session.Id == clientId))
                    clientId = Guid.NewGuid().ToString("N");
                var remoteIp = context.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
                if (remoteIp == "::1" || remoteIp == "0.0.0.1") remoteIp = "127.0.0.1";
                var userAgent = context.Request.Headers.UserAgent.ToString();

                _broadcaster.AddVideoClient(clientId, webSocket, remoteIp, userAgent);

                var buffer = new byte[2048];
                try
                {
                    while (webSocket.State == WebSocketState.Open && !_cts!.Token.IsCancellationRequested)
                    {
                        var result = await webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), _cts.Token);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
                            break;
                        }
                        else if (result.MessageType == WebSocketMessageType.Text && result.Count > 0)
                        {
                            var jsonStr = Encoding.UTF8.GetString(buffer, 0, result.Count);
                            try
                            {
                                using var doc = JsonDocument.Parse(jsonStr);
                                var root = doc.RootElement;
                                if (root.TryGetProperty("type", out var typeProp))
                                {
                                    var type = typeProp.GetString();
                                    if (type == "ping" && root.TryGetProperty("t", out var tProp))
                                    {
                                        await _broadcaster.SendPongAsync(clientId, tProp.GetDouble());
                                    }
                                    else if (type == "telemetry")
                                    {
                                        double rtt = root.TryGetProperty("rtt", out var rProp) ? rProp.GetDouble() : 0.0;
                                        string viewMode = root.TryGetProperty("mode", out var mProp) ? (mProp.GetString() ?? "") : "";
                                        _broadcaster.UpdateTelemetry(clientId, rtt, viewMode);
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
                finally
                {
                    _broadcaster.RemoveVideoClient(clientId);
                }
            });

            // Dedicated audio WebSocket endpoint
            app.Map("/stream/audio", async (HttpContext context) =>
            {
                if (!context.WebSockets.IsWebSocketRequest)
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }

                using var webSocket = await context.WebSockets.AcceptWebSocketAsync();

                if (RequirePin && !string.IsNullOrEmpty(PinCode))
                {
                    var queryPin = context.Request.Query["pin"].ToString();
                    if (queryPin != PinCode)
                    {
                        await webSocket.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Invalid or missing PIN", CancellationToken.None);
                        return;
                    }
                }

                var clientId = GetViewerId(context) ?? Guid.NewGuid().ToString("N");
                _broadcaster.AddAudioClient(clientId, webSocket);

                var buffer = new byte[1024];
                try
                {
                    while (webSocket.State == WebSocketState.Open && !_cts!.Token.IsCancellationRequested)
                    {
                        var result = await webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), _cts.Token);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
                            break;
                        }
                    }
                }
                catch { }
                finally
                {
                    _broadcaster.RemoveAudioClient(clientId, webSocket);
                }
            });

            // Backward compatible snapshot endpoint
            app.MapGet("/ScreenTask.jpg", async (HttpContext context) =>
            {
                if (!IsAuthorized(context))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }
                context.Response.ContentType = "image/jpeg";
                context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
                context.Response.Headers.Pragma = "no-cache";
                context.Response.Headers.Expires = "0";

                var snapshot = _broadcaster.GetLatestSnapshot();
                if (snapshot.Length > 0)
                {
                    context.Response.ContentLength = snapshot.Length;
                    await context.Response.Body.WriteAsync(snapshot);
                }
                else
                {
                    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                }
            });

            // API: Server status
            app.MapGet("/api/status", (HttpContext context) =>
            {
                // A window title can be private. Do not show session details before the PIN is accepted.
                if (!IsAuthorized(context))
                {
                    return Results.Json(new
                    {
                        appName = "ScreenTask",
                        version = Constants.AppVersion,
                        requirePin = true,
                        authorized = false,
                        language = LocalizationService.CurrentLanguageCode
                    });
                }
                var stats = new
                {
                    appName = "ScreenTask",
                    version = Constants.AppVersion,
                    viewers = _broadcaster.ConnectedClientsCount,
                    fps = _broadcaster.CurrentFps,
                    frozen = _captureEngine.IsFrozen,
                    bytesTransferred = _broadcaster.TotalBytesTransferred,
                    audioEnabled = _captureEngine.AudioEnabled,
                    sourceName = _captureEngine.CurrentSource.DisplayName,
                    requirePin = RequirePin,
                    authorized = true,
                    language = LocalizationService.CurrentLanguageCode
                };
                return Results.Json(stats);
            });

            // API: QR Code image
            app.MapGet("/api/qrcode", (HttpContext context) =>
            {
                var bytes = QrCodeHelper.GenerateQrCodePngBytes(ServerUrl);
                return Results.File(bytes, "image/png");
            });

            // API: PIN verification
            app.MapPost("/api/auth", async (HttpContext context) =>
            {
                if (!RequirePin || string.IsNullOrEmpty(PinCode))
                {
                    return Results.Json(new { success = true });
                }

                using var reader = new StreamReader(context.Request.Body);
                var body = await reader.ReadToEndAsync();
                try
                {
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.TryGetProperty("pin", out var pinProp) && pinProp.GetString() == PinCode)
                    {
                        return Results.Json(new { success = true });
                    }
                }
                catch { }

                return Results.Json(new { success = false, errorCode = "invalid_pin", message = "Invalid PIN code." });
            });

            // Explicit static routes for CSS and JS
            app.MapGet("/viewer.css", (HttpContext ctx) => ServeFileAsync(ctx, "viewer.css", "text/css; charset=utf-8"));
            app.MapGet("/viewer-i18n.js", (HttpContext ctx) => ServeFileAsync(ctx, "viewer-i18n.js", "application/javascript; charset=utf-8"));
            app.MapGet("/viewer.js", (HttpContext ctx) => ServeFileAsync(ctx, "viewer.js", "application/javascript; charset=utf-8"));
            app.MapGet("/buymeacoffee.png", (HttpContext ctx) => ServeFileAsync(ctx, "buymeacoffee.png", "image/png"));
            app.MapGet("/favicon.svg", (HttpContext ctx) => ServeFileAsync(ctx, "favicon.svg", "image/svg+xml"));

            // Home / Index
            app.MapGet("/", (HttpContext ctx) => ServeFileAsync(ctx, "index.html", "text/html; charset=utf-8"));
            app.MapGet("/index.html", (HttpContext ctx) => ServeFileAsync(ctx, "index.html", "text/html; charset=utf-8"));

            // Catch-all route handler for any other file request
            app.MapGet("/{**slug}", async (HttpContext context, string? slug) =>
            {
                var fileName = string.IsNullOrWhiteSpace(slug) ? "index.html" : slug.TrimStart('/');
                var ext = Path.GetExtension(fileName).ToLowerInvariant();
                var contentType = ext switch
                {
                    ".html" or ".htm" => "text/html; charset=utf-8",
                    ".css" => "text/css; charset=utf-8",
                    ".js" => "application/javascript; charset=utf-8",
                    ".png" => "image/png",
                    ".jpg" or ".jpeg" => "image/jpeg",
                    ".svg" => "image/svg+xml",
                    ".ico" => "image/x-icon",
                    ".json" => "application/json",
                    _ => "application/octet-stream"
                };

                await ServeFileAsync(context, fileName, contentType);
            });
        }

        public async ValueTask DisposeAsync()
        {
            await StopAsync();
        }
    }
}
