using Engine.Core.Determinism;

namespace GameProject.Game.Bonuses;

public sealed class BonusDropRandomState : IDeterministicState
{
    private readonly ulong _seed;

    private DeterministicRandom _random;

    private ulong _drawCount;

    public BonusDropRandomState(ulong seed)
    {
        _seed = seed;
        _random = new DeterministicRandom(seed);
    }

    public int NextInt(int minInclusive, int maxExclusive)
    {
        _drawCount++;

        return _random.NextInt(
            minInclusive,
            maxExclusive);
    }

    public void AddToHash(ref DeterministicStateHasher hasher)
    {
        hasher.AddUInt64(_seed);
        hasher.AddUInt64(_drawCount);
    }
}