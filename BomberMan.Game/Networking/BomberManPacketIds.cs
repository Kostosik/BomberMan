namespace GameProject.Game.Networking;

public static class BomberManPacketIds
{
    public const ushort JoinRequest = 1;
    public const ushort StartMatch = 2;
    public const ushort PlayerAssigned = 3;
    public const ushort LobbyState = 4;
    public const ushort JoinRejected = 5;

    public const ushort MoveDirection = 10;
    public const ushort PlaceBomb = 11;
    public const ushort MatchSnapshot = 12;
    public const ushort ExplosionEvent = 13;
    public const ushort ThrowBomb = 14;
}