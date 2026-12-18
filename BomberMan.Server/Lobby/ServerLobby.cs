
using System.Security.Cryptography;
using Engine.Networking.Connections;
using GameProject.Game.Networking;

namespace GameProject.Server.Lobby;

internal sealed class ServerLobby
{
    private readonly int _maxPlayers;

    private readonly Dictionary<ConnectionId, int>
        _playerIdsByConnection = new();

    private readonly Dictionary<int, ConnectionId>
        _connectionsByPlayerId = new();

    private readonly SortedSet<int> _rosterPlayerIds = new();

    private readonly Dictionary<int, string>
        _reconnectTokensByPlayerId = new();

    private readonly Dictionary<string, int>
        _playerIdsByReconnectToken = new(StringComparer.Ordinal);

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
        string? reconnectToken,
        out int playerId,
        out string issuedToken,
        out string rejectionReason,
        out bool clearReconnectToken)
    {
        playerId = 0;
        issuedToken = string.Empty;
        rejectionReason = string.Empty;
        clearReconnectToken = false;

        if (!connectionId.IsValid)
        {
            rejectionReason = "Invalid connection.";
            return false;
        }

        // Повторный запрос на уже назначенном соединении
        // должен возвращать прежнее назначение.
        if (_playerIdsByConnection.TryGetValue(
                connectionId,
                out playerId))
        {
            if (!_reconnectTokensByPlayerId.TryGetValue(
                    playerId,
                    out issuedToken))
            {
                throw new InvalidOperationException(
                    $"Reconnect token for PlayerId={playerId} is missing.");
            }

            return true;
        }

        // Клиент предъявил сохранённый токен.
        if (!string.IsNullOrEmpty(reconnectToken))
        {
            if (!IsValidTokenFormat(reconnectToken) ||
                !_playerIdsByReconnectToken.TryGetValue(
                    reconnectToken,
                    out playerId))
            {
                playerId = 0;
                rejectionReason = "Reconnect token is invalid or expired.";
                clearReconnectToken = true;
                return false;
            }

            if (!_rosterPlayerIds.Contains(playerId))
            {
                playerId = 0;
                rejectionReason = "Player is no longer in the match.";
                clearReconnectToken = true;
                return false;
            }

            // Нельзя использовать токен другого активного игрока.
            if (_connectionsByPlayerId.ContainsKey(playerId))
            {
                playerId = 0;
                rejectionReason = "Player is already connected.";
                return false;
            }

            _playerIdsByConnection.Add(connectionId, playerId);
            _connectionsByPlayerId.Add(playerId, connectionId);

            issuedToken = _reconnectTokensByPlayerId[playerId];

            return true;
        }

        // Без токена разрешено только новое подключение в Lobby.
        if (IsRosterLocked)
        {
            rejectionReason =
                "Match is running. A reconnect token is required.";

            return false;
        }

        if (PlayerCount >= MaxPlayers)
        {
            rejectionReason = "Lobby is full.";
            return false;
        }

        for (int candidate = 1; candidate <= MaxPlayers; candidate++)
        {
            if (_rosterPlayerIds.Contains(candidate))
                continue;

            playerId = candidate;
            issuedToken = CreateReconnectToken();

            _playerIdsByConnection.Add(connectionId, playerId);
            _connectionsByPlayerId.Add(playerId, connectionId);
            _rosterPlayerIds.Add(playerId);

            _reconnectTokensByPlayerId.Add(playerId, issuedToken);
            _playerIdsByReconnectToken.Add(issuedToken, playerId);

            return true;
        }

        rejectionReason = "No free player slot.";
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

        // До начала матча слот освобождается.
        // После фиксации состава сохраняем его для reconnect.
        if (!IsRosterLocked)
        {
            _rosterPlayerIds.Remove(playerId);
            InvalidateReconnectToken(playerId);
        }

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

    public bool IsPlayerConnected(int playerId)
    {
        return _connectionsByPlayerId.ContainsKey(playerId);
    }

    public bool InvalidateReconnectToken(int playerId)
    {
        if (_connectionsByPlayerId.ContainsKey(playerId))
            return false;

        if (!_reconnectTokensByPlayerId.Remove(
                playerId,
                out var token))
        {
            return false;
        }

        _playerIdsByReconnectToken.Remove(token);
        return true;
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

        var disconnectedPlayerIds = _rosterPlayerIds
            .Where(playerId =>
                !_connectionsByPlayerId.ContainsKey(playerId))
            .ToArray();

        foreach (var playerId in disconnectedPlayerIds)
        {
            _rosterPlayerIds.Remove(playerId);
            InvalidateReconnectToken(playerId);
        }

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

    private static string CreateReconnectToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);

        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static bool IsValidTokenFormat(string token)
    {
        if (token.Length != 43)
            return false;

        foreach (char c in token)
        {
            bool valid =
                c is >= 'A' and <= 'Z' ||
                c is >= 'a' and <= 'z' ||
                c is >= '0' and <= '9' ||
                c is '-' or '_';

            if (!valid)
                return false;
        }

        return true;
    }
}
