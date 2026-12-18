using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Bonuses;
using GameProject.Game.Match;
using GameProject.Game.Players;

namespace GameProject.Game.Session;

public sealed class BomberManMatchSnapshot
{
    private readonly BoardCellType[] _boardCells;
    private readonly PlayerSnapshot[] _players;
    private readonly BombSnapshot[] _bombs;
    private readonly BonusSnapshot[] _bonuses;

    public ulong Sequence { get; }

    public int BoardWidth { get; }
    public int BoardHeight { get; }

    public ReadOnlyMemory<BoardCellType> BoardCells =>
        _boardCells;

    public MatchPhase Phase { get; }
    public MatchResult? Result { get; }

    public ReadOnlyMemory<PlayerSnapshot> Players =>
        _players;

    public ReadOnlyMemory<BombSnapshot> Bombs =>
        _bombs;

    public ReadOnlyMemory<BonusSnapshot> Bonuses =>
        _bonuses;

    public BomberManMatchSnapshot(
        ulong sequence,
        int boardWidth,
        int boardHeight,
        BoardCellType[] boardCells,
        MatchPhase phase,
        MatchResult? result,
        PlayerSnapshot[] players,
        BombSnapshot[] bombs,
        BonusSnapshot[] bonuses)
    {
        ArgumentNullException.ThrowIfNull(boardCells);
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(bombs);
        ArgumentNullException.ThrowIfNull(bonuses);

        if (boardWidth <= 0 || boardHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(boardWidth));

        if (boardCells.Length != checked(boardWidth * boardHeight))
            throw new ArgumentException("Invalid board cell count.");

        Sequence = sequence;

        BoardWidth = boardWidth;
        BoardHeight = boardHeight;
        _boardCells = (BoardCellType[])boardCells.Clone();

        Phase = phase;
        Result = result;

        _players = (PlayerSnapshot[])players.Clone();
        _bombs = (BombSnapshot[])bombs.Clone();
        _bonuses = (BonusSnapshot[])bonuses.Clone();
    }
}

public readonly record struct PlayerSnapshot(
    int PlayerId,
    int PlayerSlot,
    float X,
    float Y,
    PlayerLifeState LifeState,
    float MovementSpeed,
    int MaxActiveBombs,
    int BlastRadius, bool CanThrowBomb);

public readonly record struct BombSnapshot(
    int OwnerPlayerId,
    BoardCoordinate Cell,
    float FuseRemaining,
    int BlastRadius,
    BombState State,
    float X,
    float Y,
    float FlightProgress);

public readonly record struct BonusSnapshot(
    BonusType Type,
    BoardCoordinate Cell);