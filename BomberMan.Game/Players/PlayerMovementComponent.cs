using Engine.Core.Determinism;
using Engine.Core.Math;

namespace GameProject.Game.Players;

public struct PlayerMovementComponent : IDeterministicState
{
    public Fixed32 Speed { get; private set; }

    public PlayerDirection DesiredDirection { get; set; }

    public PlayerMovementComponent(Fixed32 speed)
    {
        if (speed <= Fixed32.Zero)
            throw new ArgumentOutOfRangeException(nameof(speed));

        Speed = speed;
        DesiredDirection = PlayerDirection.None;
    }

    public bool TryIncreaseSpeed(
    Fixed32 amount,
    Fixed32 maximum)
    {
        if (amount <= Fixed32.Zero)
            throw new ArgumentOutOfRangeException(nameof(amount));

        if (maximum <= Fixed32.Zero || maximum < Speed)
            throw new ArgumentOutOfRangeException(nameof(maximum));

        if (Speed >= maximum)
            return false;

        var newSpeed = Speed + amount;

        Speed = newSpeed > maximum
            ? maximum
            : newSpeed;

        return true;
    }

    public void AddToHash(ref DeterministicStateHasher hasher)
    {
        hasher.AddFixed32(Speed);
        hasher.AddByte((byte)DesiredDirection);
    }
}