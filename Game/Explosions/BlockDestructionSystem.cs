using Engine.Core.Systems;
using GameProject.Game.Board;

namespace GameProject.Game.Explosions;

public sealed class BlockDestructionSystem : IFixedUpdateSystem
{
    private readonly BoardState _board;
    private readonly ExplosionBatchResult _result;

    public BlockDestructionSystem(
        BoardState board,
        ExplosionBatchResult result)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(result);

        _board = board;
        _result = result;
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        if (!_result.HasExplosions)
            return;

        foreach (var cell in _result.AffectedCells)
            _board.TryDestroyBlock(cell);
    }
}