using Engine.Hosting.Server;
using Engine.Hosting.Server.WebSockets;
using Engine.Networking.Connections;
using Engine.Networking.Packets;
using Engine.Networking.Sessions;
using Engine.Networking.Transport;
using Engine.Serialization.Binary;
using GameProject.Game.Board;
using GameProject.Game.Networking;
using GameProject.Server.Lobby;
using GameProject.Server.Protocol;
using Microsoft.AspNetCore.StaticFiles;

namespace GameProject.Server;

internal static class Program
{
    private static async Task Main(string[] args)
    {
        var transport = new WebSocketTransport();
        using var networkSession = new NetworkSession(transport);

        var boardDefinition = BoardFactory.CreateDefaultDefinition();

        var lobby = new ServerLobby(
            boardDefinition.SpawnPoints.Length);

        var lobbySerializer = new BomberManLobbySnapshotSerializer();

        var serializationContext = SerializationContext.Default;

        ulong lobbySequence = 0;

        void BroadcastLobbyState()
        {
            var snapshot = new BomberManLobbySnapshot(
                checked(++lobbySequence),
                lobby.MaxPlayers,
                lobby.IsRosterLocked,
                lobby.GetPlayers());

            var payload = BinarySerializer.Serialize(
                snapshot,
                lobbySerializer,
                serializationContext);

            var packet = new NetworkPacket(
                new PacketId(BomberManPacketIds.LobbyState),
                NetworkChannel.Reliable,
                payload);

            var connections = networkSession.Connections
                .Where(connection =>
                    connection.State == NetworkConnectionState.Connected)
                .ToArray();

            foreach (var connection in connections)
            {
                networkSession.Send(
                    connection.Id,
                    packet);
            }

            Console.WriteLine(
                $"Lobby updated: Players={lobby.ConnectedPlayerCount}/" +
                $"{lobby.MaxPlayers}, Locked={lobby.IsRosterLocked}");
        }

        void SendJoinRejected(
    ConnectionId connection,
    string reason,
    bool clearReconnectToken)
        {
            var writer = new SerializationWriter(serializationContext);

            writer.WriteBoolean(clearReconnectToken);
            writer.WriteString(reason);

            var packet = new NetworkPacket(
                new PacketId(BomberManPacketIds.JoinRejected),
                NetworkChannel.Reliable,
                writer.WrittenMemory);

            networkSession.Send(connection, packet);
        }

        void HandleJoinRequest(
            ConnectionId connection,
            NetworkPacket packet)
        {
            if (packet.Id.Value != BomberManPacketIds.JoinRequest)
                return;

            string reconnectToken;

            try
            {
                var reader = new SerializationReader(
                    packet.Payload.Span,
                    serializationContext);

                reconnectToken = reader.ReadString() ?? string.Empty;

                if (!reader.IsAtEnd)
                    throw new InvalidDataException("Unexpected join request data.");
            }
            catch (InvalidDataException)
            {
                SendJoinRejected(
                    connection,
                    "Malformed join request.",
                    clearReconnectToken: true);

                return;
            }

            if (!lobby.TryJoin(
                    connection,
                    reconnectToken,
                    out int playerId,
                    out string issuedToken,
                    out string rejectionReason,
                    out bool clearReconnectToken))
            {
                Console.WriteLine(
                    $"Join rejected: Connection={connection}, Reason={rejectionReason}");

                SendJoinRejected(
                    connection,
                    rejectionReason,
                    clearReconnectToken);

                return;
            }

            var writer = new SerializationWriter(serializationContext);

            writer.WriteInt32(playerId);
            writer.WriteString(issuedToken);

            var assignmentPacket = new NetworkPacket(
                new PacketId(BomberManPacketIds.PlayerAssigned),
                NetworkChannel.Reliable,
                writer.WrittenMemory);

            if (!networkSession.Send(connection, assignmentPacket))
            {
                networkSession.Disconnect(connection);
                return;
            }

            Console.WriteLine(
                $"Player assigned: PlayerId={playerId}, ConnectionId={connection}");

            BroadcastLobbyState();
        }

        // Общий sequence существует на протяжении всего процесса.
        var replicationSequence = new MatchReplicationSequence();

        // Активный токен текущего матча.
        // Используется для досрочной остановки, если отключились все игроки.
        CancellationTokenSource? activeMatchCancellation = null;

        var builder = WebApplication.CreateBuilder(args);

        builder.WebHost.UseUrls(
            Environment.GetEnvironmentVariable("ASPNETCORE_URLS")
            ?? "http://127.0.0.1:8080");

        await using var app = builder.Build();

        app.UseDefaultFiles();

        var contentTypeProvider =
            new FileExtensionContentTypeProvider();

        contentTypeProvider.Mappings[".dll"] =
            "application/octet-stream";

        contentTypeProvider.Mappings[".pdb"] =
            "application/octet-stream";

        contentTypeProvider.Mappings[".dat"] =
            "application/octet-stream";

        app.UseStaticFiles(new StaticFileOptions
        {
            ContentTypeProvider = contentTypeProvider
        });

        var allowedOrigins = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase)
{
    "http://localhost:8090",
    "http://127.0.0.1:8090",
    "http://localhost:8080",
    "http://127.0.0.1:8080"
};

