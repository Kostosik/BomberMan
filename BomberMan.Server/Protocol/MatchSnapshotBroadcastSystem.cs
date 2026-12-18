using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.Networking.Connections;
using Engine.Networking.Packets;
using Engine.Networking.Sessions;
using Engine.Serialization.Binary;
using GameProject.Game.Match;
using GameProject.Game.Session;

namespace GameProject.Server.Protocol;

internal sealed class MatchSnapshotBroadcastSystem : IFixedUpdateSystem
{
    private static readonly Fixed32 SnapshotInterval =
        Fixed32.FromRatio(1, 20);
    private readonly MatchReplicationSequence _replicationSequence;
    private readonly NetworkSession _networkSession;
    private readonly GameSession _gameSession;
    private readonly BomberManMatchSnapshotCapture _capture;

    private readonly BomberManMatchSnapshotSerializer _serializer = new();

    private readonly SerializationContext _serializationContext =
        SerializationContext.Default;

    private Fixed32 _elapsed;

    public MatchSnapshotBroadcastSystem(
        NetworkSession networkSession,
        GameSession gameSession,
        BomberManMatchSnapshotCapture capture, MatchReplicationSequence replicationSequence)
    {
        ArgumentNullException.ThrowIfNull(networkSession);
        ArgumentNullException.ThrowIfNull(gameSession);
        ArgumentNullException.ThrowIfNull(capture);
        ArgumentNullException.ThrowIfNull(replicationSequence);

        _replicationSequence = replicationSequence;
        _networkSession = networkSession;
        _gameSession = gameSession;
        _capture = capture;
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        var connections = _networkSession.Connections
            .Where(connection =>
                connection.State == NetworkConnectionState.Connected)
            .ToArray();

        if (connections.Length == 0)
            return;

        _elapsed += context.Time.Delta;

        if (_elapsed < SnapshotInterval)
            return;

        // Не отправляем несколько устаревших снимков подряд,
        // если один из fixed update занял больше обычного.
        while (_elapsed >= SnapshotInterval)
            _elapsed -= SnapshotInterval;

        var snapshot = _capture.Capture(
            _gameSession,
            _replicationSequence.Next());

        var payload = BinarySerializer.Serialize(
            snapshot,
            _serializer,
            _serializationContext);

        var packet = new NetworkPacket(
            new PacketId(SnapshotPacketIds.MatchSnapshot),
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