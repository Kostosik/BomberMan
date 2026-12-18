namespace GameProject.Game.Networking;

public sealed class BomberManLobbySnapshot
{
    private readonly LobbyPlayerSnapshot[] _players;

    public ulong Sequence { get; }
    public int MaxPlayers { get; }
    public bool IsMatchLocked { get; }

    public ReadOnlyMemory<LobbyPlayerSnapshot> Players => _players;

    public BomberManLobbySnapshot(
        ulong sequence,
        int maxPlayers,
        bool isMatchLocked,
        LobbyPlayerSnapshot[] players)
    {
        ArgumentNullException.ThrowIfNull(players);

        if (maxPlayers is < 2 or > 4)
            throw new ArgumentOutOfRangeException(nameof(maxPlayers));

        if (players.Length > maxPlayers)
            throw new ArgumentException("Too many players.");

        var ids = new HashSet<int>();

        foreach (var player in players)
        {
            if (player.PlayerId < 1 ||
                player.PlayerId > maxPlayers ||
                !ids.Add(player.PlayerId))
            {
                throw new ArgumentException("Invalid player list.");
            }
        }

        Sequence = sequence;
        MaxPlayers = maxPlayers;
        IsMatchLocked = isMatchLocked;
        _players = (LobbyPlayerSnapshot[])players.Clone();
    }
}

public readonly record struct LobbyPlayerSnapshot(
    int PlayerId,
    bool IsConnected);