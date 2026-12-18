using Engine.Core.Determinism;
using Engine.Core.Math;

namespace GameProject.Game.Players;

public struct PlayerMovementComponent : IDeterministicState
{
    public Fixed32 Speed { get; private set; }
    public PlayerDirection FacingDirection { get; private set; }
    public PlayerDirection DesiredDirection { get; set; }

    public PlayerMovementComponent(
        Fixed32 speed,
        PlayerDirection initialFacingDirection = PlayerDirection.Right)
    {
        if (speed <= Fixed32.Zero)
            throw new ArgumentOutOfRangeException(nameof(speed));

        if (initialFacingDirection is not (
            PlayerDirection.Up or
            PlayerDirection.Down or
            PlayerDirection.Left or
            PlayerDirection.Right))
        {
            throw new ArgumentOutOfRangeException(
                nameof(initialFacingDirection));
        }

        Speed = speed;
        DesiredDirection = PlayerDirection.None;
        FacingDirection = initialFacingDirection;
    }

    public void SetDesiredDirection(PlayerDirection direction)
    {
        if (!Enum.IsDefined(direction))
            throw new ArgumentOutOfRangeException(nameof(direction));

        DesiredDirection = direction;

        if (direction != PlayerDirection.None)
            FacingDirection = direction;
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
        hasher.AddByte((byte)FacingDirection);
    }
}