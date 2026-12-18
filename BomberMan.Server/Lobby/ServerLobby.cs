using Engine.Networking.Connections;
using GameProject.Game.Networking;

namespace GameProject.Server.Lobby;

internal sealed class ServerLobby
{
    private readonly int _maxPlayers;

    // Активные сетевые подключения и соответствующие Player ID.
    private readonly Dictionary<ConnectionId, int> _playerIdsByConnection = new();

    // Обратное соответствие для поиска свободных Player ID.
    private readonly Dictionary<int, ConnectionId> _connectionsByPlayerId = new();

    // Состав участников, зарезервированный для матча.
    private readonly SortedSet<int> _rosterPlayerIds = new();

    public int MaxPlayers => _maxPlayers;

    public int PlayerCount => _rosterPlayerIds.Count;

    public int ConnectedPlayerCount => _playerIdsByConnection.Count;

    public bool IsRosterLocked { get; private set; }

    public ServerLobby(int maxPlayers)
    {
        if (maxPlayers is < 2 or > 4)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxPlayers),
                "Lobby supports from two to four players.");
        }

        _maxPlayers = maxPlayers;
    }

    public bool TryJoin(
    ConnectionId connectionId,
    out int playerId)
    {
        playerId = 0;

        if (!connectionId.IsValid)
            return false;

        if (_playerIdsByConnection.TryGetValue(
                connectionId,
                out playerId))
        {
            return true;
        }

        // Во время матча разрешаем занять только освободившийся
        // слот одного из участников текущего состава.
        if (IsRosterLocked)
        {
            foreach (var reservedPlayerId in _rosterPlayerIds)
            {
                if (_connectionsByPlayerId.ContainsKey(reservedPlayerId))
                    continue;

                playerId = reservedPlayerId;

                _playerIdsByConnection.Add(
                    connectionId,
                    playerId);

                _connectionsByPlayerId.Add(
                    playerId,
                    connectionId);

                return true;
            }

            return false;
        }

        if (PlayerCount >= MaxPlayers)
            return false;

        // В обычном Lobby выбираем первый свободный ID.
        for (int candidate = 1; candidate <= MaxPlayers; candidate++)
        {
            if (_rosterPlayerIds.Contains(candidate))
                continue;

            playerId = candidate;

            _playerIdsByConnection.Add(connectionId, playerId);
            _connectionsByPlayerId.Add(playerId, connectionId);
            _rosterPlayerIds.Add(playerId);

            return true;
        }

        return false;
    }

    public bool TryLeave(
        ConnectionId connectionId,
        out int playerId)
    {
        if (!_playerIdsByConnection.Remove(
                connectionId,
                out playerId))
        {
            playerId = 0;
            return false;
        }

        _connectionsByPlayerId.Remove(playerId);

        // До фиксации состава игрок освобождает свой слот.
        // После фиксации Player ID остаётся частью матча.
        if (!IsRosterLocked)
            _rosterPlayerIds.Remove(playerId);

        return true;
    }

    public bool TryGetPlayerId(
        ConnectionId connectionId,
        out int playerId)
    {
        return _playerIdsByConnection.TryGetValue(
            connectionId,
            out playerId);
    }

    public int[] GetPlayerIds()
    {
        return _rosterPlayerIds.ToArray();
    }

    public bool TryLockRoster(out int[] playerIds)
    {
        playerIds = Array.Empty<int>();

        if (IsRosterLocked || PlayerCount < 2)
            return false;

        IsRosterLocked = true;
        playerIds = GetPlayerIds();

        return true;
    }

    public void ResetAfterMatch()
    {
        if (!IsRosterLocked)
        {
            throw new InvalidOperationException(
                "Cannot reset lobby before a match has started.");
        }

        // Убираем участников, которые отключились во время матча.
        // Подключённые игроки сохраняют свои Player ID.
        var disconnectedPlayerIds = _rosterPlayerIds
            .Where(playerId =>
                !_connectionsByPlayerId.ContainsKey(playerId))
            .ToArray();

        foreach (var playerId in disconnectedPlayerIds)
            _rosterPlayerIds.Remove(playerId);

        IsRosterLocked = false;
    }

    public LobbyPlayerSnapshot[] GetPlayers()
    {
        return _rosterPlayerIds
            .Select(playerId => new LobbyPlayerSnapshot(
                playerId,
                _connectionsByPlayerId.ContainsKey(playerId)))
            .ToArray();
    }

    public bool IsPlayerConnected(int playerId)
    {
        return _connectionsByPlayerId.ContainsKey(playerId);
    }
}