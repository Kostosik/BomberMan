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

    public void AddToHash(ref DeterministicStateHasher hasher)
    {
        hasher.AddFixed32(Speed);
        hasher.AddByte((byte)DesiredDirection);
    }
}