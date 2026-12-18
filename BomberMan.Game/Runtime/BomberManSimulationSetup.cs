using Engine.Core.Commands;
using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.ECS;
using Engine.Physics;
using Engine.Simulations;
using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Explosions;
using GameProject.Game.Match;
using GameProject.Game.Players;
using GameProject.Game.Session;
using GameProject.Game.Bonuses;

namespace GameProject.Game.Runtime;

public sealed class BomberManSimulationSetup : IDisposable
{
    private readonly List<CommandHandlerSubscription>
        _commandSubscriptions = new();

    private bool _disposed;

    public GameSession Session { get; }
    public ExplosionBatchResult ExplosionResult { get; }
    public BomberManSimulationSetup(
        World world,
        Simulation simulation,
        SystemScheduler scheduler,
        IReadOnlyList<int> playerIds)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(scheduler);
        ArgumentNullException.ThrowIfNull(playerIds);

        Session = new GameSession(
            world,
            playerIds,
            Fixed32.FromInt(4));

        var boardPhysics = new BoardPhysicsMap(
            world,
            Session.Board);

        simulation.RegisterDeterministicState(
            Session.Board);

        simulation.RegisterDeterministicState(
            Session.Match);

        _commandSubscriptions.Add(
            simulation.CommandDispatcher.Register(
                new MovePlayerCommandHandler(
                    world,
                    Session.Match)));

        _commandSubscriptions.Add(
            simulation.CommandDispatcher.Register(
                new PlaceBombCommandHandler(
                    world,
                    Session.Match)));

        _commandSubscriptions.Add(
            simulation.CommandDispatcher.Register(
                new ThrowBombCommandHandler(
                    world,
                    Session.Match)));

        ExplosionResult = new ExplosionBatchResult();

        var bonusRandom = new BonusDropRandomState(
            unchecked((ulong)Random.Shared.NextInt64()));

        simulation.RegisterDeterministicState(bonusRandom);

        scheduler.Add(
            new PlayerMovementSystem(
                world,
                Session.Board,
                Session.Match),
            SystemPhase.FixedUpdate)
            .Before<PhysicsSystem2D>();

        scheduler.Add(
            new BombFuseSystem(
                world,
                Session.Match),
            SystemPhase.FixedUpdate)
            .After<PlayerMovementSystem>()
            .Before<PhysicsSystem2D>();

        scheduler.Add(
            new BombPlacementSystem(
                world,
                Session.Board,
                Session.Match,
                Fixed32.FromInt(3)),
            SystemPhase.FixedUpdate)
            .After<BombFuseSystem>()
            .After<PhysicsSystem2D>();

        scheduler.Add(
            new BombFlightSystem(
                world,
                Session.Board,
                Session.Match),
            SystemPhase.FixedUpdate)
            .After<BombPlacementSystem>()
            .Before<BombThrowSystem>();

        scheduler.Add(
            new BombThrowSystem(
                world,
                Session.Board,
                Session.Match),
            SystemPhase.FixedUpdate)
            .After<BombFlightSystem>()
            .Before<ExplosionSystem>();

        scheduler.Add(
            new ExplosionSystem(
                world,
                Session.Board,
                ExplosionResult,
                Session.Match),
            SystemPhase.FixedUpdate)
            .After<BombPlacementSystem>();

        scheduler.Add(
            new DamageSystem(
                world,
                Session.Board.Height,
                ExplosionResult),
            SystemPhase.FixedUpdate)
            .After<ExplosionSystem>();

        scheduler.Add(
            new BonusDropSystem(
                world,
                Session.Board,
                ExplosionResult,
                bonusRandom),
            SystemPhase.FixedUpdate)
            .After<DamageSystem>()
            .Before<BlockDestructionSystem>();

        scheduler.Add(
            new BlockDestructionSystem(
                Session.Board,
                ExplosionResult,
                boardPhysics),
            SystemPhase.FixedUpdate)
            .After<DamageSystem>();

        scheduler.Add(
            new BonusPickupSystem(
                world,
                Session.Match,
                Session.Board.Height),
            SystemPhase.FixedUpdate)
            .After<BlockDestructionSystem>()
            .Before<BombRemovalSystem>();

        scheduler.Add(
            new BombRemovalSystem(
                world,
                ExplosionResult),
            SystemPhase.FixedUpdate)
            .After<BonusPickupSystem>();

        scheduler.Add(
            new MatchSystem(
                world,
                Session.Match),
            SystemPhase.FixedUpdate)
            .After<BombRemovalSystem>();
    }

    public void StartMatch()
    {
        ObjectDisposedException.ThrowIf(
            _disposed,
            this);

        Session.BeginPreparing();
        Session.Start();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        foreach (var subscription in _commandSubscriptions)
            subscription.Dispose();

        _commandSubscriptions.Clear();
    }
}