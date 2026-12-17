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
    private static readonly Fixed32 TurnAlignmentTolerance =
        Fixed32.FromRatio(1, 10);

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
        if (_match.Phase != MatchPhase.Running)
            return;

        var delta = context.Time.Delta;

        if (delta <= Fixed32.Zero)
            return;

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
                player.PlayerId,
                delta);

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
        int playerId,
        Fixed32 delta)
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

        var turnWindow = movement.Speed * delta;

        if (!TryTurnAtIntersection(
                ref position,
                current,
                desired,
                playerId,
                turnWindow))
        {
            return;
        }

        movement.Direction = desired;

    }

    private bool TryTurnAtIntersection(
    ref FixedVector2 position,
    PlayerDirection current,
    PlayerDirection desired,
    int playerId,
    Fixed32 turnWindow)
    {
        var half = Fixed32.FromRatio(1, 2);

        bool horizontal = IsHorizontal(current);

        var travelCoordinate = horizontal
            ? position.X
            : position.Y;

        var sideCoordinate = horizontal
            ? position.Y
            : position.X;

        // Контрольная точка на текущей оси движения.
        var travelCenter =
            Fixed32.FromInt(travelCoordinate.FloorToInt()) + half;

        // Проверяем, находится ли игрок в пределах одного
        // фиксированного шага от контрольной точки.
        if (Fixed32.Abs(travelCoordinate - travelCenter) >
            turnWindow)
        {
            return false;
        }

        // Поперечная координата должна уже находиться
        // в коридоре с достаточным запасом для поворота.
        var sideCenter =
            Fixed32.FromInt(sideCoordinate.FloorToInt()) + half;

        if (Fixed32.Abs(sideCoordinate - sideCenter) >
            TurnAlignmentTolerance)
        {
            return false;
        }

        // Корректируем только координату вдоль старого движения.
        // Вторую координату не трогаем.
        var turnPosition = horizontal
            ? position.WithX(travelCenter)
            : position.WithY(travelCenter);

        // Не меняем положение и направление, если проход закрыт.
        if (!CanEnterNextCell(
                turnPosition,
                desired,
                playerId))
        {
            return false;
        }

        position = turnPosition;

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