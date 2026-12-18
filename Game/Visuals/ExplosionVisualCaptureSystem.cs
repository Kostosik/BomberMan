
using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Entities;
using Engine.ECS.Queries;
using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Explosions;

namespace GameProject.Game.Visuals;

public sealed class ExplosionVisualCaptureSystem : IFixedUpdateSystem
{
    private readonly BoardState _board;
    private readonly ExplosionBatchResult _result;
    private readonly ExplosionVisualState _visualState;
    private readonly float _tileSize;

    private readonly ReadOnlyQuery<BombComponent> _bombQuery;

    private readonly HashSet<EntityId> _detonatedBombIds = new();
    private readonly List<BoardCoordinate> _detonationCells = new();
    private readonly HashSet<BoardCoordinate> _destroyedBlocks = new();

    public ExplosionVisualCaptureSystem(
        World world,
        BoardState board,
        ExplosionBatchResult result,
        ExplosionVisualState visualState,
        float tileSize)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(visualState);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tileSize);

        _board = board;
        _result = result;
        _visualState = visualState;
        _tileSize = tileSize;

        _bombQuery = world.QueryBuilder()
            .BuildReadOnly<BombComponent>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        if (!_result.HasExplosions)
            return;

        _detonatedBombIds.Clear();

        foreach (var bombEntity in _result.DetonatedBombs)
            _detonatedBombIds.Add(bombEntity);

        _detonationCells.Clear();

        // BombRemovalSystem ещё не удалил взорвавшиеся бомбы.
        // Поэтому мы можем получить их исходные координаты.
        foreach (var item in _bombQuery)
        {
            if (!_detonatedBombIds.Contains(item.Entity))
                continue;

            ref readonly var bomb = ref item.Component;
            _detonationCells.Add(bomb.Cell);
        }

        _destroyedBlocks.Clear();

        // BlockDestructionSystem ещё не изменил BoardState.
        foreach (var cell in _result.AffectedCells)
        {
            if (_board.GetCell(cell) == BoardCellType.Destructible)
                _destroyedBlocks.Add(cell);
        }

        _visualState.CaptureExplosion(
            _result.AffectedCells,
            _destroyedBlocks,
            _detonationCells,
            _board.Height,
            _tileSize);
    }
}
