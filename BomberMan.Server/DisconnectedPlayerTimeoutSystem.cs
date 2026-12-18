using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Queries;
using GameProject.Game.Bombs;
using GameProject.Game.Match;
using GameProject.Game.Players;
using GameProject.Server.Lobby;

namespace GameProject.Server;

public sealed class DisconnectedPlayerTimeoutSystem : IFixedUpdateSystem
{
    private readonly Query<
        PlayerComponent,
        PlayerMovementComponent,
        BombPlacementRequestComponent,
        BombThrowRequestComponent> _players;

    private readonly MatchState _match;
    private readonly ServerLobby _lobby;
    private readonly Fixed32 _gracePeriod;

    private readonly Dictionary<int, Fixed32> _elapsedByPlayer = new();

    public DisconnectedPlayerTimeoutSystem(
        World world,
        MatchState match,
        ServerLobby lobby,
        Fixed32 gracePeriod)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(lobby);

        if (gracePeriod <= Fixed32.Zero)
            throw new ArgumentOutOfRangeException(nameof(gracePeriod));

        _match = match;
        _lobby = lobby;
        _gracePeriod = gracePeriod;

        _players = world.QueryBuilder()
            .Build<
                PlayerComponent,
                PlayerMovementComponent,
                BombPlacementRequestComponent,
                BombThrowRequestComponent>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        if (_match.Phase != MatchPhase.Running)
            return;

        var delta = context.Time.Delta;

        if (delta <= Fixed32.Zero)
            return;

        foreach (var item in _players)
        {
            ref var player = ref item.First;
            ref var movement = ref item.Second;
            ref var placementRequest = ref item.Third;
            ref var throwRequest = ref item.Fourth;

            int playerId = player.PlayerId;

            if (_lobby.IsPlayerConnected(playerId))
            {
                // Игрок вернулся до истечения таймаута.
                _elapsedByPlayer.Remove(playerId);
                continue;
            }

            // Отключённый игрок не должен продолжать движение
            // или выполнять оставшиеся команды.
            movement.SetDesiredDirection(PlayerDirection.None);
            placementRequest.Consume();
            throwRequest.Consume();

            if (!player.IsAlive)
            {
                _elapsedByPlayer.Remove(playerId);
                continue;
            }

            var elapsed =
                _elapsedByPlayer.GetValueOrDefault(playerId) + delta;

            if (elapsed < _gracePeriod)
            {
                _elapsedByPlayer[playerId] = elapsed;
                continue;
            }

            if (player.Eliminate())
            {
                Console.WriteLine(
                    $"Player disconnected timeout: PlayerId={playerId}");
            }

            _elapsedByPlayer.Remove(playerId);
        }
    }
}