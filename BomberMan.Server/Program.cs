using Engine.Hosting.Server;
using Engine.Hosting.Server.WebSockets;
using Engine.Networking.Sessions;
using Engine.Networking.Transport;
using GameProject.Server;

// NetworkSession владеет переданным ему транспортом.
var transport = new WebSocketTransport();
using var networkSession = new NetworkSession(transport);

var builder = WebApplication.CreateBuilder(args);

// По умолчанию сервер слушает только localhost.
// При запуске в Docker адрес можно переопределить через ASPNETCORE_URLS.
builder.WebHost.UseUrls(
    Environment.GetEnvironmentVariable("ASPNETCORE_URLS")
    ?? "http://127.0.0.1:8080");

await using var app = builder.Build();

// WebSocket endpoint для браузерных клиентов.
app.UseWebSocketTransport(
    "/network",
    transport,
    options =>
    {
        // Текущий локальный браузерный сервер serve.ps1
        // по умолчанию использует порт 8090.
        options.AllowedOrigins.Add("http://localhost:8090");
        options.AllowedOrigins.Add("http://127.0.0.1:8090");
    });

// События сетевого уровня.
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

// WebSocketTransport принимает WebSocket через Kestrel.
// Собственный TCP listener у NetworkSession не требуется.
networkSession.Start();

Console.WriteLine("Starting BomberMan server...");

await app.StartAsync();

try
{
    // Kestrel работает одновременно с серверным игровым циклом.
    await DedicatedServerHost.RunAsync(
        runtime => new BomberManServerGame(
            runtime,
            networkSession),
        cancellationToken: app.Lifetime.ApplicationStopping);
}
finally
{
    // Сначала останавливаем HTTP/WebSocket pipeline.
    // NetworkSession освободит транспорт после завершения приложения.
    await app.StopAsync();
}