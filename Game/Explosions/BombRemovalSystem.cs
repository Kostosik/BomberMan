using Engine.Core.Systems;
using Engine.ECS;
using GameProject.Game.Explosions;

namespace GameProject.Game.Explosions;

public sealed class BombRemovalSystem : IFixedUpdateSystem
{
    private readonly World _world;
    private readonly ExplosionBatchResult _result;

    public BombRemovalSystem(
        World world,
        ExplosionBatchResult result)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(result);

        _world = world;
        _result = result;
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        foreach (var bomb in _result.DetonatedBombs)
            _world.DestroyEntity(bomb);
    }
}