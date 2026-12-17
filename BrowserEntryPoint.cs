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

        _session = null;
        _starting = true;

        try
        {
            _session = await BrowserGameHost.StartAsync(
                runtime => new BrowserGame(runtime),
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
