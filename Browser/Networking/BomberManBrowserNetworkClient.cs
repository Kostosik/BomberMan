using Engine.Networking.Connections;
using Engine.Networking.Packets;
using Engine.Networking.Sessions;
using Engine.Networking.Transport;
using Engine.Serialization.Binary;
using GameProject.Game.Explosions;
using GameProject.Game.Networking;
using GameProject.Game.Players;
using GameProject.Game.Session;

namespace GameProject.Browser.Networking;

internal sealed class BomberManBrowserNetworkClient : IDisposable
{
    private readonly NetworkSession _session;
    private readonly ConnectionId _connectionId;
    private readonly BomberManLobbySnapshotSerializer
    _lobbySnapshotSerializer = new();
    private readonly BomberManMatchSnapshotSerializer _snapshotSerializer = new();

    private readonly SerializationContext _serializationContext =
        SerializationContext.Default;
    public string ConnectionStatus { get; private set; } = "Connecting";

    public string? ConnectionFailureReason { get; private set; }

    public BomberManLobbySnapshot? LatestLobbySnapshot { get; private set; }

    private ulong _lastLobbySequence;
    private bool _disposed;

    public bool IsConnected { get; private set; }

    public int? PlayerId { get; private set; }

    private readonly BomberManExplosionEventSerializer
    _explosionEventSerializer = new();

    private readonly Queue<BomberManExplosionEvent>
        _pendingExplosionEvents = new();

    private ulong _lastExplosionEventSequence;

    public BomberManMatchSnapshot? LatestSnapshot { get; private set; }

    public BomberManBrowserNetworkClient(Uri endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        _session = new NetworkSession(new WebSocketTransport());

        _session.ConnectionConnected += OnConnected;
        _session.ConnectionDisconnected += OnDisconnected;
        _session.ConnectionFailed += OnConnectionFailed;
        _session.PacketReceived += OnPacketReceived;

        _session.Start();

        try
        {
            var connection = _session.Connect(
                new NetworkEndpoint(endpoint));

            _connectionId = connection.Id;
        }
        catch
        {
            _session.Dispose();
            throw;
        }
    }

    public bool TryDequeueExplosionEvent(
    out BomberManExplosionEvent explosionEvent)
    {
        if (_pendingExplosionEvents.TryDequeue(out var next))
        {
            explosionEvent = next;
            return true;
        }

        explosionEvent = null!;
        return false;
    }

