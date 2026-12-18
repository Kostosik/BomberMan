using Engine.Core.Determinism;
using Engine.Core.Math;
using GameProject.Game.Board;

namespace GameProject.Game.Bombs;

public struct BombComponent : IDeterministicState
{
    public int OwnerPlayerId { get; private set; }
    public uint OwnerCollisionLayer { get; private set; }
    public BoardCoordinate Cell { get; private set; }

    public Fixed32 FuseRemaining { get; private set; }

    public int BlastRadius { get; private set; }

    public bool OwnerCanLeave { get; private set; }

    public BombState State { get; private set; }

    public BombComponent(
        int ownerPlayerId,
        uint ownerCollisionLayer,
        BoardCoordinate cell,
        Fixed32 fuseDuration,
        int blastRadius)
    {
        if (ownerPlayerId <= 0)
            throw new ArgumentOutOfRangeException(nameof(ownerPlayerId));

        if (fuseDuration <= Fixed32.Zero)
            throw new ArgumentOutOfRangeException(nameof(fuseDuration));

        if (blastRadius <= 0)
            throw new ArgumentOutOfRangeException(nameof(blastRadius));

        if (ownerCollisionLayer == 0 ||
    (ownerCollisionLayer & (ownerCollisionLayer - 1)) != 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(ownerCollisionLayer));
        }

        OwnerPlayerId = ownerPlayerId;
        Cell = cell;
        FuseRemaining = fuseDuration;
        BlastRadius = blastRadius;
        OwnerCollisionLayer = ownerCollisionLayer;
        OwnerCanLeave = true;
        State = BombState.Armed;
    }

    public static BombComponent CreateFlying(
    int ownerPlayerId,
    uint ownerCollisionLayer,
    BoardCoordinate targetCell,
    Fixed32 fuseDuration,
    int blastRadius)
    {
        var bomb = new BombComponent(
            ownerPlayerId,
            ownerCollisionLayer,
            targetCell,
            fuseDuration,
            blastRadius);

        bomb.State = BombState.Flying;
        bomb.OwnerCanLeave = false;

        return bomb;
    }

    public void Land(BoardCoordinate cell)
    {
        if (State != BombState.Flying)
            throw new InvalidOperationException(
                "Only a flying bomb can land.");

        Cell = cell;
        State = BombState.Armed;
    }

    public void AdvanceFuse(Fixed32 delta)
    {
        if (State != BombState.Armed ||
            delta <= Fixed32.Zero)
        {
            return;
        }

        FuseRemaining -= delta;

        if (FuseRemaining <= Fixed32.Zero)
        {
            FuseRemaining = Fixed32.Zero;
            State = BombState.DetonationPending;
        }
    }

    public void RequestDetonation()
    {
        State = BombState.DetonationPending;
        FuseRemaining = Fixed32.Zero;
    }

    public void MarkOwnerExited()
    {
        OwnerCanLeave = false;
    }

    public void AddToHash(ref DeterministicStateHasher hasher)
    {
        hasher.AddInt32(OwnerPlayerId);
        hasher.AddInt32(Cell.X);
        hasher.AddInt32(Cell.Y);
        hasher.AddFixed32(FuseRemaining);
        hasher.AddInt32(BlastRadius);
        hasher.AddBool(OwnerCanLeave);
        hasher.AddByte((byte)State);
        hasher.AddUInt32(OwnerCollisionLayer);
    }
}