using Engine.Core.Assets;
using Engine.Graphics.Resources;
using Engine.Hosting.Browser;
using Engine.Runtime;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace GameProject.Browser;

[SupportedOSPlatform("browser")]
public static partial class BrowserEntryPoint
{
    private static BrowserGameHostSession? _session;
    private static bool _starting;
    private static TextureData? _arenaTextureData;

    [JSExport]
    public static void RegisterArenaTexture(
        int width,
        int height,
        string base64Rgba)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                "Arena texture dimensions must be positive.");
        }

        if (string.IsNullOrWhiteSpace(base64Rgba))
        {
            throw new ArgumentException(
                "Arena texture data is empty.",
                nameof(base64Rgba));
        }

        var pixels = Convert.FromBase64String(base64Rgba);

        long expectedLength = (long)width * height * 4;

        if (pixels.LongLength != expectedLength)
        {
            throw new InvalidDataException(
                $"Invalid RGBA data size. Expected {expectedLength} bytes, " +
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

        _arenaTextureData = new TextureData(
            description,
            pixels);

        Console.WriteLine(
            $"Arena texture received: {pixels.Length} RGBA bytes ({width}x{height}).");
    }

    [JSExport]
    public static async Task StartAsync()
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

        _session = null;
        _starting = true;

        try
        {
            _session = await BrowserGameHost.StartAsync(
                runtime => new BrowserGame(
                runtime,
                arenaTextureData),
                new BrowserGraphicsOptions
                {
                    CanvasElementId = "game-canvas",
                    WebGLModuleUrl =
                        "/_content/Engine.Graphics.WebGL/webgl.js"
                });
        }
        finally
        {
            _starting = false;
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

        return session.Frame(deltaSeconds);
    }

    [JSExport]
    public static void Stop()
    {
        var session = _session;
        _session = null;

        session?.Shutdown();
    }
}
