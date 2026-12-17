using Engine.Runtime;

namespace GameProject;

internal sealed class BrowserGame : EngineGame
{
    public BrowserGame(EngineRuntime runtime)
        : base(runtime)
    {
    }

    protected override void OnInitialize()
    {
        Console.WriteLine(
            "VibeEngine2 Browser game initialized.");
    }

    protected override void OnShutdown()
    {
        Console.WriteLine(
            "VibeEngine2 Browser game stopped.");
    }
}
