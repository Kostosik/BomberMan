using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Queries;
using GameProject.Game.Match;

namespace GameProject.Game.Bombs;

public sealed class BombFuseSystem : IFixedUpdateSystem
{
    private readonly Query<BombComponent> _bombs;
    private readonly MatchState _match;
    public BombFuseSystem(
        World world,
        MatchState match)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(match);

        _match = match;

        _bombs = world.QueryBuilder()
            .Build<BombComponent>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        if (_match.Phase != MatchPhase.Running)
            return;
        var delta = context.Time.Delta;

        if (delta <= Engine.Core.Math.Fixed32.Zero)
            return;

        foreach (var item in _bombs)
        {
            ref var bomb = ref item.Component;

            if (bomb.State != BombState.Armed)
                continue;

            bomb.AdvanceFuse(delta);
        }
    }
}