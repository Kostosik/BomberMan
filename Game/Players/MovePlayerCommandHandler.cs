using Engine.Core.Commands;
using Engine.ECS;
using GameProject.Game.Players;

namespace GameProject.Game.Players;

public sealed class MovePlayerCommandHandler :
    ICommandHandler<MovePlayerCommand>
{
    private readonly World _world;

    public MovePlayerCommandHandler(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
    }

    public void Handle(MovePlayerCommand command)
    {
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
            movement.DesiredDirection = command.Direction;

            return;
        }
    }
}