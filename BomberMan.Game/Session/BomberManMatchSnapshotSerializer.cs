using Engine.Serialization.Binary;
using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Bonuses;
using GameProject.Game.Match;
using GameProject.Game.Players;
using GameProject.Game.Session;

namespace GameProject.Game.Session;

public sealed class BomberManMatchSnapshotSerializer
    : IBinarySerializer<BomberManMatchSnapshot>
{
    private const byte FormatVersion = 3;
    private const int MaximumPlayers = 4;

    public void Serialize(
        ref SerializationWriter writer,
        BomberManMatchSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        writer.WriteByte(FormatVersion);
        writer.WriteUInt64(snapshot.Sequence);

        writer.WriteInt32(snapshot.BoardWidth);
        writer.WriteInt32(snapshot.BoardHeight);

        var cells = snapshot.BoardCells.Span;

        WriteCount(ref writer, cells.Length);

        foreach (var cell in cells)
            writer.WriteByte((byte)cell);

        writer.WriteByte((byte)snapshot.Phase);

        writer.WriteBoolean(snapshot.Result.HasValue);

        if (snapshot.Result.HasValue)
        {
            var result = snapshot.Result.Value;

            writer.WriteByte((byte)result.Outcome);
            writer.WriteBoolean(result.WinnerPlayerId.HasValue);

            if (result.WinnerPlayerId.HasValue)
                writer.WriteInt32(result.WinnerPlayerId.Value);
        }

        var players = snapshot.Players.Span;

        if (players.Length is < 2 or > MaximumPlayers)
            throw new InvalidDataException("Invalid player count.");

        WriteCount(ref writer, players.Length);

        foreach (var player in players)
        {
            writer.WriteInt32(player.PlayerId);
            writer.WriteInt32(player.PlayerSlot);

            writer.WriteSingle(player.X);
            writer.WriteSingle(player.Y);

            writer.WriteByte((byte)player.LifeState);

            writer.WriteSingle(player.MovementSpeed);
            writer.WriteInt32(player.MaxActiveBombs);
            writer.WriteInt32(player.BlastRadius);
            writer.WriteBoolean(player.CanThrowBomb);
        }

        var bombs = snapshot.Bombs.Span;

        WriteCount(ref writer, bombs.Length);

        foreach (var bomb in bombs)
        {
            writer.WriteInt32(bomb.OwnerPlayerId);

            writer.WriteInt32(bomb.Cell.X);
            writer.WriteInt32(bomb.Cell.Y);

            writer.WriteSingle(bomb.FuseRemaining);

            writer.WriteInt32(bomb.BlastRadius);
            writer.WriteByte((byte)bomb.State);
            writer.WriteSingle(bomb.X);
            writer.WriteSingle(bomb.Y);
            writer.WriteSingle(bomb.FlightProgress);
        }

        var bonuses = snapshot.Bonuses.Span;

        WriteCount(ref writer, bonuses.Length);

        foreach (var bonus in bonuses)
        {
            writer.WriteByte((byte)bonus.Type);

            writer.WriteInt32(bonus.Cell.X);
            writer.WriteInt32(bonus.Cell.Y);
        }
    }

    public BomberManMatchSnapshot Deserialize(
        ref SerializationReader reader)
    {
        byte version = reader.ReadByte();

        if (version != FormatVersion)
            throw new InvalidDataException(
                $"Unsupported snapshot format version: {version}.");

        ulong sequence = reader.ReadUInt64();

        int width = reader.ReadInt32();
        int height = reader.ReadInt32();

        if (width <= 0 || height <= 0)
            throw new InvalidDataException("Invalid board dimensions.");

        long expectedCellCount = (long)width * height;

        if (expectedCellCount > reader.Context.MaxCollectionLength ||
            expectedCellCount > int.MaxValue)
        {
            throw new InvalidDataException("Board is too large.");
        }

        int cellCount = ReadCount(
            ref reader,
            (int)expectedCellCount,
            "board cells");

        if (cellCount != expectedCellCount)
            throw new InvalidDataException("Invalid board cell count.");

        var cells = new BoardCellType[cellCount];

        for (int i = 0; i < cells.Length; i++)
        {
            cells[i] = ReadEnum<BoardCellType>(
                ref reader,
                "board cell");
        }

        var phase = ReadEnum<MatchPhase>(
            ref reader,
            "match phase");

        MatchResult? result = null;

        if (reader.ReadBoolean())
        {
            var outcome = ReadEnum<MatchOutcome>(
                ref reader,
                "match outcome");

            int? winner = reader.ReadBoolean()
                ? reader.ReadInt32()
                : null;

            try
            {
                result = new MatchResult(outcome, winner);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException(
                    "Invalid match result.",
                    exception);
            }
        }

        int playerCount = ReadCount(
            ref reader,
            MaximumPlayers,
            "players");

        if (playerCount is < 2 or > MaximumPlayers)
            throw new InvalidDataException("Invalid player count.");

        var players = new PlayerSnapshot[playerCount];

        var playerIds = new HashSet<int>();
        var playerSlots = new HashSet<int>();

        for (int i = 0; i < playerCount; i++)
        {
            int playerId = reader.ReadInt32();
            int playerSlot = reader.ReadInt32();

            float x = reader.ReadSingle();
            float y = reader.ReadSingle();

            var lifeState = ReadEnum<PlayerLifeState>(
                ref reader,
                "player life state");

            float speed = reader.ReadSingle();
            int maxActiveBombs = reader.ReadInt32();
            int blastRadius = reader.ReadInt32();
            bool canThrowBomb = reader.ReadBoolean();
            if (playerId <= 0 ||
                playerSlot is < 0 or > 3 ||
                !playerIds.Add(playerId) ||
                !playerSlots.Add(playerSlot) ||
                !float.IsFinite(x) ||
                !float.IsFinite(y) ||
                !float.IsFinite(speed) ||
                speed <= 0 ||
                maxActiveBombs <= 0 ||
                blastRadius <= 0)
            {
                throw new InvalidDataException(
                    "Invalid player snapshot.");
            }

            players[i] = new PlayerSnapshot(
                playerId,
                playerSlot,
                x,
                y,
                lifeState,
                speed,
                maxActiveBombs,
                blastRadius, canThrowBomb);
        }

        int bombCount = ReadCount(
            ref reader,
            reader.Context.MaxCollectionLength,
            "bombs");

        var bombs = new BombSnapshot[bombCount];

        for (int i = 0; i < bombCount; i++)
        {
            int ownerPlayerId = reader.ReadInt32();

            var cell = new BoardCoordinate(
                reader.ReadInt32(),
                reader.ReadInt32());

            float fuseRemaining = reader.ReadSingle();

            int blastRadius = reader.ReadInt32();

            var state = ReadEnum<BombState>(
                ref reader,
                "bomb state");
            float x = reader.ReadSingle();
            float y = reader.ReadSingle();
            float flightProgress = reader.ReadSingle();
            if (!float.IsFinite(x) ||
                !float.IsFinite(y) ||
                !float.IsFinite(flightProgress) ||
                x < 0 ||
                x > width ||
                y < 0 ||
                y > height ||
                flightProgress < 0 ||
                flightProgress > 1||
                !playerIds.Contains(ownerPlayerId) ||
                !ContainsCell(cell, width, height) ||
                !float.IsFinite(fuseRemaining) ||
                fuseRemaining < 0 ||
                blastRadius <= 0)
            {
                throw new InvalidDataException(
                    "Invalid bomb snapshot.");
            }

            bombs[i] = new BombSnapshot(
                ownerPlayerId,
                cell,
                fuseRemaining,
                blastRadius,
                state,
                x,
                y,
                flightProgress);
        }

        int bonusCount = ReadCount(
            ref reader,
            reader.Context.MaxCollectionLength,
            "bonuses");

        var bonuses = new BonusSnapshot[bonusCount];

        for (int i = 0; i < bonusCount; i++)
        {
            var type = ReadEnum<BonusType>(
                ref reader,
                "bonus type");

            var cell = new BoardCoordinate(
                reader.ReadInt32(),
                reader.ReadInt32());

            if (!ContainsCell(cell, width, height))
                throw new InvalidDataException(
                    "Bonus is outside the board.");

            bonuses[i] = new BonusSnapshot(type, cell);
        }

        return new BomberManMatchSnapshot(
            sequence,
            width,
            height,
            cells,
            phase,
            result,
            players,
            bombs,
            bonuses);
    }

    private static void WriteCount(
        ref SerializationWriter writer,
        int count)
    {
        if (count < 0 ||
            count > writer.Context.MaxCollectionLength)
        {
            throw new InvalidDataException(
                "Collection exceeds the configured limit.");
        }

        writer.WriteInt32(count);
    }

    private static int ReadCount(
        ref SerializationReader reader,
        int maximum,
        string field)
    {
        int count = reader.ReadInt32();

        if (count < 0 || count > maximum)
            throw new InvalidDataException(
                $"Invalid {field} count: {count}.");

        return count;
    }

    private static T ReadEnum<T>(
        ref SerializationReader reader,
        string field)
        where T : struct, Enum
    {
        byte value = reader.ReadByte();

        if (!Enum.IsDefined(typeof(T), value))
            throw new InvalidDataException(
                $"Invalid {field} value: {value}.");

        return (T)Enum.ToObject(typeof(T), value);
    }

    private static bool ContainsCell(
        BoardCoordinate cell,
        int width,
        int height)
    {
        return cell.X >= 0 &&
               cell.Y >= 0 &&
               cell.X < width &&
               cell.Y < height;
    }
}