    public void Update()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _session.Update();
    }

    public bool RequestStartMatch()
    {
        return SendPacket(
            BomberManPacketIds.StartMatch,
            ReadOnlyMemory<byte>.Empty);
    }

    public bool SendDirection(PlayerDirection direction)
    {
        if (!Enum.IsDefined(direction))
            throw new ArgumentOutOfRangeException(nameof(direction));

        byte[] payload = [(byte)direction];

        return SendPacket(
            BomberManPacketIds.MoveDirection,
            payload);
    }

    public bool SendPlaceBomb()
    {
        return SendPacket(
            BomberManPacketIds.PlaceBomb,
            ReadOnlyMemory<byte>.Empty);
    }

    private bool SendPacket(
        ushort packetId,
        ReadOnlyMemory<byte> payload)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!IsConnected)
            return false;

        return _session.Send(
            _connectionId,
            new NetworkPacket(
                new PacketId(packetId),
                NetworkChannel.Reliable,
                payload));
    }

    private void OnConnected(NetworkConnection connection)
    {
        if (connection.Id != _connectionId)
            return;

        IsConnected = true;
        ConnectionStatus = "Connected";
        ConnectionFailureReason = null;

        Console.WriteLine("Connected to BomberMan server.");
    }

    private void OnDisconnected(NetworkConnection connection)
    {
        if (connection.Id != _connectionId)
            return;

        IsConnected = false;

        if (ConnectionFailureReason is null)
            ConnectionStatus = "Disconnected";

        Console.WriteLine("Disconnected from BomberMan server.");
    }

    private void OnConnectionFailed(
        NetworkConnection connection,
        NetworkConnectionFailureReason reason)
    {
        if (connection.Id != _connectionId)
            return;

        IsConnected = false;
        ConnectionStatus = "Connection failed";
        ConnectionFailureReason = reason.ToString();

        Console.WriteLine(
            $"BomberMan connection failed: {reason}");
    }

    public bool SendThrowBomb()
    {
        return SendPacket(
            BomberManPacketIds.ThrowBomb,
            ReadOnlyMemory<byte>.Empty);
    }

    private void OnPacketReceived(
        ConnectionId connection,
        NetworkPacket packet)
    {
        if (connection != _connectionId)
            return;

        try
        {
            switch (packet.Id.Value)
            {
                case BomberManPacketIds.LobbyState:
                    ReadLobbySnapshot(packet.Payload);
                    break;
                case BomberManPacketIds.PlayerAssigned:
                    ReadPlayerAssignment(packet.Payload);
                    break;

                case BomberManPacketIds.MatchSnapshot:
                    ReadMatchSnapshot(packet.Payload);
                    break;
                case BomberManPacketIds.ExplosionEvent:
                    ReadExplosionEvent(packet.Payload);
                    break;
            }
        }
        catch (InvalidDataException exception)
        {
            Console.WriteLine(
                $"Invalid server packet: {exception.Message}");
        }
    }

    private void ReadLobbySnapshot(
    ReadOnlyMemory<byte> payload)
    {
        var snapshot = BinarySerializer.Deserialize(
            payload.Span,
            _lobbySnapshotSerializer,
            _serializationContext);

        if (LatestLobbySnapshot is not null &&
            snapshot.Sequence <= _lastLobbySequence)
        {
            return;
        }

        _lastLobbySequence = snapshot.Sequence;
        LatestLobbySnapshot = snapshot;
    }

    private void ReadExplosionEvent(
    ReadOnlyMemory<byte> payload)
    {
        var explosionEvent = BinarySerializer.Deserialize(
            payload.Span,
            _explosionEventSerializer,
            _serializationContext);

        // Защита от повторной обработки старого события.
        if (explosionEvent.Sequence <= _lastExplosionEventSequence)
            return;

        _lastExplosionEventSequence = explosionEvent.Sequence;

        _pendingExplosionEvents.Enqueue(explosionEvent);
    }

    private void ReadPlayerAssignment(
        ReadOnlyMemory<byte> payload)
    {
        var reader = new SerializationReader(
            payload.Span,
            _serializationContext);

        int playerId = reader.ReadInt32();

        if (!reader.IsAtEnd || playerId <= 0)
            throw new InvalidDataException(
                "Invalid PlayerAssigned packet.");

        PlayerId = playerId;

        Console.WriteLine(
            $"Assigned PlayerId={PlayerId}");
    }

    private void ReadMatchSnapshot(
        ReadOnlyMemory<byte> payload)
    {
        var snapshot = BinarySerializer.Deserialize(
            payload.Span,
            _snapshotSerializer,
            _serializationContext);

        if (LatestSnapshot is not null &&
            snapshot.Sequence <= LatestSnapshot.Sequence)
        {
            return;
        }

        bool isInitialSnapshot = LatestSnapshot is null;

        LatestSnapshot = snapshot;

        if (isInitialSnapshot)
        {
            Console.WriteLine(
                $"Initial match snapshot received. Players={snapshot.Players.Length}");
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        ConnectionStatus = "Stopped";
        _disposed = true;
        _pendingExplosionEvents.Clear();
        _session.ConnectionConnected -= OnConnected;
        _session.ConnectionDisconnected -= OnDisconnected;
        _session.ConnectionFailed -= OnConnectionFailed;
        _session.PacketReceived -= OnPacketReceived;

        _session.Dispose();
    }
}