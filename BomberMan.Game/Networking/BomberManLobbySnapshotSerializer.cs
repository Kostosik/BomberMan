using Engine.Serialization.Binary;

namespace GameProject.Game.Networking;

public sealed class BomberManLobbySnapshotSerializer
    : IBinarySerializer<BomberManLobbySnapshot>
{
    private const byte FormatVersion = 1;

    public void Serialize(
        ref SerializationWriter writer,
        BomberManLobbySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        writer.WriteByte(FormatVersion);
        writer.WriteUInt64(snapshot.Sequence);
        writer.WriteInt32(snapshot.MaxPlayers);
        writer.WriteBoolean(snapshot.IsMatchLocked);

        var players = snapshot.Players.Span;

        writer.WriteInt32(players.Length);

        foreach (var player in players)
        {
            writer.WriteInt32(player.PlayerId);
            writer.WriteBoolean(player.IsConnected);
        }
    }

    public BomberManLobbySnapshot Deserialize(
        ref SerializationReader reader)
    {
        byte version = reader.ReadByte();

        if (version != FormatVersion)
            throw new InvalidDataException("Unsupported Lobby format.");

        ulong sequence = reader.ReadUInt64();
        int maxPlayers = reader.ReadInt32();
        bool isMatchLocked = reader.ReadBoolean();

        if (maxPlayers is < 2 or > 4)
            throw new InvalidDataException("Invalid maximum player count.");

        int count = reader.ReadInt32();

        if (count < 0 ||
            count > maxPlayers ||
            count > reader.Context.MaxCollectionLength)
        {
            throw new InvalidDataException("Invalid Lobby player count.");
        }

        var players = new LobbyPlayerSnapshot[count];

        var ids = new HashSet<int>();

        for (int i = 0; i < count; i++)
        {
            int playerId = reader.ReadInt32();
            bool isConnected = reader.ReadBoolean();

            if (playerId < 1 ||
                playerId > maxPlayers ||
                !ids.Add(playerId))
            {
                throw new InvalidDataException("Invalid Lobby player.");
            }

            players[i] = new LobbyPlayerSnapshot(
                playerId,
                isConnected);
        }

        try
        {
            return new BomberManLobbySnapshot(
                sequence,
                maxPlayers,
                isMatchLocked,
                players);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException(
                "Invalid Lobby snapshot.",
                exception);
        }
    }
}