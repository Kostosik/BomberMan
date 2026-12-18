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

        var matchStart = new TaskCompletionSource<int[]>(
            TaskCreationOptions.RunContinuationsAsynchronously);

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

        networkSession.ConnectionAccepted += connection =>
        {
            if (!lobby.TryJoin(
                    connection.Id,
                    out int playerId))
            {
                Console.WriteLine(
                    $"Lobby full or locked. Rejecting {connection.Id}");

                networkSession.Disconnect(connection.Id);
                return;
            }

            var writer = new SerializationWriter();
            writer.WriteInt32(playerId);

            var assignmentPacket = new NetworkPacket(
                new PacketId(BomberManPacketIds.PlayerAssigned),
                NetworkChannel.Reliable,
                writer.WrittenMemory);

            if (!networkSession.Send(connection.Id, assignmentPacket))
            {
                Console.WriteLine(
                    $"Failed to send PlayerAssigned to {connection.Id}");
            }
        };

        networkSession.ConnectionDisconnected += connection =>
        {
            if (lobby.TryLeave(
                    connection.Id,
                    out int playerId))
            {
                Console.WriteLine(
                    $"Player left: PlayerId={playerId}, " +
                    $"ConnectionId={connection.Id}, " +
                    $"Connected={lobby.ConnectedPlayerCount}/{lobby.MaxPlayers}");
            }
        };

        Action<ConnectionId, NetworkPacket> lobbyPacketHandler =
            (connection, packet) =>
            {
            if (packet.Id.Value != LobbyPacketIds.StartMatch)
            {
                Console.WriteLine(
                    $"Unknown lobby packet: Id={packet.Id.Value}");

                return;
            }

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
                    $"StartMatch rejected: not enough players or lobby already locked. " +
                    $"Players={lobby.PlayerCount}/{lobby.MaxPlayers}");

                return;
            }

            Console.WriteLine(
                $"Match start requested by PlayerId={requestingPlayerId}. " +
                $"Roster=[{string.Join(", ", playerIds)}]");

            matchStart.TrySetResult(playerIds);
        };
        networkSession.PacketReceived += lobbyPacketHandler;
        networkSession.Start();

        await app.StartAsync();

        Console.WriteLine("BomberMan lobby is waiting for players.");
        Console.WriteLine("WebSocket endpoint: ws://localhost:8080/network");

        // Пока матч не начался, NetworkSession обслуживается
        // отдельным сетевым циклом.
        using var lobbyPumpCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                app.Lifetime.ApplicationStopping);

        var lobbyPump = RunLobbyNetworkPumpAsync(
            networkSession,
            lobbyPumpCancellation.Token);

        try
        {
            // Ждём либо запрос начала матча, либо остановку сервера.
            var completed = await Task.WhenAny(
                matchStart.Task,
                lobbyPump);

            if (completed == lobbyPump)
            {
                await lobbyPump;
                return;
            }

            var playerIds = await matchStart.Task;

            // Останавливаем Lobby network pump.
            // Он должен завершиться до передачи NetworkSession игровому циклу.
            lobbyPumpCancellation.Cancel();
            await lobbyPump;

            networkSession.PacketReceived -= lobbyPacketHandler;

            Console.WriteLine(
                $"Lobby locked. Starting match with {playerIds.Length} players.");

            await DedicatedServerHost.RunAsync(
                runtime => new BomberManServerGame(
                    runtime,
                    networkSession,
                    playerIds,
                    lobby),
                cancellationToken: app.Lifetime.ApplicationStopping);
        }
        finally
        {
            lobbyPumpCancellation.Cancel();

            try
            {
                await lobbyPump;
            }
            finally
            {
                await app.StopAsync();
            }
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