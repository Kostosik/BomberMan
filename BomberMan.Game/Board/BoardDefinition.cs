namespace GameProject.Game.Board;

public sealed class BoardDefinition
{
    private readonly BoardCellType[] _cells;
    private readonly BoardCoordinate[] _spawnPoints;

    public int Width { get; }
    public int Height { get; }

    public ReadOnlySpan<BoardCoordinate> SpawnPoints =>
        _spawnPoints;

    internal BoardDefinition(
        int width,
        int height,
        BoardCellType[] cells,
        BoardCoordinate[] spawnPoints)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));

        if (cells.Length != width * height)
            throw new ArgumentException("Invalid cell count.");

        Width = width;
        Height = height;

        _cells = (BoardCellType[])cells.Clone();
        _spawnPoints = (BoardCoordinate[])spawnPoints.Clone();
    }

    public bool Contains(BoardCoordinate coordinate)
    {
        return coordinate.X >= 0 &&
               coordinate.Y >= 0 &&
               coordinate.X < Width &&
               coordinate.Y < Height;
    }

    public BoardCellType GetInitialCell(
        BoardCoordinate coordinate)
    {
        if (!Contains(coordinate))
            throw new ArgumentOutOfRangeException(nameof(coordinate));

        return _cells[
            coordinate.Y * Width + coordinate.X];
    }
}