using Engine.Core.Systems;
using Engine.Core.Time;
using Engine.ECS;
using Engine.Networking.Sessions;
using Engine.Runtime;
using Engine.Simulations;
using GameProject.Game.Explosions;
using GameProject.Game.Match;
using GameProject.Game.Runtime;
using GameProject.Game.Session;
using GameProject.Server.Lobby;
using GameProject.Server.Protocol;

namespace GameProject.Server;

internal sealed class BomberManServerGame : EngineGame
{
    private readonly NetworkSession _networkSession;
    private readonly int[] _playerIds;
    private readonly ServerLobby _lobby;

    private BomberManSimulationSetup? _simulationSetup;
    private GameInputPacketHandler? _inputHandler;

    public BomberManServerGame(
        EngineRuntime runtime,
        NetworkSession networkSession,
        IReadOnlyList<int> playerIds,
        ServerLobby lobby)
        : base(runtime)
    {
        ArgumentNullException.ThrowIfNull(networkSession);
        ArgumentNullException.ThrowIfNull(playerIds);
        ArgumentNullException.ThrowIfNull(lobby);

        if (playerIds.Count is < 2 or > 4)
            throw new ArgumentException(
                "A match requires two to four players.",
                nameof(playerIds));

        _networkSession = networkSession;
        _playerIds = playerIds.ToArray();
        _lobby = lobby;
    }

    protected override void ConfigureRuntime()
    {
        // Важно: ConfigureRuntime вызывается до Runtime.Initialize().
        // Здесь регистрируются детерминированные состояния
        // и игровые системы.
        _simulationSetup = new BomberManSimulationSetup(
            Runtime.EcsWorld,
            Runtime.Simulation,
            Runtime.Scheduler,
            _playerIds);

        var snapshotCapture = new BomberManMatchSnapshotCapture(
    Runtime.EcsWorld);

        var snapshotBroadcast = new MatchSnapshotBroadcastSystem(
            _networkSession,
            _simulationSetup.Session,
            snapshotCapture);

        Runtime.Scheduler.Add(
            snapshotBroadcast,
            SystemPhase.FixedUpdate)
            .After<MatchSystem>();

        var explosionBroadcast = new ExplosionEventBroadcastSystem(
    _networkSession,
    Runtime.EcsWorld,
    _simulationSetup.Session.Board,
    _simulationSetup.ExplosionResult);

        Runtime.Scheduler.Add(
            explosionBroadcast,
            SystemPhase.FixedUpdate)
            .After<ExplosionSystem>()
            .Before<DamageSystem>();
    }

    protected override void OnInitialize()
    {
        _simulationSetup!.StartMatch();

        _inputHandler = new GameInputPacketHandler(
            _lobby,
            Runtime.Simulation);

        _networkSession.PacketReceived += _inputHandler.Handle;

        Console.WriteLine(
            $"BomberMan match started. Players: [{string.Join(", ", _playerIds)}]");
    }

    protected override void OnUpdate(TimeSnapshot time)
    {
        _networkSession.Update();
    }

    protected override void OnShutdown()
    {
        if (_inputHandler is not null)
        {
            _networkSession.PacketReceived -= _inputHandler.Handle;
            _inputHandler = null;
        }

        _simulationSetup?.Dispose();
        _simulationSetup = null;
    }
}