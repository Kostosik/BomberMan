using Engine.ECS;
using Engine.ECS.Components;
using Engine.ECS.Queries;
using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Bonuses;
using GameProject.Game.Players;

namespace GameProject.Game.Session;

public sealed class BomberManMatchSnapshotCapture
{
    private readonly World _world;

    private readonly ReadOnlyQuery<BombComponent> _bombs;
    private readonly ReadOnlyQuery<BonusComponent> _bonuses;

    public BomberManMatchSnapshotCapture(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        _world = world;

        _bombs = world.QueryBuilder()
            .BuildReadOnly<BombComponent>();

        _bonuses = world.QueryBuilder()
            .BuildReadOnly<BonusComponent>();
    }

    public BomberManMatchSnapshot Capture(
        GameSession session,
        ulong sequence)
    {
        ArgumentNullException.ThrowIfNull(session);

        var board = session.Board;

        var cells = new BoardCellType[
            board.Width * board.Height];

        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                cells[y * board.Width + x] =
                    board.GetCell(new BoardCoordinate(x, y));
            }
        }

        var players = new List<PlayerSnapshot>(
            session.Players.Count);

        foreach (var entry in session.Players.OrderBy(
                     pair => pair.Key))
        {
            int playerId = entry.Key;
            var entity = entry.Value;

            if (!_world.Exists(entity))
            {
                throw new InvalidOperationException(
                    $"Player entity for PlayerId={playerId} does not exist.");
            }

            ref readonly var player =
                ref _world.GetReadOnly<PlayerComponent>(entity);
            ref readonly var abilities =
    ref _world.GetReadOnly<PlayerBombAbilitiesComponent>(entity);
            ref readonly var transform =
                ref _world.GetReadOnly<WorldTransform2D>(entity);

            ref readonly var movement =
                ref _world.GetReadOnly<PlayerMovementComponent>(entity);

            ref readonly var loadout =
                ref _world.GetReadOnly<PlayerBombLoadoutComponent>(entity);

            if (player.PlayerId != playerId)
            {
                throw new InvalidOperationException(
                    $"Player ID mismatch for entity {entity}.");
            }

            var position = transform.Position;

            players.Add(new PlayerSnapshot(
                player.PlayerId,
                player.PlayerSlot,
                position.X.ToFloat(),
                position.Y.ToFloat(),
                player.LifeState,
                movement.Speed.ToFloat(),
                loadout.MaxActiveBombs,
                loadout.BlastRadius, abilities.CanThrowBomb));
        }

        var bombs = new List<BombSnapshot>();

        foreach (var item in _bombs)
        {
            ref readonly var bomb = ref item.Component;

            bombs.Add(new BombSnapshot(
                bomb.OwnerPlayerId,
                bomb.Cell,
                bomb.FuseRemaining.ToFloat(),
                bomb.BlastRadius,
                bomb.State));
        }

        bombs.Sort(static (a, b) =>
        {
            int y = a.Cell.Y.CompareTo(b.Cell.Y);

            if (y != 0)
                return y;

            int x = a.Cell.X.CompareTo(b.Cell.X);

            if (x != 0)
                return x;

            return a.OwnerPlayerId.CompareTo(b.OwnerPlayerId);
        });

        var bonuses = new List<BonusSnapshot>();

        foreach (var item in _bonuses)
        {
            ref readonly var bonus = ref item.Component;

            bonuses.Add(new BonusSnapshot(
                bonus.Type,
                bonus.Cell));
        }

        bonuses.Sort(static (a, b) =>
        {
            int y = a.Cell.Y.CompareTo(b.Cell.Y);

            if (y != 0)
                return y;

            int x = a.Cell.X.CompareTo(b.Cell.X);

            if (x != 0)
                return x;

            return a.Type.CompareTo(b.Type);
        });

        return new BomberManMatchSnapshot(
            sequence,
            board.Width,
            board.Height,
            cells,
            session.Match.Phase,
            session.Match.Result,
            players.ToArray(),
            bombs.ToArray(),
            bonuses.ToArray());
    }
}