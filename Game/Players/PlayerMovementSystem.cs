using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Components;
using Engine.ECS.Queries;
using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Match;

namespace GameProject.Game.Players;

public sealed class PlayerMovementSystem : IFixedUpdateSystem
{
    private static readonly Fixed32 TurnSnapTolerance =
        Fixed32.FromRatio(1, 5);
    private readonly MatchState _match;
    private static readonly Fixed32 MaxSubstep =
        Fixed32.FromRatio(1, 4);

    private const int CollisionIterations = 16;

    private readonly World _world;
    private readonly BoardState _board;

    private readonly Query<
        PlayerComponent,
        PlayerMovementComponent,
        WorldTransform2D> _players;

    private readonly Query<BombComponent> _bombs;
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

        _players = world.QueryBuilder()
            .Build<
                PlayerComponent,
                PlayerMovementComponent,
                WorldTransform2D>();

        _bombs = world.QueryBuilder()
            .Build<BombComponent>();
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

            if (!player.IsAlive)
            {
                movement.Direction = PlayerDirection.None;
                continue;
            }

            var position = transform.Position;

            UpdateDirection(
                ref position,
                ref movement,
                player.PlayerId);

            Move(
                ref position,
                movement.Direction,
                movement.Speed * delta,
                player.PlayerId);

            transform.Position = position;

