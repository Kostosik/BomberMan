namespace GameProject.Game.Physics;

internal static class GamePhysicsLayers
{
    public const uint Player0 = 1u << 0;
    public const uint Player1 = 1u << 1;
    public const uint Player2 = 1u << 2;
    public const uint Player3 = 1u << 3;

    public const uint AllPlayers =
        Player0 | Player1 | Player2 | Player3;

    public const uint BombCollisionMask =
    Board | AllPlayers | Bomb;

    public const uint Board = 1u << 4;
    public const uint Bomb = 1u << 5;

    public static uint GetPlayerLayer(int playerIndex)
    {
        return playerIndex switch
        {
            0 => Player0,
            1 => Player1,
            2 => Player2,
            3 => Player3,
            _ => throw new ArgumentOutOfRangeException(
                nameof(playerIndex))
        };
    }
}