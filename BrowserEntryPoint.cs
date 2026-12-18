using Engine.Core.Assets;
using Engine.Graphics.Resources;
using Engine.Hosting.Browser;
using Engine.Runtime;
using GameProject.Browser.Networking;
using GameProject.Game.Match;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;


namespace GameProject.Browser;

[SupportedOSPlatform("browser")]
public static partial class BrowserEntryPoint
{
    private static BrowserGameHostSession? _session;
    private static bool _starting;
    private static TextureData? _arenaTextureData;
    private static TextureData? _players34TextureData;
    private static BomberManBrowserNetworkClient? _networkClient;

    [JSExport]
    public static void RegisterArenaTexture(
        int width,
        int height,
        string base64Rgba)
    {
        _arenaTextureData = CreateTextureData(
            width,
            height,
            base64Rgba,
            "Arena");
    }

    [JSExport]
    public static string GetLobbyStateJson()
    {
        var client = _networkClient;
        var snapshot = client?.LatestLobbySnapshot;

        return JsonSerializer.Serialize(new
        {
            connectionStatus = client?.ConnectionStatus ?? "Stopped",
            connectionFailureReason = client?.ConnectionFailureReason,
            isConnected = client?.IsConnected ?? false,
            localPlayerId = client?.PlayerId ?? 0,

            lobby = snapshot is null
                ? null
                : new
                {
                    sequence = snapshot.Sequence,
                    maxPlayers = snapshot.MaxPlayers,
                    isMatchLocked = snapshot.IsMatchLocked,
                    reconnectToken = client?.ReconnectToken,

                    shouldClearReconnectToken =
                    client?.ShouldClearReconnectToken ?? false,
                    players = snapshot.Players
                        .ToArray()
                        .Select(player => new
                        {
                            playerId = player.PlayerId,
                            isConnected = player.IsConnected
                        })
                        .ToArray()
                }
        });
    }

    [JSExport]
    public static string GetMatchHudStateJson()
    {
        var client = _networkClient;
        var snapshot = client?.LatestSnapshot;
        var playerId = client?.PlayerId;

        if (snapshot is null ||
            snapshot.Phase != MatchPhase.Running ||
            !playerId.HasValue)
        {
            return JsonSerializer.Serialize(new
            {
                isMatchRunning = false,
                player = (object?)null
            });
        }

        object? playerState = null;

        foreach (var player in snapshot.Players.Span)
        {
            if (player.PlayerId != playerId.Value)
                continue;

            playerState = new
            {
                playerNumber = player.PlayerSlot + 1,

                extraBombs = Math.Max(
                    0,
                    player.MaxActiveBombs - 1),

                extraBlastRadius = Math.Max(
                    0,
                    player.BlastRadius - 1),

                canThrowBomb = player.CanThrowBomb
            };

            break;
        }

        return JsonSerializer.Serialize(new
        {
            isMatchRunning = true,
            player = playerState
        });
    }

    [JSExport]
    public static void RegisterPlayers34Texture(
    int width,
    int height,
    string base64Rgba)
    {
        _players34TextureData = CreateTextureData(
            width,
            height,
            base64Rgba,
            "Players 3-4");
    }

    private static TextureData CreateTextureData(
    int width,
    int height,
    string base64Rgba,
    string textureName)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                $"{textureName} texture dimensions must be positive.");
        }

        if (string.IsNullOrWhiteSpace(base64Rgba))
        {
            throw new ArgumentException(
                $"{textureName} texture data is empty.",
                nameof(base64Rgba));
        }

        var pixels = Convert.FromBase64String(base64Rgba);

        long expectedLength = (long)width * height * 4;

        if (pixels.LongLength != expectedLength)
        {
            throw new InvalidDataException(
                $"Invalid {textureName} RGBA data size. " +
                $"Expected {expectedLength} bytes, " +
                $"received {pixels.Length} bytes.");
        }

        var description = new TextureDescription(
            width,
            height,
            TextureFormat.Rgba8)
        {
            ColorSpace = TextureColorSpace.Srgb,
            Sampler = TextureSamplerDescription.Default
        };

        Console.WriteLine(
            $"{textureName} texture received: " +
            $"{pixels.Length} RGBA bytes ({width}x{height}).");

        return new TextureData(description, pixels);
    }

    [JSExport]
    public static async Task StartAsync(
    string networkUrl,
    string reconnectToken)
    {
        if (_starting)
        {
            throw new InvalidOperationException(
                "Browser game startup is already in progress.");
        }

        if (_session is { IsShutdown: false })
        {
            throw new InvalidOperationException(
                "Browser game is already running.");
        }

        var arenaTextureData = _arenaTextureData;

        if (arenaTextureData is null)
        {
            throw new InvalidOperationException(
                "Arena texture has not been loaded.");
        }
        var players34TextureData = _players34TextureData;

        if (players34TextureData is null)
        {
            throw new InvalidOperationException(
                "Players 3-4 texture has not been loaded.");
        }
        _session = null;
        _starting = true;

        try
        {
            var networkClient = new BomberManBrowserNetworkClient(
                new Uri(networkUrl, UriKind.Absolute),
                reconnectToken);

            _networkClient = networkClient;

            try
            {
                _session = await BrowserGameHost.StartAsync(
                    runtime => new BrowserGame(
                        runtime,
                        arenaTextureData,
                        players34TextureData,
                        networkClient),
                    new BrowserGraphicsOptions
                    {
                        CanvasElementId = "game-canvas",
                        WebGLModuleUrl =
                            "/_content/Engine.Graphics.WebGL/webgl.js"
                    });
            }
            catch
            {
                networkClient.Dispose();
                _networkClient = null;
                throw;
            }
        }
        finally
        {
            _starting = false;
        }
    }

    [JSExport]
    public static bool IsNetworkConnected()
    {
        return _networkClient?.IsConnected == true;
    }

    [JSExport]
    public static int GetAssignedPlayerId()
    {
        return _networkClient?.PlayerId ?? 0;
    }

    [JSExport]
    public static void RequestMatchStart()
    {
        if (_networkClient?.RequestStartMatch() != true)
        {
            throw new InvalidOperationException(
                "Cannot request match start: network client is not connected.");
        }
    }

    [JSExport]
    public static bool Frame(double deltaSeconds)
    {
        var session = _session;

        if (session is null || session.IsShutdown)
        {
            return false;
        }
        _networkClient?.Update();
        return session.Frame(deltaSeconds);
    }

    [JSExport]
    public static void Stop()
    {
        var session = _session;
        _session = null;

        session?.Shutdown();

        _networkClient?.Dispose();
        _networkClient = null;
    }
}