            UpdateOwnerBombs(
                player.PlayerId,
                position);
        }
    }

    private void UpdateDirection(
        ref FixedVector2 position,
        ref PlayerMovementComponent movement, int playerId)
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
            if (CanEnterNextCell(position, desired))
                movement.Direction = desired;

            return;
        }

        if (current == desired)
            return;

        if (IsHorizontal(current) == IsHorizontal(desired))
            return;

        // Для поворота нужно выровняться по центру
        // клетки вдоль текущего направления движения.
        var alignedPosition = position;

        var coordinate = IsHorizontal(current)
            ? position.Y
            : position.X;

        var cellIndex = coordinate.FloorToInt();

        var cellCenter =
            Fixed32.FromInt(cellIndex) +
            Fixed32.FromRatio(1, 2);

        if (Fixed32.Abs(coordinate - cellCenter) >
            TurnSnapTolerance)
        {
            return;
        }

        if (IsHorizontal(current))
            alignedPosition = alignedPosition.WithY(cellCenter);
        else
            alignedPosition = alignedPosition.WithX(cellCenter);

        // Не допускаем коррекцию позиции внутрь препятствия.
        if (IsBlocked(alignedPosition, playerId))
            return;

        if (!CanEnterNextCell(alignedPosition, desired))
            return;

        position = alignedPosition;
        movement.Direction = desired;
    }

    private bool CanEnterNextCell(
    FixedVector2 position,
    PlayerDirection direction)
    {
        if (!TryGetBoardCoordinate(position, out var current))
            return false;

        var next = direction switch
        {
            PlayerDirection.Up =>
                new BoardCoordinate(current.X, current.Y - 1),

            PlayerDirection.Down =>
                new BoardCoordinate(current.X, current.Y + 1),

            PlayerDirection.Left =>
                new BoardCoordinate(current.X - 1, current.Y),

            PlayerDirection.Right =>
                new BoardCoordinate(current.X + 1, current.Y),

            _ => current
        };

        if (!_board.Contains(next) ||
            _board.GetCell(next) != BoardCellType.Empty)
        {
            return false;
        }

        return !HasBombAt(next);
    }

    private bool TryGetBoardCoordinate(
        FixedVector2 position,
        out BoardCoordinate coordinate)
    {
        int worldX = position.X.FloorToInt();
        int worldY = position.Y.FloorToInt();

        // BoardCoordinate использует начало координат сверху,
        // а мировая система координат — положительную ось Y вверх.
        coordinate = new BoardCoordinate(
            worldX,
            _board.Height - 1 - worldY);

        return _board.Contains(coordinate);
    }

    private void Move(
        ref FixedVector2 position,
        PlayerDirection direction,
        Fixed32 distance,
        int playerId)
    {
        if (direction == PlayerDirection.None ||
            distance <= Fixed32.Zero)
        {
            return;
        }

        var directionVector = GetDirectionVector(direction);

        var remaining = distance;

        while (remaining > Fixed32.Zero)
        {
            // Ограничиваем длину одного шага, чтобы не перескакивать
            // через препятствия при большой скорости движения.
            var step = Fixed32.Min(
                remaining,
                MaxSubstep);

            var candidate =
                position + directionVector * step;

            if (!IsBlocked(candidate, playerId))
            {
                position = candidate;
                remaining -= step;
                continue;
            }

            // Находим максимально допустимое перемещение
            // до границы препятствия.
            var low = Fixed32.Zero;
            var high = step;

            for (int i = 0; i < CollisionIterations; i++)
            {
                var middle =
                    (low + high) / Fixed32.FromInt(2);

                var testPosition =
                    position + directionVector * middle;

                if (IsBlocked(testPosition, playerId))
                    high = middle;
                else
                    low = middle;
            }

            position += directionVector * low;
            return;
        }
    }

    private bool IsBlocked(
    FixedVector2 position,
    int playerId)
    {
        var left = position.X - PlayerCollisionShape.HalfSize;
        var right = position.X + PlayerCollisionShape.HalfSize;
        var bottom = position.Y - PlayerCollisionShape.HalfSize;
        var top = position.Y + PlayerCollisionShape.HalfSize;

        if (left < Fixed32.Zero ||
            bottom < Fixed32.Zero ||
            right > Fixed32.FromInt(_board.Width) ||
            top > Fixed32.FromInt(_board.Height))
        {
            return true;
        }

        int minX = left.FloorToInt();
        int maxX = right.FloorToInt();

        int minY = bottom.FloorToInt();
        int maxY = top.FloorToInt();

        for (int worldY = minY; worldY <= maxY; worldY++)
        {
            var tileBottom = Fixed32.FromInt(worldY);
            var tileTop = tileBottom + Fixed32.One;

            if (top <= tileBottom || bottom >= tileTop)
                continue;

            int boardY = _board.Height - 1 - worldY;

            for (int x = minX; x <= maxX; x++)
            {
                var tileLeft = Fixed32.FromInt(x);
                var tileRight = tileLeft + Fixed32.One;

                if (right <= tileLeft || left >= tileRight)
                    continue;

                var coordinate = new BoardCoordinate(x, boardY);

                if (!_board.Contains(coordinate))
                    return true;

                if (_board.GetCell(coordinate) != BoardCellType.Empty)
                    return true;
            }
        }

        foreach (var item in _bombs)
        {
            ref readonly var bomb = ref item.Component;

            if (!OverlapsCell(position, bomb.Cell))
                continue;

            if (bomb.OwnerPlayerId == playerId &&
                bomb.OwnerCanLeave)
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private bool OverlapsCell(
    FixedVector2 position,
    BoardCoordinate cell)
    {
        var left = position.X - PlayerCollisionShape.HalfSize;
        var right = position.X + PlayerCollisionShape.HalfSize;
        var bottom = position.Y - PlayerCollisionShape.HalfSize;
        var top = position.Y + PlayerCollisionShape.HalfSize;

        var tileLeft = Fixed32.FromInt(cell.X);
        var tileRight = tileLeft + Fixed32.One;

        var tileBottom = Fixed32.FromInt(
            _board.Height - 1 - cell.Y);

        var tileTop = tileBottom + Fixed32.One;

        return right > tileLeft &&
               left < tileRight &&
               top > tileBottom &&
               bottom < tileTop;
    }

    private bool HasBombAt(BoardCoordinate cell)
    {
        foreach (var item in _bombs)
        {
            if (item.Component.Cell == cell)
                return true;
        }

        return false;
    }

    private void UpdateOwnerBombs(
        int playerId,
        FixedVector2 position)
    {
        foreach (var item in _bombs)
        {
            ref var bomb = ref item.Component;

            if (bomb.OwnerPlayerId != playerId ||
                !bomb.OwnerCanLeave)
            {
                continue;
            }

            if (!OverlapsCell(position, bomb.Cell))
                bomb.MarkOwnerExited();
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
        return (first == PlayerDirection.Up &&
                second == PlayerDirection.Down) ||

               (first == PlayerDirection.Down &&
                second == PlayerDirection.Up) ||

               (first == PlayerDirection.Left &&
                second == PlayerDirection.Right) ||

               (first == PlayerDirection.Right &&
                second == PlayerDirection.Left);
    }
}