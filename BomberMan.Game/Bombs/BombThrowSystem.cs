using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Components;
using Engine.ECS.Queries;
using Engine.Physics.Components;
using Engine.Physics.Materials;
using Engine.Physics.Shapes;
using GameProject.Game.Board;
using GameProject.Game.Match;
using GameProject.Game.Physics;
using GameProject.Game.Players;

namespace GameProject.Game.Bombs;

public sealed class BombThrowSystem : IFixedUpdateSystem
{
    private const int MaximumThrowDistance = 3;

    private static readonly Fixed32 FuseDuration =
        Fixed32.FromInt(3);

    private static readonly Fixed32 FlightDuration =
        Fixed32.FromRatio(45, 100);

    private readonly World _world;
    private readonly BoardState _board;
    private readonly MatchState _match;

    private readonly Query<
        PlayerComponent,
        BombThrowRequestComponent> _players;

    private readonly List<PendingThrow> _pending = new();

    public BombThrowSystem(
        World world,
        BoardState board,
        MatchState match)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(match);

        _world = world;
        _board = board;
        _match = match;

        _players = world.QueryBuilder()
            .Build<
                PlayerComponent,
                BombThrowRequestComponent>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        _pending.Clear();

        if (_match.Phase != MatchPhase.Running)
            return;

        foreach (var item in _players)
        {
            ref var player = ref item.First;
            ref var request = ref item.Second;

            if (!request.IsPending)
                continue;

            var direction = request.Consume();

            if (!player.IsAlive)
                continue;

            ref readonly var abilities =
                ref _world.GetReadOnly<PlayerBombAbilitiesComponent>(
                    item.Entity);

            if (!abilities.CanThrowBomb)
                continue;

            ref readonly var loadout =
                ref _world.GetReadOnly<PlayerBombLoadoutComponent>(
                    item.Entity);

            ref readonly var transform =
                ref _world.GetReadOnly<WorldTransform2D>(
                    item.Entity);

            var launchCell = ToBoardCoordinate(
                transform.Position);

            _pending.Add(new PendingThrow(
                player.PlayerId,
                player.PlayerSlot,
                direction,
                launchCell,
                transform.Position,
                loadout.MaxActiveBombs,
                loadout.BlastRadius));
        }

        foreach (var pending in _pending)
            TryThrow(pending);
    }

    private void TryThrow(PendingThrow pending)
    {
        if (CountPlayerBombs(pending.PlayerId) >=
            pending.MaxActiveBombs)
        {
            return;
        }

        if (!BombThrowTrajectory.TryFindLandingCell(
                _world,
                _board,
                pending.LaunchCell,
                pending.Direction,
                MaximumThrowDistance,
                null,
                out var targetCell))
        {
            return;
        }

        uint ownerLayer =
            GamePhysicsLayers.GetPlayerLayer(pending.PlayerSlot);

        var entity = _world.CreateEntity();

        _world.Add(
            entity,
            BombComponent.CreateFlying(
                pending.PlayerId,
                ownerLayer,
                targetCell,
                FuseDuration,
                pending.BlastRadius));

        _world.Add(
            entity,
            new BombFlightComponent(
                pending.LaunchCell,
                pending.Direction,
                MaximumThrowDistance,
                pending.StartPosition,
                targetCell,
                _board.Height,
                FlightDuration));

        _world.Add(
            entity,
            new WorldTransform2D(pending.StartPosition));

        _world.Add(
            entity,
            PhysicsBody2D.Static());

        var collider = new Collider2D(
            new AabbShape2D(FixedVector2.One));

        collider.CollisionLayer = GamePhysicsLayers.Bomb;

        // Во время полёта бомба не участвует в физических столкновениях.
        collider.CollisionMask = 0;

        collider.Material = new PhysicsMaterial2D(
            Fixed32.Zero,
            Fixed32.Zero);

        _world.Add(entity, collider);

        Console.WriteLine(
            $"Bomb throw started: PlayerId={pending.PlayerId}, " +
            $"Direction={pending.Direction}, Target={targetCell}");
    }

    private int CountPlayerBombs(int playerId)
    {
        int count = 0;

        foreach (var item in _world.QueryReadOnly<BombComponent>())
        {
            if (item.Component.OwnerPlayerId == playerId)
                count++;
        }

        return count;
    }

    private BoardCoordinate ToBoardCoordinate(
        FixedVector2 position)
    {
        int worldX = position.X.FloorToInt();
        int worldY = position.Y.FloorToInt();

        return new BoardCoordinate(
            worldX,
            _board.Height - 1 - worldY);
    }

    private readonly record struct PendingThrow(
        int PlayerId,
        int PlayerSlot,
        PlayerDirection Direction,
        BoardCoordinate LaunchCell,
        FixedVector2 StartPosition,
        int MaxActiveBombs,
        int BlastRadius);
}