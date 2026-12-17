using Engine.Core.Commands;

namespace GameProject.Game.Bombs;

public readonly record struct PlaceBombCommand : ICommand
{
    public int PlayerId { get; }

    public PlaceBombCommand(int playerId)
    {
        if (playerId <= 0)
            throw new ArgumentOutOfRangeException(nameof(playerId));

        PlayerId = playerId;
    }
}