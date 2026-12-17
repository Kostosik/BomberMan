using GameProject.Game.Board;

namespace GameProject.Game.Match;

public readonly record struct MatchParticipant(
    int PlayerId,
    BoardCoordinate SpawnPoint);