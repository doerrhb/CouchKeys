using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CouchKeys.Host;

/// <summary>
/// Serves the dashboard page, the pairing API and the /ws control channel on an in-process Kestrel server.
/// Only local addresses reach it, and only paired iPads may control keys. If a connection goes silent for
/// longer than the watchdog timeout, its keys are released.
/// </summary>
internal sealed class DashboardServer
{
    private const int MaxMessageBytes = 4096;
    private const int MaxPairBodyBytes = 1024;

    /// <summary>WebSocket close code (4000-4999 are app-defined): the device is not paired.</summary>
    private const int CloseNotPaired = 4401;

    private static readonly TimeSpan WatchdogTimeout = TimeSpan.FromSeconds(10);

    private readonly KeyboardOutput _keys;
    private readonly PairingService _pairing;
    private readonly int _port;
    private WebApplication? _app;
    private readonly ConcurrentDictionary<ControlSession, Client> _clients = new();

    public DashboardServer(KeyboardOutput keys, PairingService pairing, int port)
    {
        _keys = keys;
        _pairing = pairing;
        _port = port;
    }

    /// <summary>Raised on a thread-pool thread whenever a dashboard connects, disconnects or renames itself.</summary>
    public event EventHandler? ConnectionsChanged;

    /// <summary>Names of the connected dashboards, in no particular order.</summary>
    public string[] ConnectedNames => _clients.Values
        .Select(c => c.Session.DeviceName)
        .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
        .ToArray();

