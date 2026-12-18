using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.Core.Time;
using Engine.ECS;
using Engine.Networking.Sessions;
using Engine.Runtime;
using Engine.Simulations;
using GameProject.Game.Explosions;
using GameProject.Game.Match;
using GameProject.Game.Players;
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
    private readonly CancellationTokenSource _matchLifetime;

    private readonly MatchReplicationSequence _replicationSequence;
    public BomberManServerGame(
        EngineRuntime runtime,
        NetworkSession networkSession,
        IReadOnlyList<int> playerIds,
        ServerLobby lobby, CancellationTokenSource matchLifetime,
MatchReplicationSequence replicationSequence)
        : base(runtime)
    {
        ArgumentNullException.ThrowIfNull(networkSession);
        ArgumentNullException.ThrowIfNull(playerIds);
        ArgumentNullException.ThrowIfNull(lobby);
        ArgumentNullException.ThrowIfNull(matchLifetime);
        ArgumentNullException.ThrowIfNull(replicationSequence);

        _matchLifetime = matchLifetime;
        _replicationSequence = replicationSequence;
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

        Runtime.Scheduler.Add(
            new DisconnectedPlayerTimeoutSystem(
                Runtime.EcsWorld,
                _simulationSetup.Session.Match,
                _lobby,
                Fixed32.FromInt(10)),
            SystemPhase.FixedUpdate)
            .Before<PlayerMovementSystem>()
            .Before<MatchSystem>();

        var snapshotCapture = new BomberManMatchSnapshotCapture(
    Runtime.EcsWorld);

        var snapshotBroadcast = new MatchSnapshotBroadcastSystem(
            _networkSession,
            _simulationSetup.Session,
            snapshotCapture,
            _replicationSequence);

        Runtime.Scheduler.Add(
            snapshotBroadcast,
            SystemPhase.FixedUpdate)
            .After<MatchSystem>();

        var explosionBroadcast = new ExplosionEventBroadcastSystem(
            _networkSession,
            Runtime.EcsWorld,
            _simulationSetup.Session.Board,
            _simulationSetup.ExplosionResult,
            _replicationSequence);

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

        var match = _simulationSetup?.Session.Match;

        if (match?.Phase != MatchPhase.Finished ||
            _matchLifetime.IsCancellationRequested)
        {
            return;
        }

        Console.WriteLine(
            $"Match finished. Result={match.Result}. Returning to lobby.");

        _matchLifetime.Cancel();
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