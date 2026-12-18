using Engine.Core.Commands;
using Engine.ECS;
using GameProject.Game.Match;
using GameProject.Game.Players;

namespace GameProject.Game.Bombs;

public sealed class ThrowBombCommandHandler
    : ICommandHandler<ThrowBombCommand>
{
    private readonly World _world;
    private readonly MatchState _match;

    public ThrowBombCommandHandler(
        World world,
        MatchState match)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(match);

        _world = world;
        _match = match;
    }

    public void Handle(ThrowBombCommand command)
    {
        if (_match.Phase != MatchPhase.Running)
            return;

        foreach (var item in
                 _world.Query<PlayerComponent, BombThrowRequestComponent>())
        {
            ref var player = ref item.First;
            ref var request = ref item.Second;

            if (player.PlayerId != command.PlayerId ||
                !player.IsAlive)
            {
                continue;
            }

            ref readonly var abilities =
                ref _world.GetReadOnly<PlayerBombAbilitiesComponent>(
                    item.Entity);

            if (!abilities.CanThrowBomb)
                return;

            ref readonly var movement =
                ref _world.GetReadOnly<PlayerMovementComponent>(
                    item.Entity);

            request.Request(movement.FacingDirection);

            return;
        }
    }
}