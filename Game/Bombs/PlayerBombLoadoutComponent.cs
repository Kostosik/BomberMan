using Engine.Core.Determinism;

namespace GameProject.Game.Bombs;

public struct PlayerBombLoadoutComponent : IDeterministicState
{
    public int MaxActiveBombs { get; private set; }

    public int BlastRadius { get; private set; }

    public PlayerBombLoadoutComponent(
        int maxActiveBombs,
        int blastRadius)
    {
        if (maxActiveBombs <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxActiveBombs));

        if (blastRadius <= 0)
            throw new ArgumentOutOfRangeException(nameof(blastRadius));

        MaxActiveBombs = maxActiveBombs;
        BlastRadius = blastRadius;
    }

    public void AddToHash(ref DeterministicStateHasher hasher)
    {
        hasher.AddInt32(MaxActiveBombs);
        hasher.AddInt32(BlastRadius);
    }
}