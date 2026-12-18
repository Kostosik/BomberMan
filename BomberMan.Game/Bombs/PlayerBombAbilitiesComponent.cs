using Engine.Core.Determinism;

namespace GameProject.Game.Bombs;

public struct PlayerBombAbilitiesComponent : IDeterministicState
{
    public bool CanThrowBomb { get; private set; }

    public bool TryEnableThrowing()
    {
        if (CanThrowBomb)
            return false;

        CanThrowBomb = true;
        return true;
    }

    public void AddToHash(ref DeterministicStateHasher hasher)
    {
        hasher.AddBool(CanThrowBomb);
    }
}