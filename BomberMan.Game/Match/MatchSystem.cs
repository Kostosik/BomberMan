using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Queries;
using GameProject.Game.Players;

namespace GameProject.Game.Match;

public sealed class MatchSystem : IFixedUpdateSystem
{
    private readonly MatchState _match;
    private readonly HashSet<int> _participantIds = new();

    private readonly ReadOnlyQuery<PlayerComponent> _players;

    public MatchSystem(
        World world,
        MatchState match)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(match);

        _match = match;

        foreach (var participant in match.Participants)
            _participantIds.Add(participant.PlayerId);

        _players = world.QueryBuilder()
            .BuildReadOnly<PlayerComponent>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        if (_match.Phase != MatchPhase.Running)
            return;

        int aliveCount = 0;
        int lastAlivePlayerId = 0;
        bool hasPendingReconnect = false;

        foreach (var item in _players)
        {
            ref readonly var player = ref item.Component;

            if (!_participantIds.Contains(player.PlayerId))
                continue;

            if (!player.IsAlive)
                continue;

            if (player.IsAwaitingReconnect)
            {
                hasPendingReconnect = true;
                continue;
            }

            aliveCount++;
            lastAlivePlayerId = player.PlayerId;
        }

        // Пока хотя бы один живой игрок ожидает переподключения,
        // матч не должен определять победителя.
        if (hasPendingReconnect)
            return;

        if (aliveCount == 0)
        {
            _match.Finish(MatchResult.Draw());
        }
        else if (aliveCount == 1)
        {
            _match.Finish(
                MatchResult.Victory(lastAlivePlayerId));
        }
    }
}