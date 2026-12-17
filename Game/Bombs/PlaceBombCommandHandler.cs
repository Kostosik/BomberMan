using Engine.Core.Commands;
using Engine.ECS;
using GameProject.Game.Players;

namespace GameProject.Game.Bombs;

public sealed class PlaceBombCommandHandler :
    ICommandHandler<PlaceBombCommand>
{
    private readonly World _world;

    public PlaceBombCommandHandler(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
    }

    public void Handle(PlaceBombCommand command)
    {
        foreach (var item in
                 _world.Query<PlayerComponent, BombPlacementRequestComponent>())
        {
            ref var player = ref item.First;

            if (player.PlayerId != command.PlayerId ||
                !player.IsAlive)
            {
                continue;
            }

            ref var request = ref item.Second;
            request.Request();

            return;
        }
    }
}