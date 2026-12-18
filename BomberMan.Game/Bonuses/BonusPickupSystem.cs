using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Components;
using Engine.ECS.Entities;
using Engine.ECS.Queries;
using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Match;
using GameProject.Game.Players;

namespace GameProject.Game.Bonuses;

public sealed class BonusPickupSystem : IFixedUpdateSystem
{
    private const int MaximumActiveBombs = 5;
    private const int MaximumBlastRadius = 6;

    private readonly World _world;
    private readonly MatchState _match;
    private readonly int _boardHeight;

    private readonly Query<
        PlayerComponent,
        PlayerBombLoadoutComponent,
        PlayerBombAbilitiesComponent,
        WorldTransform2D> _players;

    private readonly ReadOnlyQuery<BonusComponent> _bonuses;

    private readonly List<EntityId> _collectedBonuses = new();
    private readonly List<BonusCandidate> _availableBonuses = new();

    private readonly HashSet<EntityId> _collectedBonusSet = new();

    public BonusPickupSystem(
        World world,
        MatchState match,
        int boardHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(match);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(boardHeight);

        _world = world;
        _match = match;
        _boardHeight = boardHeight;

        _players = world.QueryBuilder()
            .Build<
                PlayerComponent,
                PlayerBombLoadoutComponent,
                PlayerBombAbilitiesComponent,
                WorldTransform2D>();

        _bonuses = world.QueryBuilder()
            .BuildReadOnly<BonusComponent>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        if (_match.Phase != MatchPhase.Running)
            return;

        _collectedBonuses.Clear();
        _collectedBonusSet.Clear();
        _availableBonuses.Clear();

        // Сначала делаем стабильный снимок доступных бонусов.
        // Не выполняем вложенные обходы ECS-запросов.
        foreach (var bonusItem in _bonuses)
        {
            ref readonly var bonus = ref bonusItem.Component;

            _availableBonuses.Add(new BonusCandidate(
                bonusItem.Entity,
                bonus.Type,
                bonus.Cell));
        }

        _availableBonuses.Sort(static (left, right) =>
        {
            int comparison = left.Cell.Y.CompareTo(right.Cell.Y);

            if (comparison != 0)
                return comparison;

            comparison = left.Cell.X.CompareTo(right.Cell.X);

            if (comparison != 0)
                return comparison;

            return left.Type.CompareTo(right.Type);
        });

        // Каждый игрок проверяется один раз.
        foreach (var playerItem in _players)
        {
            ref var player = ref playerItem.First;
            ref var loadout = ref playerItem.Second;
            ref var abilities = ref playerItem.Third;
            ref var transform = ref playerItem.Fourth;

            if (!player.IsAlive)
                continue;

            foreach (var bonus in _availableBonuses)
            {
                // Другой игрок уже забрал этот бонус.
                if (_collectedBonusSet.Contains(bonus.Entity))
                    continue;

                if (!PlayerCollisionShape.OverlapsCell(
                        transform.Position,
                        bonus.Cell,
                        _boardHeight))
                {
                    continue;
                }

                // Если игрок уже имеет этот бонус или достиг лимита,
                // он не забирает предмет. Проверку продолжит другой игрок.
                if (!TryApplyBonus(
                        bonus.Type,
                        ref loadout,
                        ref abilities))
                {
                    continue;
                }

                _collectedBonusSet.Add(bonus.Entity);
                _collectedBonuses.Add(bonus.Entity);
            }
        }

        // Удаляем сущности только после завершения обхода ECS.
        foreach (var entity in _collectedBonuses)
            _world.DestroyEntity(entity);
    }

    private static bool TryApplyBonus(
        BonusType type,
        ref PlayerBombLoadoutComponent loadout,
        ref PlayerBombAbilitiesComponent abilities)
    {
        return type switch
        {
            BonusType.BombCapacity =>
                loadout.TryIncreaseMaxActiveBombs(
                    1,
                    MaximumActiveBombs),

            BonusType.BlastRadius =>
                loadout.TryIncreaseBlastRadius(
                    1,
                    MaximumBlastRadius),

            BonusType.BombThrow =>
                abilities.TryEnableThrowing(),

            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }

    private readonly record struct BonusCandidate(
    EntityId Entity,
    BonusType Type,
    BoardCoordinate Cell);
}