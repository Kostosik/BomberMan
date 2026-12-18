using Engine.Core.Commands;
using Engine.ECS;
using GameProject.Game.Match;
using GameProject.Game.Players;

namespace GameProject.Game.Bombs;

public sealed class PlaceBombCommandHandler :
    ICommandHandler<PlaceBombCommand>
{
    private readonly World _world;
    private readonly MatchState _match;
    public PlaceBombCommandHandler(
        World world,
        MatchState match)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(match);

        _world = world;
        _match = match;
    }

    public void Handle(PlaceBombCommand command)
    {
        if (_match.Phase != MatchPhase.Running)
            return;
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