        var configuredOrigins =
            Environment.GetEnvironmentVariable(
                "BOMBERMAN_ALLOWED_ORIGINS");

        if (!string.IsNullOrWhiteSpace(configuredOrigins))
        {
            foreach (var origin in configuredOrigins.Split(
                         ';',
                         StringSplitOptions.RemoveEmptyEntries |
                         StringSplitOptions.TrimEntries))
            {
                allowedOrigins.Add(origin);
            }
        }

        app.UseWebSocketTransport(
            "/network",
            transport,
            options =>
            {
                foreach (var origin in allowedOrigins)
                    options.AllowedOrigins.Add(origin);
            });

        // ------------------------------------------------------------
        // Подключения работают на протяжении всей жизни сервера.
        // ------------------------------------------------------------

        networkSession.ConnectionAccepted += connection =>
        {
            Console.WriteLine(
                $"Connection accepted, awaiting JoinRequest: {connection.Id}");
        };

        networkSession.ConnectionDisconnected += connection =>
        {
            if (!lobby.TryLeave(
                    connection.Id,
                    out int playerId))
            {
                return;
            }

            Console.WriteLine(
                $"Player left: PlayerId={playerId}, " +
                $"ConnectionId={connection.Id}, " +
                $"Connected={lobby.ConnectedPlayerCount}/{lobby.MaxPlayers}");
            BroadcastLobbyState();
            // Если все игроки отключились во время матча,
            // текущую симуляцию больше нет смысла поддерживать.
            if (lobby.IsRosterLocked &&
                lobby.ConnectedPlayerCount == 0)
            {
                Console.WriteLine(
                    "All match players disconnected. Waiting for reconnect grace period.");
            }
        };
        networkSession.PacketReceived += HandleJoinRequest;
        networkSession.Start();

        await app.StartAsync();

        Console.WriteLine("BomberMan lobby is waiting for players.");
        Console.WriteLine("WebSocket endpoint: ws://localhost:8080/network");

        // ------------------------------------------------------------
        // Цикл последовательных матчей.
        // ------------------------------------------------------------

