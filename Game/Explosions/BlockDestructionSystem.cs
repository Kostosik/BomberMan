using Engine.Core.Systems;
using GameProject.Game.Board;

namespace GameProject.Game.Explosions;

public sealed class BlockDestructionSystem : IFixedUpdateSystem
{
    private readonly BoardState _board;
    private readonly ExplosionBatchResult _result;
    private readonly BoardPhysicsMap _physicsMap;
    public BlockDestructionSystem(
        BoardState board,
        ExplosionBatchResult result,
        BoardPhysicsMap physicsMap)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(physicsMap);

        _board = board;
        _result = result;
        _physicsMap = physicsMap;
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        if (!_result.HasExplosions)
            return;

        foreach (var cell in _result.AffectedCells)
        {
            if (_board.TryDestroyBlock(cell))
                _physicsMap.RemoveCellCollider(cell);
        }
    }
}