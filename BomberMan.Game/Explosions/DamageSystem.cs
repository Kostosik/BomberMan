using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Components;
using Engine.ECS.Queries;
using GameProject.Game.Players;

namespace GameProject.Game.Explosions;

public sealed class DamageSystem : IFixedUpdateSystem
{
    private readonly int _boardHeight;
    private readonly ExplosionBatchResult _result;

    private readonly Query<PlayerComponent, WorldTransform2D> _players;

    public DamageSystem(
        World world,
        int boardHeight,
        ExplosionBatchResult result)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(result);

        if (boardHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(boardHeight));

        _boardHeight = boardHeight;
        _result = result;

        _players = world.QueryBuilder()
            .Build<PlayerComponent, WorldTransform2D>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        if (!_result.HasExplosions)
            return;

        foreach (var item in _players)
        {
            ref var player = ref item.First;
            ref var transform = ref item.Second;

            if (!player.IsAlive)
                continue;

            foreach (var cell in _result.AffectedCells)
            {
                if (!PlayerCollisionShape.OverlapsCell(
                    transform.Position,
                    cell,
                    _boardHeight))
                {
                    continue;
                }

                player.Eliminate();
                break;
            }
        }
    }
}