        try
        {
            while (!app.Lifetime.ApplicationStopping.IsCancellationRequested)
            {
                var matchStart = new TaskCompletionSource<int[]>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

                // Обработчик активен только в Lobby.
                Action<ConnectionId, NetworkPacket> lobbyPacketHandler =
                    (connection, packet) =>
                    {
                        if (packet.Id.Value != LobbyPacketIds.StartMatch)
                            return;

                        if (!packet.Payload.IsEmpty)
                        {
                            Console.WriteLine(
                                "StartMatch packet must have an empty payload.");

                            return;
                        }

                        if (!lobby.TryGetPlayerId(
                                connection,
                                out int requestingPlayerId))
                        {
                            Console.WriteLine(
                                $"StartMatch rejected: unassigned connection {connection}");

                            return;
                        }

                        if (!lobby.TryLockRoster(out int[] playerIds))
                        {
                            Console.WriteLine(
                                "StartMatch rejected: not enough players or lobby already locked. " +
                                $"Players={lobby.PlayerCount}/{lobby.MaxPlayers}");
                            BroadcastLobbyState();
                            return;
                        }

                        Console.WriteLine(
                            $"Match start requested by PlayerId={requestingPlayerId}. " +
                            $"Roster=[{string.Join(", ", playerIds)}]");
                        BroadcastLobbyState();

                        matchStart.TrySetResult(playerIds);
                    };

                networkSession.PacketReceived += lobbyPacketHandler;

                using var lobbyPumpCancellation =
                    CancellationTokenSource.CreateLinkedTokenSource(
                        app.Lifetime.ApplicationStopping);

                var lobbyPump = RunLobbyNetworkPumpAsync(
                    networkSession,
                    lobbyPumpCancellation.Token);

                int[]? playerIds = null;

                try
                {
                    // Ожидаем запрос начала матча или остановку сервера.
                    var completed = await Task.WhenAny(
                        matchStart.Task,
                        lobbyPump);

                    if (completed == lobbyPump)
                    {
                        await lobbyPump;
                        break;
                    }

                    playerIds = await matchStart.Task;
                }
                finally
                {
                    // NetworkSession должен обслуживаться только одним циклом.
                    lobbyPumpCancellation.Cancel();

                    try
                    {
                        await lobbyPump;
                    }
                    finally
                    {
                        networkSession.PacketReceived -= lobbyPacketHandler;
                    }
                }

                if (playerIds is null ||
                    app.Lifetime.ApplicationStopping.IsCancellationRequested)
                {
                    break;
                }

                // ----------------------------------------------------
                // Запуск одного матча.
                // ----------------------------------------------------

                using var matchCancellation =
                    CancellationTokenSource.CreateLinkedTokenSource(
                        app.Lifetime.ApplicationStopping);

                activeMatchCancellation = matchCancellation;

                try
                {
                    Console.WriteLine(
                        $"Starting match with {playerIds.Length} players.");

                    await DedicatedServerHost.RunAsync(
                        runtime => new BomberManServerGame(
                            runtime,
                            networkSession,
                            playerIds,
                            lobby,
                            matchCancellation,
                            replicationSequence),
                        cancellationToken: matchCancellation.Token);
                }
                finally
                {
                    if (ReferenceEquals(
                            activeMatchCancellation,
                            matchCancellation))
                    {
                        activeMatchCancellation = null;
                    }
                }

                if (app.Lifetime.ApplicationStopping.IsCancellationRequested)
                    break;

                // ----------------------------------------------------
                // Подготовка к следующему матчу.
                // ----------------------------------------------------

                lobby.ResetAfterMatch();
                BroadcastLobbyState();
                Console.WriteLine(
                    "Lobby reopened. " +
                    $"Connected players={lobby.ConnectedPlayerCount}/{lobby.MaxPlayers}");
            }
        }
        finally
        {
            activeMatchCancellation?.Cancel();

            await app.StopAsync();
        }
    }

    private static async Task RunLobbyNetworkPumpAsync(
        NetworkSession networkSession,
        CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(
            TimeSpan.FromMilliseconds(5));

        try
        {
            while (await timer.WaitForNextTickAsync(
                       cancellationToken))
            {
                networkSession.Update();
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Нормальная остановка Lobby network pump.
        }
    }
}