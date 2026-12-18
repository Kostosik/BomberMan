using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Components;
using GameProject.Game.Board;
using GameProject.Game.Explosions;

namespace GameProject.Game.Bonuses;

public sealed class BonusDropSystem : IFixedUpdateSystem
{
    private const int DropChancePercent = 35;

    private const int BombWeight = 40;
    private const int BlastRadiusWeight = 40;
    private const int BombThrowWeight = 20;

    private readonly World _world;
    private readonly BoardState _board;
    private readonly ExplosionBatchResult _result;
    private readonly BonusDropRandomState _random;

    private readonly List<BoardCoordinate> _candidateBlocks = new();

    public BonusDropSystem(
        World world,
        BoardState board,
        ExplosionBatchResult result,
        BonusDropRandomState random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(random);

        _world = world;
        _board = board;
        _result = result;
        _random = random;
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        if (!_result.HasExplosions)
            return;

        _candidateBlocks.Clear();

        // Получаем только те клетки, в которых до разрушения
        // действительно находились ящики.
        foreach (var cell in _result.AffectedCells)
        {
            if (_board.GetCell(cell) == BoardCellType.Destructible)
                _candidateBlocks.Add(cell);
        }

        // Стабильный порядок случайных бросков.
        _candidateBlocks.Sort(static (left, right) =>
        {
            int comparison = left.Y.CompareTo(right.Y);

            if (comparison != 0)
                return comparison;

            return left.X.CompareTo(right.X);
        });

        foreach (var cell in _candidateBlocks)
        {
            if (_random.NextInt(0, 100) >= DropChancePercent)
                continue;

            var bonusType = RollBonusType();

            SpawnBonus(bonusType, cell);
        }
    }

    private BonusType RollBonusType()
    {
        int roll = _random.NextInt(0, 100);

        if (roll < BombWeight)
            return BonusType.BombCapacity;

        if (roll < BombWeight + BlastRadiusWeight)
            return BonusType.BlastRadius;

        return BonusType.BombThrow;
    }

    private void SpawnBonus(
        BonusType type,
        BoardCoordinate cell)
    {
        var entity = _world.CreateEntity();

        var position = new FixedVector2(
            Fixed32.FromInt(cell.X) +
                Fixed32.FromRatio(1, 2),

            Fixed32.FromInt(_board.Height - cell.Y) -
                Fixed32.FromRatio(1, 2));

        _world.Add(
            entity,
            new BonusComponent(type, cell));

        _world.Add(
            entity,
            new WorldTransform2D(position));
    }
}