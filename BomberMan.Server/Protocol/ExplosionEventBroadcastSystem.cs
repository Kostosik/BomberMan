using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Entities;
using Engine.ECS.Queries;
using Engine.Networking.Connections;
using Engine.Networking.Packets;
using Engine.Networking.Sessions;
using Engine.Serialization.Binary;
using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Explosions;
using GameProject.Game.Networking;

namespace GameProject.Server.Protocol;

internal sealed class ExplosionEventBroadcastSystem : IFixedUpdateSystem
{
    private readonly NetworkSession _networkSession;
    private readonly BoardState _board;
    private readonly ExplosionBatchResult _result;
    private readonly MatchReplicationSequence _replicationSequence;
    private readonly ReadOnlyQuery<BombComponent> _bombQuery;

    private readonly HashSet<EntityId> _detonatedBombIds = new();
    private readonly List<BoardCoordinate> _detonationCells = new();

    private readonly BomberManExplosionEventSerializer _serializer = new();

    private readonly SerializationContext _serializationContext =
        SerializationContext.Default;


    public ExplosionEventBroadcastSystem(
        NetworkSession networkSession,
        World world,
        BoardState board,
        ExplosionBatchResult result, MatchReplicationSequence replicationSequence)
    {
        ArgumentNullException.ThrowIfNull(networkSession);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(replicationSequence);

        _replicationSequence = replicationSequence;
        _networkSession = networkSession;
        _board = board;
        _result = result;

        _bombQuery = world.QueryBuilder()
            .BuildReadOnly<BombComponent>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        if (!_result.HasExplosions)
            return;

        var connections = _networkSession.Connections
            .Where(connection =>
                connection.State == NetworkConnectionState.Connected)
            .ToArray();

        if (connections.Length == 0)
            return;

        _detonatedBombIds.Clear();

        foreach (var bomb in _result.DetonatedBombs)
            _detonatedBombIds.Add(bomb);

        _detonationCells.Clear();

        // Взорвавшиеся бомбы ещё существуют:
        // система выполняется до DamageSystem и BombRemovalSystem.
        foreach (var item in _bombQuery)
        {
            if (!_detonatedBombIds.Contains(item.Entity))
                continue;

            ref readonly var bomb = ref item.Component;

            _detonationCells.Add(bomb.Cell);
        }

        if (_detonationCells.Count != _result.DetonatedBombs.Count)
        {
            throw new InvalidOperationException(
                "Could not resolve all detonated bomb positions.");
        }

        // Стабильный порядок координат в сетевом событии.
        _detonationCells.Sort(static (left, right) =>
        {
            int comparison = left.Y.CompareTo(right.Y);

            if (comparison != 0)
                return comparison;

            return left.X.CompareTo(right.X);
        });

        var destroyedBlocks = new List<BoardCoordinate>();

        // BlockDestructionSystem ещё не изменил BoardState.
        foreach (var cell in _result.AffectedCells)
        {
            if (_board.GetCell(cell) == BoardCellType.Destructible)
                destroyedBlocks.Add(cell);
        }

        var explosionEvent = new BomberManExplosionEvent(
            _replicationSequence.Next(),
            _board.Width,
            _board.Height,
            _result.AffectedCells.ToArray(),
            destroyedBlocks.ToArray(),
            _detonationCells.ToArray());

        var payload = BinarySerializer.Serialize(
            explosionEvent,
            _serializer,
            _serializationContext);

        var packet = new NetworkPacket(
            new PacketId(BomberManPacketIds.ExplosionEvent),
            NetworkChannel.Reliable,
            payload);

        foreach (var connection in connections)
        {
            _networkSession.Send(
                connection.Id,
                packet);
        }
    }
}