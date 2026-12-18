using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Components;
using Engine.ECS.Entities;
using Engine.ECS.Queries;
using GameProject.Game.Bombs;
using GameProject.Game.Match;
using GameProject.Game.Players;

namespace GameProject.Game.Bonuses;

public sealed class BonusPickupSystem : IFixedUpdateSystem
{
    private const int MaximumActiveBombs = 5;
    private const int MaximumBlastRadius = 6;

    private static readonly Fixed32 SpeedIncrease =
        Fixed32.FromRatio(1, 2);

    private static readonly Fixed32 MaximumMovementSpeed =
        Fixed32.FromInt(6);

    private readonly World _world;
    private readonly MatchState _match;
    private readonly int _boardHeight;

    private readonly Query<
        PlayerComponent,
        PlayerBombLoadoutComponent,
        PlayerMovementComponent,
        WorldTransform2D> _players;

    private readonly ReadOnlyQuery<BonusComponent> _bonuses;

    private readonly List<EntityId> _collectedBonuses = new();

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
                PlayerMovementComponent,
                WorldTransform2D>();

        _bonuses = world.QueryBuilder()
            .BuildReadOnly<BonusComponent>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        if (_match.Phase != MatchPhase.Running)
            return;

        _collectedBonuses.Clear();

        foreach (var bonusItem in _bonuses)
        {
            ref readonly var bonus = ref bonusItem.Component;

            foreach (var playerItem in _players)
            {
                ref var player = ref playerItem.First;
                ref var loadout = ref playerItem.Second;
                ref var movement = ref playerItem.Third;
                ref var transform = ref playerItem.Fourth;

                if (!player.IsAlive)
                    continue;

                if (!PlayerCollisionShape.OverlapsCell(
                    transform.Position,
                    bonus.Cell,
                    _boardHeight))
                {
                    continue;
                }

                if (!TryApplyBonus(
                    bonus.Type,
                    ref loadout,
                    ref movement))
                {
                    // Характеристика уже достигла максимума.
                    // Бонус остаётся доступным другим игрокам.
                    continue;
                }

                _collectedBonuses.Add(bonusItem.Entity);
                break;
            }
        }

        // Структурные изменения ECS выполняем после обхода запросов.
        foreach (var entity in _collectedBonuses)
            _world.DestroyEntity(entity);
    }

    private static bool TryApplyBonus(
        BonusType type,
        ref PlayerBombLoadoutComponent loadout,
        ref PlayerMovementComponent movement)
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

            BonusType.MovementSpeed =>
                movement.TryIncreaseSpeed(
                    SpeedIncrease,
                    MaximumMovementSpeed),

            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }
}