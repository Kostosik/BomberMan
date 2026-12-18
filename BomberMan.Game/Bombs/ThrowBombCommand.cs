using Engine.Core.Commands;

namespace GameProject.Game.Bombs;

public readonly record struct ThrowBombCommand : ICommand
{
    public int PlayerId { get; }

    public ThrowBombCommand(int playerId)
    {
        if (playerId <= 0)
            throw new ArgumentOutOfRangeException(nameof(playerId));

        PlayerId = playerId;
    }
}