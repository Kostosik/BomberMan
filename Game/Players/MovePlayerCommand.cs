using Engine.Core.Commands;

namespace GameProject.Game.Players;

public readonly record struct MovePlayerCommand : ICommand
{
    public int PlayerId { get; }
    public PlayerDirection Direction { get; }

    public MovePlayerCommand(
        int playerId,
        PlayerDirection direction)
    {
        if (playerId <= 0)
            throw new ArgumentOutOfRangeException(nameof(playerId));

        if (direction is not (
            PlayerDirection.None or
            PlayerDirection.Up or
            PlayerDirection.Down or
            PlayerDirection.Left or
            PlayerDirection.Right))
        {
            throw new ArgumentOutOfRangeException(nameof(direction));
        }

        PlayerId = playerId;
        Direction = direction;
    }
}