using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Components;
using Engine.ECS.Queries;
using Engine.Physics.Components;
using Engine.Physics.Materials;
using Engine.Physics.Shapes;
using GameProject.Game.Board;
using GameProject.Game.Match;
using GameProject.Game.Physics;
using GameProject.Game.Players;

namespace GameProject.Game.Bombs;

public sealed class BombPlacementSystem : IFixedUpdateSystem
{
    private readonly World _world;
    private readonly BoardState _board;
    private readonly MatchState _match;
    private readonly Fixed32 _fuseDuration;

    private readonly Query<
        PlayerComponent,
        BombPlacementRequestComponent,
        PlayerBombLoadoutComponent,
        WorldTransform2D> _players;

    private readonly ReadOnlyQuery<BombComponent> _bombs;

    private readonly List<PendingPlacement> _pending = new();

    public BombPlacementSystem(
        World world,
        BoardState board,
        MatchState match,
        Fixed32 fuseDuration)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(match);

        if (fuseDuration <= Fixed32.Zero)
            throw new ArgumentOutOfRangeException(nameof(fuseDuration));

        _world = world;
        _board = board;
        _match = match;
        _fuseDuration = fuseDuration;

        _players = world.QueryBuilder()
            .Build<
                PlayerComponent,
                BombPlacementRequestComponent,
                PlayerBombLoadoutComponent,
                WorldTransform2D>();

        _bombs = world.QueryBuilder()
            .BuildReadOnly<BombComponent>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        _pending.Clear();

        if (_match.Phase != MatchPhase.Running)
            return;

        foreach (var item in _players)
        {
            ref var player = ref item.First;
            ref var request = ref item.Second;
            ref var loadout = ref item.Third;
            ref var transform = ref item.Fourth;

            if (!request.IsPending)
                continue;

            request.Consume();

            if (!player.IsAlive)
                continue;

            var cell = ToBoardCoordinate(transform.Position);

            _pending.Add(new PendingPlacement(
                player.PlayerId,
                cell,
                loadout.MaxActiveBombs,
                loadout.BlastRadius,
                GamePhysicsLayers.GetPlayerLayer(player.PlayerSlot)));
        }

        foreach (var placement in _pending)
            TryPlace(placement);
    }

    private void TryPlace(PendingPlacement placement)
    {
        if (!_board.Contains(placement.Cell))
            return;

        if (_board.GetCell(placement.Cell) != BoardCellType.Empty)
            return;

        if (HasBombAt(placement.Cell))
            return;

        if (CountPlayerBombs(placement.PlayerId) >=
            placement.MaxActiveBombs)
        {
            return;
        }

        var worldPosition = new FixedVector2(
            Fixed32.FromInt(placement.Cell.X) +
                Fixed32.FromRatio(1, 2),

            Fixed32.FromInt(
                _board.Height - placement.Cell.Y) -
                Fixed32.FromRatio(1, 2));

        var entity = _world.CreateEntity();

        _world.Add(
            entity,
            new BombComponent(
                placement.PlayerId,
                placement.OwnerCollisionLayer,
                placement.Cell,
                _fuseDuration,
                placement.BlastRadius));

        _world.Add(
            entity,
            new WorldTransform2D(worldPosition));

        _world.Add(
            entity,
            PhysicsBody2D.Static());

        var collider = new Collider2D(
            new AabbShape2D(FixedVector2.One));

        collider.CollisionLayer = GamePhysicsLayers.Bomb;

        collider.CollisionMask =
            GamePhysicsLayers.BombCollisionMask &
            ~placement.OwnerCollisionLayer;

        collider.Material = new PhysicsMaterial2D(
            Fixed32.Zero,
            Fixed32.Zero);

        _world.Add(entity, collider);
    }

    private bool HasBombAt(BoardCoordinate cell)
    {
        foreach (var item in _bombs)
        {
            if (item.Component.Cell == cell)
                return true;
        }

        return false;
    }

    private int CountPlayerBombs(int playerId)
    {
        int count = 0;

        foreach (var item in _bombs)
        {
            if (item.Component.OwnerPlayerId == playerId)
                count++;
        }

        return count;
    }

    private BoardCoordinate ToBoardCoordinate(FixedVector2 position)
    {
        int worldX = position.X.FloorToInt();
        int worldY = position.Y.FloorToInt();

        return new BoardCoordinate(
            worldX,
            _board.Height - 1 - worldY);
    }

    private readonly record struct PendingPlacement(
        int PlayerId,
        BoardCoordinate Cell,
        int MaxActiveBombs,
        int BlastRadius, uint OwnerCollisionLayer);
}