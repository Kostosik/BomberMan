using Engine.ECS;
using Engine.ECS.Entities;
using GameProject.Game.Board;
using GameProject.Game.Players;

namespace GameProject.Game.Bombs;

internal static class BombThrowTrajectory
{
    public static bool TryFindLandingCell(
        World world,
        BoardState board,
        BoardCoordinate launchCell,
        PlayerDirection direction,
        int maxDistance,
        EntityId? ignoredBomb,
        out BoardCoordinate landingCell)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(board);

        landingCell = default;

        var occupiedCells = new HashSet<BoardCoordinate>();

        foreach (var item in world.QueryReadOnly<BombComponent>())
        {
            if (ignoredBomb.HasValue &&
                item.Entity == ignoredBomb.Value)
            {
                continue;
            }

            occupiedCells.Add(item.Component.Cell);
        }

        var offset = direction switch
        {
            PlayerDirection.Up => new BoardCoordinate(0, -1),
            PlayerDirection.Down => new BoardCoordinate(0, 1),
            PlayerDirection.Left => new BoardCoordinate(-1, 0),
            PlayerDirection.Right => new BoardCoordinate(1, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(direction))
        };

        bool hasLandingCell = false;

        for (int distance = 1; distance <= maxDistance; distance++)
        {
            var cell = new BoardCoordinate(
                launchCell.X + offset.X * distance,
                launchCell.Y + offset.Y * distance);

            if (!board.Contains(cell))
                break;

            if (board.GetCell(cell) == BoardCellType.Solid)
                break;

            if (occupiedCells.Contains(cell))
                break;

            if (board.GetCell(cell) == BoardCellType.Destructible)
                continue;

            landingCell = cell;
            hasLandingCell = true;
        }

        return hasLandingCell;
    }
}