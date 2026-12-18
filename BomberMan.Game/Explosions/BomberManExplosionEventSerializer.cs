using Engine.Serialization.Binary;
using GameProject.Game.Board;

namespace GameProject.Game.Explosions;

public sealed class BomberManExplosionEventSerializer
    : IBinarySerializer<BomberManExplosionEvent>
{
    private const byte FormatVersion = 1;

    public void Serialize(
        ref SerializationWriter writer,
        BomberManExplosionEvent explosionEvent)
    {
        ArgumentNullException.ThrowIfNull(explosionEvent);

        long boardCellCount =
            (long)explosionEvent.BoardWidth *
            explosionEvent.BoardHeight;

        if (boardCellCount > writer.Context.MaxCollectionLength ||
            boardCellCount > int.MaxValue)
        {
            throw new InvalidDataException("Board is too large.");
        }

        writer.WriteByte(FormatVersion);

        writer.WriteUInt64(explosionEvent.Sequence);

        writer.WriteInt32(explosionEvent.BoardWidth);
        writer.WriteInt32(explosionEvent.BoardHeight);

        WriteCoordinates(ref writer, explosionEvent.AffectedCells);
        WriteCoordinates(ref writer, explosionEvent.DestroyedBlocks);
        WriteCoordinates(ref writer, explosionEvent.DetonationCells);
    }

    public BomberManExplosionEvent Deserialize(
        ref SerializationReader reader)
    {
        byte version = reader.ReadByte();

        if (version != FormatVersion)
        {
            throw new InvalidDataException(
                $"Unsupported explosion event version: {version}.");
        }

        ulong sequence = reader.ReadUInt64();

        int boardWidth = reader.ReadInt32();
        int boardHeight = reader.ReadInt32();

        if (boardWidth <= 0 || boardHeight <= 0)
            throw new InvalidDataException("Invalid board dimensions.");

        long boardCellCount =
            (long)boardWidth * boardHeight;

        if (boardCellCount > reader.Context.MaxCollectionLength ||
            boardCellCount > int.MaxValue)
        {
            throw new InvalidDataException("Board is too large.");
        }

        int maximumCellCount = (int)boardCellCount;

        var affectedCells = ReadCoordinates(
            ref reader,
            maximumCellCount,
            boardWidth,
            boardHeight,
            "affected cells");

        var destroyedBlocks = ReadCoordinates(
            ref reader,
            affectedCells.Length,
            boardWidth,
            boardHeight,
            "destroyed blocks");

        var detonationCells = ReadCoordinates(
            ref reader,
            affectedCells.Length,
            boardWidth,
            boardHeight,
            "detonation cells");

        try
        {
            return new BomberManExplosionEvent(
                sequence,
                boardWidth,
                boardHeight,
                affectedCells,
                destroyedBlocks,
                detonationCells);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException(
                "Invalid explosion event.",
                exception);
        }
    }

    private static void WriteCoordinates(
        ref SerializationWriter writer,
        ReadOnlyMemory<BoardCoordinate> coordinates)
    {
        var cells = coordinates.Span;

        if (cells.Length > writer.Context.MaxCollectionLength)
            throw new InvalidDataException("Too many coordinates.");

        writer.WriteInt32(cells.Length);

        foreach (var cell in cells)
        {
            writer.WriteInt32(cell.X);
            writer.WriteInt32(cell.Y);
        }
    }

    private static BoardCoordinate[] ReadCoordinates(
        ref SerializationReader reader,
        int maximumCount,
        int boardWidth,
        int boardHeight,
        string field)
    {
        int count = reader.ReadInt32();

        if (count < 0 || count > maximumCount)
        {
            throw new InvalidDataException(
                $"Invalid {field} count: {count}.");
        }

        var result = new BoardCoordinate[count];
        var unique = new HashSet<BoardCoordinate>();

        for (int i = 0; i < count; i++)
        {
            var cell = new BoardCoordinate(
                reader.ReadInt32(),
                reader.ReadInt32());

            if (cell.X < 0 ||
                cell.Y < 0 ||
                cell.X >= boardWidth ||
                cell.Y >= boardHeight ||
                !unique.Add(cell))
            {
                throw new InvalidDataException(
                    $"Invalid coordinate in {field}: {cell}.");
            }

            result[i] = cell;
        }

        return result;
    }
}