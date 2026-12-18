using GameProject.Game.Networking;

namespace GameProject.Server.Lobby;

internal static class LobbyPacketIds
{
    public const ushort StartMatch = BomberManPacketIds.StartMatch;
    public const ushort PlayerAssigned = BomberManPacketIds.PlayerAssigned;
}