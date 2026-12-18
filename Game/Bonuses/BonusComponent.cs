using Engine.Core.Determinism;
using GameProject.Game.Board;

namespace GameProject.Game.Bonuses;

public struct BonusComponent : IDeterministicState
{
    public BonusType Type { get; }
    public BoardCoordinate Cell { get; }

    public BonusComponent(
        BonusType type,
        BoardCoordinate cell)
    {
        if (!Enum.IsDefined(type))
            throw new ArgumentOutOfRangeException(nameof(type));

        Type = type;
        Cell = cell;
    }

    public void AddToHash(ref DeterministicStateHasher hasher)
    {
        hasher.AddByte((byte)Type);
        hasher.AddInt32(Cell.X);
        hasher.AddInt32(Cell.Y);
    }
}