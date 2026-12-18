using Engine.Core.Time;
using Engine.Networking.Sessions;
using Engine.Runtime;

namespace GameProject.Server;

internal sealed class BomberManServerGame : EngineGame
{
    private readonly NetworkSession _networkSession;

    public BomberManServerGame(
        EngineRuntime runtime,
        NetworkSession networkSession)
        : base(runtime)
    {
        ArgumentNullException.ThrowIfNull(networkSession);

        _networkSession = networkSession;
    }

    protected override void OnUpdate(TimeSnapshot time)
    {
        _networkSession.Update();
    }
}