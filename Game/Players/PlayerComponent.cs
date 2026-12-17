using Engine.Core.Determinism;

namespace GameProject.Game.Players;

public struct PlayerComponent : IDeterministicState
{
    public int PlayerId { get; }

    public PlayerLifeState LifeState { get; private set; }

    public bool IsAlive => LifeState == PlayerLifeState.Alive;

    public PlayerComponent(int playerId)
    {
        if (playerId <= 0)
            throw new ArgumentOutOfRangeException(nameof(playerId));

        PlayerId = playerId;
        LifeState = PlayerLifeState.Alive;
    }

    public bool Eliminate()
    {
        if (!IsAlive)
            return false;

        LifeState = PlayerLifeState.Eliminated;
        return true;
    }

    public void AddToHash(ref DeterministicStateHasher hasher)
    {
        hasher.AddInt32(PlayerId);
        hasher.AddByte((byte)LifeState);
    }
}