using GameProject.Game.Board;

namespace GameProject.Game.Explosions;

public sealed class BomberManExplosionEvent
{
    private readonly BoardCoordinate[] _affectedCells;
    private readonly BoardCoordinate[] _destroyedBlocks;
    private readonly BoardCoordinate[] _detonationCells;

    public ulong Sequence { get; }

    public int BoardWidth { get; }
    public int BoardHeight { get; }

    public ReadOnlyMemory<BoardCoordinate> AffectedCells =>
        _affectedCells;

    public ReadOnlyMemory<BoardCoordinate> DestroyedBlocks =>
        _destroyedBlocks;

    public ReadOnlyMemory<BoardCoordinate> DetonationCells =>
        _detonationCells;

    public BomberManExplosionEvent(
        ulong sequence,
        int boardWidth,
        int boardHeight,
        BoardCoordinate[] affectedCells,
        BoardCoordinate[] destroyedBlocks,
        BoardCoordinate[] detonationCells)
    {
        ArgumentNullException.ThrowIfNull(affectedCells);
        ArgumentNullException.ThrowIfNull(destroyedBlocks);
        ArgumentNullException.ThrowIfNull(detonationCells);

        if (sequence == 0)
            throw new ArgumentOutOfRangeException(nameof(sequence));

        if (boardWidth <= 0 ||
            boardHeight <= 0 ||
            (long)boardWidth * boardHeight > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(boardWidth));
        }

        Sequence = sequence;
        BoardWidth = boardWidth;
        BoardHeight = boardHeight;

        _affectedCells = CopyAndValidate(
            affectedCells,
            boardWidth,
            boardHeight,
            nameof(affectedCells));

        _destroyedBlocks = CopyAndValidate(
            destroyedBlocks,
            boardWidth,
            boardHeight,
            nameof(destroyedBlocks));

        _detonationCells = CopyAndValidate(
            detonationCells,
            boardWidth,
            boardHeight,
            nameof(detonationCells));

        if (_affectedCells.Length == 0 ||
            _detonationCells.Length == 0)
        {
            throw new ArgumentException(
                "An explosion event must contain affected and detonation cells.");
        }

        var affectedSet = _affectedCells.ToHashSet();

        if (_destroyedBlocks.Any(cell => !affectedSet.Contains(cell)) ||
            _detonationCells.Any(cell => !affectedSet.Contains(cell)))
        {
            throw new ArgumentException(
                "Destroyed blocks and detonation cells must belong to affected cells.");
        }
    }

    private static BoardCoordinate[] CopyAndValidate(
        BoardCoordinate[] source,
        int boardWidth,
        int boardHeight,
        string parameterName)
    {
        var result = (BoardCoordinate[])source.Clone();
        var unique = new HashSet<BoardCoordinate>();

        foreach (var cell in result)
        {
            if (cell.X < 0 ||
                cell.Y < 0 ||
                cell.X >= boardWidth ||
                cell.Y >= boardHeight)
            {
                throw new ArgumentException(
                    $"Coordinate {cell} is outside the board.",
                    parameterName);
            }

            if (!unique.Add(cell))
            {
                throw new ArgumentException(
                    $"Duplicate coordinate {cell}.",
                    parameterName);
            }
        }

        return result;
    }
}