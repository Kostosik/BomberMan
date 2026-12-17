using System.Collections.ObjectModel;
using Engine.Core.Math;
using Engine.ECS;
using Engine.ECS.Entities;
using GameProject.Game.Board;
using GameProject.Game.Match;
using GameProject.Game.Players;

namespace GameProject.Game.Session;

public sealed class GameSession
{
    private readonly Dictionary<int, EntityId> _players = new();

    private readonly ReadOnlyDictionary<int, EntityId> _readOnlyPlayers;

    public BoardDefinition BoardDefinition { get; }

    public BoardState Board { get; }

    public MatchState Match { get; }

    public IReadOnlyDictionary<int, EntityId> Players =>
        _readOnlyPlayers;

    public GameSession(
        World ecsWorld,
        IReadOnlyList<int> playerIds,
        Fixed32 movementSpeed)
    {
        ArgumentNullException.ThrowIfNull(ecsWorld);
        ArgumentNullException.ThrowIfNull(playerIds);

        if (playerIds.Count is < 2 or > 4)
            throw new ArgumentException(
                "A match requires two to four players.",
                nameof(playerIds));

        if (movementSpeed <= Fixed32.Zero)
            throw new ArgumentOutOfRangeException(nameof(movementSpeed));

        if (playerIds.Any(id => id <= 0) ||
            playerIds.Distinct().Count() != playerIds.Count)
        {
            throw new ArgumentException(
                "Player IDs must be positive and unique.",
                nameof(playerIds));
        }

        BoardDefinition = BoardFactory.CreateDefaultDefinition();
        Board = BoardFactory.CreateState(BoardDefinition);
        Match = new MatchState(BoardDefinition);

        _readOnlyPlayers =
            new ReadOnlyDictionary<int, EntityId>(_players);

        for (int i = 0; i < playerIds.Count; i++)
        {
            int playerId = playerIds[i];

            if (!Match.TryAddParticipant(playerId))
            {
                throw new InvalidOperationException(
                    $"Could not add player {playerId} to the match.");
            }

            var participant =
                Match.Participants[Match.Participants.Length - 1];

            var entity = PlayerFactory.Create(
                ecsWorld,
                BoardDefinition,
                participant,
                i,
                movementSpeed);

            _players.Add(playerId, entity);
        }
    }

    public void BeginPreparing()
    {
        Match.BeginPreparing();
    }

    public void Start()
    {
        Match.Start();
    }

    public bool TryGetPlayer(
        int playerId,
        out EntityId entity)
    {
        return _players.TryGetValue(playerId, out entity);
    }
}