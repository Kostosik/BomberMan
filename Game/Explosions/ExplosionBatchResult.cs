using System.Collections.ObjectModel;
using Engine.ECS.Entities;
using GameProject.Game.Board;

namespace GameProject.Game.Explosions;

public sealed class ExplosionBatchResult
{
    private readonly List<BoardCoordinate> _affectedCells = new();
    private readonly HashSet<BoardCoordinate> _uniqueCells = new();

    private readonly List<EntityId> _detonatedBombs = new();
    private readonly HashSet<EntityId> _uniqueBombs = new();

    private readonly ReadOnlyCollection<BoardCoordinate> _affectedCellsView;
    private readonly ReadOnlyCollection<EntityId> _detonatedBombsView;

    public IReadOnlyList<BoardCoordinate> AffectedCells =>
        _affectedCellsView;

    public IReadOnlyList<EntityId> DetonatedBombs =>
        _detonatedBombsView;

    public bool HasExplosions => _detonatedBombs.Count > 0;

    public ExplosionBatchResult()
    {
        _affectedCellsView = _affectedCells.AsReadOnly();
        _detonatedBombsView = _detonatedBombs.AsReadOnly();
    }

    internal void Clear()
    {
        _affectedCells.Clear();
        _uniqueCells.Clear();

        _detonatedBombs.Clear();
        _uniqueBombs.Clear();
    }

    internal void AddCell(BoardCoordinate cell)
    {
        if (_uniqueCells.Add(cell))
            _affectedCells.Add(cell);
    }

    internal void AddDetonatedBomb(EntityId entity)
    {
        if (_uniqueBombs.Add(entity))
            _detonatedBombs.Add(entity);
    }
}