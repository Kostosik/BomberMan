using GameProject.Game.Networking;

namespace GameProject.Server.Protocol;

internal static class GameInputPacketIds
{
    public const ushort MoveDirection = BomberManPacketIds.MoveDirection;
    public const ushort PlaceBomb = BomberManPacketIds.PlaceBomb;
    public const ushort ThrowBomb = BomberManPacketIds.ThrowBomb;
}