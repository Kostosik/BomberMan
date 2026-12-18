using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Entities;
using Engine.ECS.Queries;
using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Match;

namespace GameProject.Game.Explosions;

public sealed class ExplosionSystem : IFixedUpdateSystem
{
    private static readonly BoardCoordinate[] Directions =
    [
        new(0, -1), // Up
        new(0, 1),  // Down
        new(-1, 0), // Left
        new(1, 0)   // Right
    ];

    private readonly BoardState _board;
    private readonly ReadOnlyQuery<BombComponent> _bombQuery;
    private readonly ExplosionBatchResult _result;
    private readonly MatchState _match;
    private readonly List<BombSnapshot> _bombs = new();

    private readonly Dictionary<BoardCoordinate, int> _bombsByCell = new();

    private readonly Queue<int> _detonationQueue = new();

    private readonly HashSet<int> _queuedBombs = new();
    private readonly HashSet<int> _processedBombs = new();

    public ExplosionSystem(
        World world,
        BoardState board,
        ExplosionBatchResult result,
        MatchState match)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(match);

        _board = board;
        _result = result;
        _match = match;

        _bombQuery = world.QueryBuilder()
            .BuildReadOnly<BombComponent>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        // Очищаем результат даже тогда, когда матч уже завершён.
        // Следующие системы не должны обработать старый взрыв повторно.
        _result.Clear();

        if (_match.Phase != MatchPhase.Running)
            return;

        CollectBombs();

        if (_bombs.Count == 0)
            return;

        BuildBombCellIndex();

        _detonationQueue.Clear();
        _queuedBombs.Clear();
        _processedBombs.Clear();

        // Начинаем с бомб, у которых истёк таймер.
        for (int i = 0; i < _bombs.Count; i++)
        {
            if (_bombs[i].State == BombState.DetonationPending)
                EnqueueDetonation(i);
        }

        // Обрабатываем цепные реакции до полного завершения.
        while (_detonationQueue.Count > 0)
        {
            int bombIndex = _detonationQueue.Dequeue();

            if (!_processedBombs.Add(bombIndex))
                continue;

            ProcessBomb(_bombs[bombIndex]);
        }
    }

    private void CollectBombs()
    {
        _bombs.Clear();

        foreach (var item in _bombQuery)
        {
            ref readonly var bomb = ref item.Component;
            if (bomb.State == BombState.Flying)
                continue;
            if (!_board.Contains(bomb.Cell))
            {
                throw new InvalidOperationException(
                    $"Bomb at invalid cell {bomb.Cell}.");
            }

            _bombs.Add(new BombSnapshot(
                item.Entity,
                bomb.Cell,
                bomb.OwnerPlayerId,
                bomb.BlastRadius,
                bomb.State));
        }

        // Порядок обработки не должен зависеть от порядка ECS Query.
        _bombs.Sort(static (left, right) =>
        {
            int comparison = left.Cell.Y.CompareTo(right.Cell.Y);

            if (comparison != 0)
                return comparison;

            comparison = left.Cell.X.CompareTo(right.Cell.X);

            if (comparison != 0)
                return comparison;

            comparison = left.OwnerPlayerId.CompareTo(right.OwnerPlayerId);

            if (comparison != 0)
                return comparison;

            comparison = left.Entity.Index.CompareTo(right.Entity.Index);

            if (comparison != 0)
                return comparison;

            return left.Entity.Generation.CompareTo(right.Entity.Generation);
        });
    }

    private void BuildBombCellIndex()
    {
        _bombsByCell.Clear();

        for (int i = 0; i < _bombs.Count; i++)
        {
            var bomb = _bombs[i];

            if (_board.GetCell(bomb.Cell) != BoardCellType.Empty)
            {
                throw new InvalidOperationException(
                    $"Bomb at non-empty board cell {bomb.Cell}.");
            }

            if (!_bombsByCell.TryAdd(bomb.Cell, i))
            {
                throw new InvalidOperationException(
                    $"Multiple bombs occupy cell {bomb.Cell}.");
            }
        }
    }

    private void EnqueueDetonation(int bombIndex)
    {
        if (_queuedBombs.Add(bombIndex))
            _detonationQueue.Enqueue(bombIndex);
    }

    private void ProcessBomb(BombSnapshot bomb)
    {
        _result.AddDetonatedBomb(bomb.Entity);

        // Собственная клетка бомбы также входит во взрыв.
        _result.AddCell(bomb.Cell);

        foreach (var direction in Directions)
            PropagateRay(bomb, direction);
    }

    private void PropagateRay(
        BombSnapshot bomb,
        BoardCoordinate direction)
    {
        for (int distance = 1;
             distance <= bomb.BlastRadius;
             distance++)
        {
            var cell = new BoardCoordinate(
                bomb.Cell.X + direction.X * distance,
                bomb.Cell.Y + direction.Y * distance);

            if (!_board.Contains(cell))
                break;

            var cellType = _board.GetCell(cell);

            // Сплошная стена не входит в область взрыва.
            if (cellType == BoardCellType.Solid)
                break;

            // Пустая или разрушаемая клетка входит в область взрыва.
            _result.AddCell(cell);

            // Попавшая под взрыв бомба запускается немедленно.
            if (_bombsByCell.TryGetValue(cell, out int hitBombIndex))
                EnqueueDetonation(hitBombIndex);

            // Разрушаемый блок входит во взрыв, но останавливает луч.
            if (cellType == BoardCellType.Destructible)
                break;
        }
    }

    private readonly record struct BombSnapshot(
        EntityId Entity,
        BoardCoordinate Cell,
        int OwnerPlayerId,
        int BlastRadius,
        BombState State);
}