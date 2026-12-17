using Engine.Core.Math;
using GameProject.Game.Board;

namespace GameProject.Game.Players;

internal static class PlayerCollisionShape
{
    public static readonly Fixed32 HalfSize =
        Fixed32.FromRatio(7, 20);

    public static bool OverlapsCell(
        FixedVector2 position,
        BoardCoordinate cell,
        int boardHeight)
    {
        var left = position.X - HalfSize;
        var right = position.X + HalfSize;
        var bottom = position.Y - HalfSize;
        var top = position.Y + HalfSize;

        var tileLeft = Fixed32.FromInt(cell.X);
        var tileRight = tileLeft + Fixed32.One;

        var tileBottom = Fixed32.FromInt(
            boardHeight - 1 - cell.Y);

        var tileTop = tileBottom + Fixed32.One;

        return right > tileLeft &&
               left < tileRight &&
               top > tileBottom &&
               bottom < tileTop;
    }
}