    public void Start()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory,
            WebRootPath = "wwwroot",
        });
        builder.WebHost.UseUrls($"http://0.0.0.0:{_port}");
        builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(2));

        var app = builder.Build();

        // Every request is checked first: it must come from a local address, be addressed to this PC
        // by its own name or LAN address, and carry a matching Origin if the browser sent one.
        app.Use(async (context, next) =>
        {
            var origin = context.Request.Headers.Origin.ToString();
            var allowed = LocalNetwork.IsLocalAddress(context.Connection.RemoteIpAddress)
                && LocalNetwork.IsOwnAddress(context.Request.Host.Value, _port)
                && (origin.Length == 0 || LocalNetwork.IsOwnAddress(origin, _port));

            if (!allowed)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            await next();
        });

        app.UseWebSockets();
        app.UseDefaultFiles();
        app.UseStaticFiles();

        app.MapGet("/api/session", (HttpContext context) => Session(context));
        app.MapPost("/api/pair", async (HttpContext context) => await PairAsync(context));
        app.MapGet("/api/games", (HttpContext context) =>
            Authorize(context, out _) is null ? NotPaired() : Results.Json(GameCatalog.Scan()));
        app.MapGet("/api/games/{id}", (HttpContext context, string id) =>
            Authorize(context, out _) is null
                ? NotPaired()
                : (GameCatalog.Find(id) is { } game ? Results.Content(game.Json, "application/json") : Results.NotFound()));
        app.MapGet("/ws", (HttpContext context) => HandleSocketAsync(context));

        app.StartAsync().GetAwaiter().GetResult();
        _app = app;
    }

    public void Stop()
    {
        if (_app is null)
        {
            return;
        }

        _app.StopAsync().GetAwaiter().GetResult();
        _app.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _app = null;
    }

    /// <summary>Tells the dashboard whether this browser is paired. Also refreshes the device cookie.</summary>
    private IResult Session(HttpContext context)
    {
        var device = Authorize(context, out var token);
        if (device is null)
        {
            return NotPaired();
        }

        SetDeviceCookie(context, token!);
        return Results.Json(new { name = device.Name });
    }

    private async Task<IResult> PairAsync(HttpContext context)
    {
        PairRequest? request;
        try
        {
            request = await context.Request.ReadFromJsonAsync<PairRequest>();
        }
        catch (Exception ex) when (ex is JsonException or BadHttpRequestException or NotSupportedException)
        {
            request = null;
        }

        var code = (request?.Code ?? string.Empty).Trim();
        if (code.Length != 6 || !code.All(char.IsAsciiDigit))
        {
            return Results.Json(new { error = "Enter the 6-digit code shown on the PC." }, statusCode: StatusCodes.Status400BadRequest);
        }

        var attempt = _pairing.TryPair(code, request?.Name);
        switch (attempt.Outcome)
        {
            case PairOutcome.Paired:
                SetDeviceCookie(context, attempt.Token!);
                return Results.Json(new { token = attempt.Token, name = attempt.DeviceName });

            case PairOutcome.WrongCode:
                var tries = attempt.AttemptsLeft == 1 ? "try" : "tries";
                return Results.Json(new { error = $"Wrong code. {attempt.AttemptsLeft} {tries} left." }, statusCode: StatusCodes.Status401Unauthorized);

            case PairOutcome.Locked:
                return Results.Json(new { error = "Too many wrong codes. Make a new code on the PC." }, statusCode: StatusCodes.Status401Unauthorized);

            default:
                return Results.Json(
                    new { error = "No pairing code is showing on the PC. Choose Pair an iPad in the CouchKeys tray menu." },
                    statusCode: StatusCodes.Status401Unauthorized);
        }
    }

    /// <summary>Finds the paired device for this request: its bearer token first, then its cookie.</summary>
    private PairedDevice? Authorize(HttpContext context, out string? token)
    {
        var bearer = BearerToken(context);
        var device = _pairing.Authorize(bearer);
        if (device is not null)
        {
            token = bearer;
            return device;
        }

        token = context.Request.Cookies[PairingService.CookieName];
        return _pairing.Authorize(token);
    }

    private static string? BearerToken(HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.Ordinal) ? header["Bearer ".Length..].Trim() : null;
    }

    private static void SetDeviceCookie(HttpContext context, string token) =>
        context.Response.Cookies.Append(PairingService.CookieName, token, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = DateTimeOffset.UtcNow.AddYears(10),
            IsEssential = true,
        });

    private static IResult NotPaired() =>
        Results.Json(new { error = "This iPad is not paired with this PC." }, statusCode: StatusCodes.Status401Unauthorized);

    private async Task HandleSocketAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        var device = Authorize(context, out _);
        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        var session = new ControlSession(_keys);
        var client = new Client(session, device?.Id);
        session.NameChanged += () => ConnectionsChanged?.Invoke(this, EventArgs.Empty);
        _clients[session] = client;
        ConnectionsChanged?.Invoke(this, EventArgs.Empty);

        try
        {
            await ReceiveLoopAsync(socket, client, context.RequestAborted);

            if (socket.State == WebSocketState.CloseReceived)
            {
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or IOException)
        {
            // Expected when a dashboard drops off the network or the watchdog fires.
        }
        finally
        {
            client.Session.ReleaseAll();
            _clients.TryRemove(session, out _);
            ConnectionsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task ReceiveLoopAsync(WebSocket socket, Client client, CancellationToken abort)
    {
        var buffer = new byte[MaxMessageBytes];

        while (socket.State == WebSocketState.Open)
        {
            // Each message must arrive within the watchdog window. Heartbeats keep the link alive.
            using var watchdog = CancellationTokenSource.CreateLinkedTokenSource(abort);
            watchdog.CancelAfter(WatchdogTimeout);

            var text = await ReceiveTextAsync(socket, buffer, watchdog.Token);
            if (text is null)
            {
                return;
            }

            if (!Admit(client, text))
            {
                await socket.CloseAsync((WebSocketCloseStatus)CloseNotPaired, "This iPad is not paired with this PC.", CancellationToken.None);
                return;
            }

            var reply = client.Session.Handle(text);
            if (reply is not null)
            {
                await socket.SendAsync(Encoding.UTF8.GetBytes(reply), WebSocketMessageType.Text, true, abort);
            }
        }
    }

    /// <summary>
    /// Every message must come from a device that is still paired. A connection that was not authorized
    /// by its cookie must open with a hello that carries its token. Revoking a device ends its connection
    /// with the next message, within one heartbeat.
    /// </summary>
    private bool Admit(Client client, string text)
    {
        client.DeviceId ??= _pairing.Authorize(HelloToken(text))?.Id;
        return client.DeviceId is not null && _pairing.IsPaired(client.DeviceId);
    }

    private static string? HelloToken(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String && type.GetString() == "hello"
                && root.TryGetProperty("token", out var token) && token.ValueKind == JsonValueKind.String)
            {
                return token.GetString();
            }
        }
        catch (JsonException)
        {
            // Not JSON, so there is no token. The caller closes the connection.
        }

        return null;
    }

    /// <summary>Reads one complete text message. Returns null on close or oversize input.</summary>
    private static async Task<string?> ReceiveTextAsync(WebSocket socket, byte[] buffer, CancellationToken token)
    {
        using var message = new MemoryStream();

        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, token);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            if (message.Length + result.Count > MaxMessageBytes)
            {
                await socket.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Message too large.", CancellationToken.None);
                return null;
            }

            message.Write(buffer, 0, result.Count);

            if (result.EndOfMessage)
            {
                return Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
            }
        }
    }

    private sealed class Client
    {
        public Client(ControlSession session, string? deviceId)
        {
            Session = session;
            DeviceId = deviceId;
        }

        public ControlSession Session { get; }

        /// <summary>The paired device on this connection, or null until a valid hello arrives.</summary>
        public string? DeviceId { get; set; }
    }

    private sealed class PairRequest
    {
        public string? Code { get; set; }
        public string? Name { get; set; }
    }
}
