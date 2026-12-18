using Engine.Hosting.Server;
using Engine.Hosting.Server.WebSockets;
using Engine.Networking.Sessions;
using Engine.Networking.Transport;

namespace GameProject.Server;

internal static class Program
{
    public static async Task Main(string[] args)
    {
        var transport = new WebSocketTransport();
        using var networkSession = new NetworkSession(transport);

        var builder = WebApplication.CreateBuilder(args);

        builder.WebHost.UseUrls(
            Environment.GetEnvironmentVariable("ASPNETCORE_URLS")
            ?? "http://127.0.0.1:8080");

        await using var app = builder.Build();

        app.UseWebSocketTransport(
            "/network",
            transport,
            options =>
            {
                options.AllowedOrigins.Add("http://localhost:8090");
                options.AllowedOrigins.Add("http://127.0.0.1:8090");
            });

        networkSession.ConnectionAccepted += connection =>
        {
            Console.WriteLine(
                $"Client connected: {connection.Id}");
        };

        networkSession.ConnectionDisconnected += connection =>
        {
            Console.WriteLine(
                $"Client disconnected: {connection.Id}");
        };

        networkSession.PacketReceived += (connection, packet) =>
        {
            Console.WriteLine(
                $"Packet received: Id={packet.Id}, " +
                $"Size={packet.Payload.Length}, " +
                $"Connection={connection}");
        };

        networkSession.Start();

        Console.WriteLine("Starting BomberMan server...");

        await app.StartAsync();

        try
        {
            await DedicatedServerHost.RunAsync(
                runtime => new BomberManServerGame(
                    runtime,
                    networkSession),
                cancellationToken: app.Lifetime.ApplicationStopping);
        }
        finally
        {
            await app.StopAsync();
        }
    }
}