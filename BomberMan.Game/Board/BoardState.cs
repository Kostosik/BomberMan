using Engine.Core.Determinism;

namespace GameProject.Game.Board;

public sealed class BoardState : IDeterministicState
{
    private readonly BoardCellType[] _cells;

    public int Width { get; }
    public int Height { get; }

    internal BoardState(BoardDefinition definition)
    {
        Width = definition.Width;
        Height = definition.Height;

        _cells = new BoardCellType[Width * Height];

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                var coordinate = new BoardCoordinate(x, y);

                _cells[y * Width + x] =
                    definition.GetInitialCell(coordinate);
            }
        }
    }

    public bool Contains(BoardCoordinate coordinate)
    {
        return coordinate.X >= 0 &&
               coordinate.Y >= 0 &&
               coordinate.X < Width &&
               coordinate.Y < Height;
    }

    public BoardCellType GetCell(BoardCoordinate coordinate)
    {
        if (!Contains(coordinate))
            throw new ArgumentOutOfRangeException(nameof(coordinate));

        return _cells[coordinate.Y * Width + coordinate.X];
    }

    public bool TryDestroyBlock(BoardCoordinate coordinate)
    {
        if (!Contains(coordinate))
            return false;

        int index = coordinate.Y * Width + coordinate.X;

        if (_cells[index] != BoardCellType.Destructible)
            return false;

        _cells[index] = BoardCellType.Empty;
        return true;
    }

    public void AddToHash(ref DeterministicStateHasher hasher)
    {
        hasher.AddInt32(Width);
        hasher.AddInt32(Height);

        foreach (var cell in _cells)
            hasher.AddByte((byte)cell);
    }
}