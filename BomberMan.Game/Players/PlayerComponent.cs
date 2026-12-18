using Engine.Core.Determinism;

namespace GameProject.Game.Players;

public struct PlayerComponent : IDeterministicState
{
    public int PlayerId { get; }
    public int PlayerSlot { get; }
    public PlayerLifeState LifeState { get; private set; }
    public bool IsAwaitingReconnect { get; private set; }
    public bool IsAlive => LifeState == PlayerLifeState.Alive;

    public PlayerComponent(int playerId, int playerSlot)
    {
        if (playerId <= 0)
            throw new ArgumentOutOfRangeException(nameof(playerId));

        if (playerSlot is < 0 or > 3)
            throw new ArgumentOutOfRangeException(nameof(playerSlot));

        PlayerId = playerId;
        PlayerSlot = playerSlot;
        LifeState = PlayerLifeState.Alive;
    }

    public void SetAwaitingReconnect(bool value)
    {
        IsAwaitingReconnect = IsAlive && value;
    }

    public bool Eliminate()
    {
        if (!IsAlive)
            return false;

        LifeState = PlayerLifeState.Eliminated;
        IsAwaitingReconnect = false;

        return true;
    }

    public void AddToHash(ref DeterministicStateHasher hasher)
    {
        hasher.AddInt32(PlayerId);
        hasher.AddByte((byte)LifeState);
        hasher.AddInt32(PlayerSlot);
        hasher.AddBool(IsAwaitingReconnect);
    }
}