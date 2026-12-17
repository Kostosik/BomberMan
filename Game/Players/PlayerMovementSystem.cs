using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Components;
using Engine.ECS.Entities;
using Engine.ECS.Queries;
using Engine.Physics.Components;
using Engine.Physics.Queries;
using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Match;
using GameProject.Game.Physics;

namespace GameProject.Game.Players;

public sealed class PlayerMovementSystem : IFixedUpdateSystem
{
    private static readonly Fixed32 TurnSnapTolerance =
        Fixed32.FromRatio(1, 5);

    private readonly World _world;
    private readonly MatchState _match;
    private readonly BoardState _board;

    private readonly PhysicsQuery2D _physicsQuery;

    private readonly Query<
        PlayerComponent,
        PlayerMovementComponent,
        WorldTransform2D,
        PhysicsBody2D> _players;

    private readonly Query<
        BombComponent,
        Collider2D> _bombs;

    private readonly List<EntityId> _overlapResults = new();

    public PlayerMovementSystem(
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

        _physicsQuery = new PhysicsQuery2D(world);

        _players = world.QueryBuilder()
            .Build<
                PlayerComponent,
                PlayerMovementComponent,
                WorldTransform2D,
                PhysicsBody2D>();

        _bombs = world.QueryBuilder()
            .Build<
                BombComponent,
                Collider2D>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        foreach (var item in _players)
        {
            ref var player = ref item.First;
            ref var movement = ref item.Second;
            ref var transform = ref item.Third;
            ref var body = ref item.Fourth;

            if (_match.Phase != MatchPhase.Running ||
                !player.IsAlive)
            {
                movement.Direction = PlayerDirection.None;
                movement.DesiredDirection = PlayerDirection.None;

                body.Velocity = FixedVector2.Zero;
                body.AngularVelocity = Fixed32.Zero;

                continue;
            }

            var position = transform.Position;

            UpdateDirection(
                ref position,
                ref movement,
                player.PlayerId);

            transform.Position = position;

            body.Velocity =
                GetDirectionVector(movement.Direction) *
                movement.Speed;

            // Игрок не должен вращаться от импульсов столкновений.
            body.AngularVelocity = Fixed32.Zero;

            if (body.Velocity != FixedVector2.Zero)
                body.WakeUp();

            UpdateOwnerBombs(
                player.PlayerId,
                position);
        }
    }

    private void UpdateDirection(
        ref FixedVector2 position,
        ref PlayerMovementComponent movement,
        int playerId)
    {
        var desired = movement.DesiredDirection;
        var current = movement.Direction;

        if (desired == PlayerDirection.None)
        {
            movement.Direction = PlayerDirection.None;
            return;
        }

        if (current == PlayerDirection.None ||
            IsOpposite(current, desired))
        {
            movement.Direction = desired;
            return;
        }

        if (current == desired)
            return;

        if (IsHorizontal(current) == IsHorizontal(desired))
            return;

        if (!TryAlignToCellCenter(ref position))
            return;

        if (!CanEnterNextCell(position, desired, playerId))
            return;

        movement.Direction = desired;
    }

    private bool TryAlignToCellCenter(
        ref FixedVector2 position)
    {
        var half = Fixed32.FromRatio(1, 2);

        var centerX =
            Fixed32.FromInt(position.X.FloorToInt()) + half;

        var centerY =
            Fixed32.FromInt(position.Y.FloorToInt()) + half;

        if (Fixed32.Abs(position.X - centerX) > TurnSnapTolerance ||
            Fixed32.Abs(position.Y - centerY) > TurnSnapTolerance)
        {
            return false;
        }

        position = new FixedVector2(centerX, centerY);

        return true;
    }

    private bool CanEnterNextCell(
        FixedVector2 position,
        PlayerDirection direction,
        int playerId)
    {
        var targetPosition =
            position + GetDirectionVector(direction);

        var halfSize = PlayerCollisionShape.HalfSize;

        var extent = new FixedVector2(
            halfSize,
            halfSize);

        var bounds = new FixedBounds2(
            targetPosition - extent,
            targetPosition + extent);

        _physicsQuery.OverlapBounds(
            bounds,
            _overlapResults,
            GamePhysicsLayers.Board | GamePhysicsLayers.Bomb);

        foreach (var entity in _overlapResults)
        {
            if (_world.Has<BombComponent>(entity))
            {
                ref readonly var bomb =
                    ref _world.GetReadOnly<BombComponent>(entity);

                if (bomb.OwnerPlayerId == playerId &&
                    bomb.OwnerCanLeave)
                {
                    continue;
                }
            }

            return false;
        }

        return true;
    }

    private void UpdateOwnerBombs(
        int playerId,
        FixedVector2 position)
    {
        foreach (var item in _bombs)
        {
            ref var bomb = ref item.First;
            ref var collider = ref item.Second;

            if (bomb.OwnerPlayerId != playerId ||
                !bomb.OwnerCanLeave)
            {
                continue;
            }

            if (PlayerCollisionShape.OverlapsCell(
                    position,
                    bomb.Cell,
                    _board.Height))
            {
                continue;
            }

            bomb.MarkOwnerExited();

            // Владелец снова начинает сталкиваться со своей бомбой.
            collider.CollisionMask |=
                bomb.OwnerCollisionLayer;
        }
    }

    private static FixedVector2 GetDirectionVector(
        PlayerDirection direction)
    {
        return direction switch
        {
            PlayerDirection.Up =>
                new FixedVector2(Fixed32.Zero, Fixed32.One),

            PlayerDirection.Down =>
                new FixedVector2(Fixed32.Zero, -Fixed32.One),

            PlayerDirection.Left =>
                new FixedVector2(-Fixed32.One, Fixed32.Zero),

            PlayerDirection.Right =>
                new FixedVector2(Fixed32.One, Fixed32.Zero),

            _ => FixedVector2.Zero
        };
    }

    private static bool IsHorizontal(PlayerDirection direction)
    {
        return direction is
            PlayerDirection.Left or
            PlayerDirection.Right;
    }

    private static bool IsOpposite(
        PlayerDirection first,
        PlayerDirection second)
    {
        return
            (first == PlayerDirection.Up &&
             second == PlayerDirection.Down) ||

            (first == PlayerDirection.Down &&
             second == PlayerDirection.Up) ||

            (first == PlayerDirection.Left &&
             second == PlayerDirection.Right) ||

            (first == PlayerDirection.Right &&
             second == PlayerDirection.Left);
    }
}