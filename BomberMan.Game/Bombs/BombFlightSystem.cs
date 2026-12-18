using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Components;
using Engine.ECS.Entities;
using Engine.ECS.Queries;
using GameProject.Game.Board;
using GameProject.Game.Match;
using GameProject.Game.Physics;

namespace GameProject.Game.Bombs;

public sealed class BombFlightSystem : IFixedUpdateSystem
{
    private readonly World _world;
    private readonly BoardState _board;
    private readonly MatchState _match;

    private readonly Query<
        BombComponent,
        BombFlightComponent,
        WorldTransform2D,
        Engine.Physics.Components.Collider2D> _flyingBombs;

    private readonly List<EntityId> _landed = new();
    private readonly List<EntityId> _failed = new();

    public BombFlightSystem(
        World world,
        BoardState board,
        MatchState match)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(match);

        _world = world;
        _board = board;
        _match = match;

        _flyingBombs = world.QueryBuilder()
            .Build<
                BombComponent,
                BombFlightComponent,
                WorldTransform2D,
                Engine.Physics.Components.Collider2D>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        _landed.Clear();
        _failed.Clear();

        if (_match.Phase != MatchPhase.Running)
            return;

        var delta = context.Time.Delta;

        if (delta <= Fixed32.Zero)
            return;

        foreach (var item in _flyingBombs)
        {
            ref var bomb = ref item.First;
            ref var flight = ref item.Second;
            ref var transform = ref item.Third;
            ref var collider = ref item.Fourth;

            flight.Advance(delta);

            transform.Position = flight.CurrentPosition;

            if (!flight.IsComplete)
                continue;

            // Повторно проверяем траекторию перед приземлением.
            // За время полёта на пути могла появиться другая бомба.
            if (!BombThrowTrajectory.TryFindLandingCell(
                    _world,
                    _board,
                    flight.LaunchCell,
                    flight.Direction,
                    flight.MaxDistance,
                    item.Entity,
                    out var landingCell))
            {
                _failed.Add(item.Entity);
                continue;
            }

            transform.Position = ToWorldPosition(landingCell);

            bomb.Land(landingCell);

            // После приземления включаем обычные столкновения бомбы.
            // Владелец может свободно пройти через собственную брошенную бомбу.
            collider.CollisionMask =
                GamePhysicsLayers.BombCollisionMask &
                ~bomb.OwnerCollisionLayer;

            _landed.Add(item.Entity);

            Console.WriteLine(
                $"Thrown bomb landed: PlayerId={bomb.OwnerPlayerId}, " +
                $"Cell={landingCell}");
        }

        // Не меняем состав ECS во время обхода Query.
        foreach (var entity in _landed)
            _world.Remove<BombFlightComponent>(entity);

        foreach (var entity in _failed)
            _world.DestroyEntity(entity);
    }

    private FixedVector2 ToWorldPosition(BoardCoordinate cell)
    {
        return new FixedVector2(
            Fixed32.FromInt(cell.X) +
                Fixed32.FromRatio(1, 2),

            Fixed32.FromInt(_board.Height - cell.Y) -
                Fixed32.FromRatio(1, 2));
    }
}