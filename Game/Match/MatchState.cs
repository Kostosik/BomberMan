using Engine.Core.Determinism;
using GameProject.Game.Board;

namespace GameProject.Game.Match;

public sealed class MatchState : IDeterministicState
{
    private readonly BoardCoordinate[] _spawnPoints;
    private readonly MatchParticipant[] _participants;

    private int _participantCount;

    public MatchPhase Phase { get; private set; } =
        MatchPhase.WaitingForPlayers;

    public MatchResult? Result { get; private set; }

    public int MaxPlayers => _spawnPoints.Length;

    public ReadOnlySpan<MatchParticipant> Participants =>
        _participants.AsSpan(0, _participantCount);

    public MatchState(BoardDefinition boardDefinition)
    {
        ArgumentNullException.ThrowIfNull(boardDefinition);

        _spawnPoints = boardDefinition.SpawnPoints.ToArray();

        if (_spawnPoints.Length is < 2 or > 4)
            throw new ArgumentException(
                "MVP matches support from two to four players.",
                nameof(boardDefinition));

        _participants = new MatchParticipant[_spawnPoints.Length];
    }

    public bool TryAddParticipant(int playerId)
    {
        if (Phase != MatchPhase.WaitingForPlayers ||
            playerId <= 0 ||
            _participantCount >= MaxPlayers)
        {
            return false;
        }

        for (int i = 0; i < _participantCount; i++)
        {
            if (_participants[i].PlayerId == playerId)
                return false;
        }

        _participants[_participantCount] = new MatchParticipant(
            playerId,
            _spawnPoints[_participantCount]);

        _participantCount++;

        return true;
    }

    public void BeginPreparing()
    {
        if (Phase != MatchPhase.WaitingForPlayers)
            throw new InvalidOperationException(
                "Match is not waiting for players.");

        if (_participantCount < 2)
            throw new InvalidOperationException(
                "At least two players are required.");

        Phase = MatchPhase.Preparing;
    }

    public void Start()
    {
        if (Phase != MatchPhase.Preparing)
            throw new InvalidOperationException(
                "Match is not preparing.");

        Phase = MatchPhase.Running;
    }

    public void Finish(MatchResult result)
    {
        if (Phase != MatchPhase.Running)
            throw new InvalidOperationException(
                "Only a running match can finish.");

        if (result.Outcome == MatchOutcome.Victory)
        {
            bool winnerExists = false;

            for (int i = 0; i < _participantCount; i++)
            {
                if (_participants[i].PlayerId ==
                    result.WinnerPlayerId)
                {
                    winnerExists = true;
                    break;
                }
            }

            if (!winnerExists)
                throw new ArgumentException(
                    "Winner must be a match participant.",
                    nameof(result));
        }

        Result = result;
        Phase = MatchPhase.Finished;
    }

    public void AddToHash(ref DeterministicStateHasher hasher)
    {
        hasher.AddByte((byte)Phase);

        hasher.AddInt32(_spawnPoints.Length);

        foreach (var spawnPoint in _spawnPoints)
        {
            hasher.AddInt32(spawnPoint.X);
            hasher.AddInt32(spawnPoint.Y);
        }

        hasher.AddInt32(_participantCount);

        for (int i = 0; i < _participantCount; i++)
        {
            var participant = _participants[i];

            hasher.AddInt32(participant.PlayerId);
            hasher.AddInt32(participant.SpawnPoint.X);
            hasher.AddInt32(participant.SpawnPoint.Y);
        }

        hasher.AddBool(Result.HasValue);

        if (Result.HasValue)
        {
            hasher.AddByte((byte)Result.Value.Outcome);
            hasher.AddBool(Result.Value.WinnerPlayerId.HasValue);

            if (Result.Value.WinnerPlayerId.HasValue)
                hasher.AddInt32(Result.Value.WinnerPlayerId.Value);
        }
    }
}