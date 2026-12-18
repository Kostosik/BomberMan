using Engine.Core.Determinism;
using Engine.Core.Math;
using GameProject.Game.Board;
using GameProject.Game.Players;

namespace GameProject.Game.Bombs;

public struct BombFlightComponent : IDeterministicState
{
    public BoardCoordinate LaunchCell { get; }
    public PlayerDirection Direction { get; }
    public int MaxDistance { get; }
    public BoardCoordinate TargetCell { get; }
    public FixedVector2 StartPosition { get; }
    public FixedVector2 TargetPosition { get; }

    public Fixed32 Elapsed { get; private set; }
    public Fixed32 Duration { get; }

    public Fixed32 Progress =>
        Fixed32.Clamp(
            Elapsed / Duration,
            Fixed32.Zero,
            Fixed32.One);

    public bool IsComplete =>
        Elapsed >= Duration;

    public FixedVector2 CurrentPosition =>
        FixedVector2.Lerp(
            StartPosition,
            TargetPosition,
            Progress);

    public BombFlightComponent(
        BoardCoordinate launchCell,
        PlayerDirection direction,
        int maxDistance,
        FixedVector2 startPosition,
        BoardCoordinate targetCell,
        int boardHeight,
        Fixed32 duration)
    {
        if (direction is not (
            PlayerDirection.Up or
            PlayerDirection.Down or
            PlayerDirection.Left or
            PlayerDirection.Right))
        {
            throw new ArgumentOutOfRangeException(nameof(direction));
        }

        if (maxDistance <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxDistance));

        if (duration <= Fixed32.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration));

        LaunchCell = launchCell;
        Direction = direction;
        MaxDistance = maxDistance;
        StartPosition = startPosition;
        TargetCell = targetCell;
        TargetPosition = new FixedVector2(
            Fixed32.FromInt(targetCell.X) +
                Fixed32.FromRatio(1, 2),
            Fixed32.FromInt(boardHeight - targetCell.Y) -
                Fixed32.FromRatio(1, 2));

        Elapsed = Fixed32.Zero;
        Duration = duration;
    }

    public void Advance(Fixed32 delta)
    {
        if (delta <= Fixed32.Zero || IsComplete)
            return;

        Elapsed = Fixed32.Min(
            Elapsed + delta,
            Duration);
    }

    public void AddToHash(
        ref DeterministicStateHasher hasher)
    {
        hasher.AddInt32(LaunchCell.X);
        hasher.AddInt32(LaunchCell.Y);

        hasher.AddByte((byte)Direction);
        hasher.AddInt32(MaxDistance);

        hasher.AddFixedVector2(StartPosition);
        hasher.AddFixedVector2(TargetPosition);

        hasher.AddFixed32(Elapsed);
        hasher.AddFixed32(Duration);
        hasher.AddInt32(TargetCell.X);
        hasher.AddInt32(TargetCell.Y);
    }
}