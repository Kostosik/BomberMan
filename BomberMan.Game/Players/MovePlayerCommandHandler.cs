using Engine.Core.Commands;
using Engine.ECS;
using GameProject.Game.Match;
using GameProject.Game.Players;

namespace GameProject.Game.Players;

public sealed class MovePlayerCommandHandler :
    ICommandHandler<MovePlayerCommand>
{
    private readonly World _world;
    private readonly MatchState _match;
    public MovePlayerCommandHandler(
        World world,
        MatchState match)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(match);

        _world = world;
        _match = match;
    }

    public void Handle(MovePlayerCommand command)
    {
        if (_match.Phase != MatchPhase.Running)
            return;
        foreach (var item in
                 _world.Query<PlayerComponent, PlayerMovementComponent>())
        {
            ref var player = ref item.First;

            if (player.PlayerId != command.PlayerId ||
                !player.IsAlive)
            {
                continue;
            }

            ref var movement = ref item.Second;
            movement.SetDesiredDirection(command.Direction);

            return;
        }
    }
}