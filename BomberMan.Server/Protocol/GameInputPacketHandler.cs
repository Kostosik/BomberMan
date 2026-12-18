using Engine.Networking.Connections;
using Engine.Networking.Packets;
using Engine.Simulations;
using GameProject.Game.Bombs;
using GameProject.Game.Players;
using GameProject.Server.Lobby;

namespace GameProject.Server.Protocol;

internal sealed class GameInputPacketHandler
{
    private readonly ServerLobby _lobby;
    private readonly Simulation _simulation;

    public GameInputPacketHandler(
        ServerLobby lobby,
        Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(lobby);
        ArgumentNullException.ThrowIfNull(simulation);

        _lobby = lobby;
        _simulation = simulation;
    }

    public void Handle(
        ConnectionId connection,
        NetworkPacket packet)
    {
        if (packet.Id.Value is not (
        GameInputPacketIds.MoveDirection or
        GameInputPacketIds.PlaceBomb or
        GameInputPacketIds.ThrowBomb))
        {
            return;
        }
        // Игрок определяется сервером по подключению.
        // PlayerId от клиента никогда не принимается.
        if (!_lobby.TryGetPlayerId(
                connection,
                out int playerId))
        {
            Console.WriteLine(
                $"Input rejected: unassigned connection {connection}");

            return;
        }

        switch (packet.Id.Value)
        {
            case GameInputPacketIds.MoveDirection:
                HandleMove(playerId, packet.Payload);
                break;

            case GameInputPacketIds.PlaceBomb:
                HandlePlaceBomb(playerId, packet.Payload);
                break;
            case GameInputPacketIds.ThrowBomb:
                HandleThrowBomb(playerId, packet.Payload);
                break;
            default:
                Console.WriteLine(
                    $"Unknown game packet: Id={packet.Id.Value}");

                break;
        }
    }

    private void HandleThrowBomb(
    int playerId,
    ReadOnlyMemory<byte> payload)
    {
        if (!payload.IsEmpty)
        {
            Console.WriteLine(
                $"ThrowBomb rejected: invalid payload for PlayerId={playerId}");

            return;
        }

        _simulation.Submit(
            new ThrowBombCommand(playerId));

        Console.WriteLine(
            $"ThrowBomb requested: PlayerId={playerId}");
    }

    private void HandleMove(
        int playerId,
        ReadOnlyMemory<byte> payload)
    {
        if (payload.Length != 1)
        {
            Console.WriteLine(
                $"Move rejected: invalid payload size for PlayerId={playerId}");

            return;
        }

        if (!TryReadDirection(
                payload.Span[0],
                out var direction))
        {
            Console.WriteLine(
                $"Move rejected: invalid direction for PlayerId={playerId}");

            return;
        }

        _simulation.Submit(
            new MovePlayerCommand(
                playerId,
                direction));

        Console.WriteLine(
            $"Move accepted: PlayerId={playerId}, Direction={direction}");
    }

    private void HandlePlaceBomb(
        int playerId,
        ReadOnlyMemory<byte> payload)
    {
        if (!payload.IsEmpty)
        {
            Console.WriteLine(
                $"PlaceBomb rejected: invalid payload for PlayerId={playerId}");

            return;
        }

        _simulation.Submit(
            new PlaceBombCommand(playerId));

        Console.WriteLine(
            $"PlaceBomb accepted: PlayerId={playerId}");
    }

    private static bool TryReadDirection(
        byte value,
        out PlayerDirection direction)
    {
        direction = value switch
        {
            0 => PlayerDirection.None,
            1 => PlayerDirection.Up,
            2 => PlayerDirection.Down,
            3 => PlayerDirection.Left,
            4 => PlayerDirection.Right,
            _ => (PlayerDirection)byte.MaxValue
        };

        return value <= 4;
    }
}