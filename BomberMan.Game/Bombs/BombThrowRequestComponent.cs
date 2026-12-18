using GameProject.Game.Players;

namespace GameProject.Game.Bombs;

public struct BombThrowRequestComponent
{
    public bool IsPending { get; private set; }

    public PlayerDirection Direction { get; private set; }

    public void Request(PlayerDirection direction)
    {
        if (direction is not (
            PlayerDirection.Up or
            PlayerDirection.Down or
            PlayerDirection.Left or
            PlayerDirection.Right))
        {
            throw new ArgumentOutOfRangeException(nameof(direction));
        }

        Direction = direction;
        IsPending = true;
    }

    public PlayerDirection Consume()
    {
        var direction = Direction;

        Direction = PlayerDirection.None;
        IsPending = false;

        return direction;
    }
}