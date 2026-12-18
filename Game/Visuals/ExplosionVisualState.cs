
using GameProject.Game.Board;

namespace GameProject.Game.Visuals;

public sealed class ExplosionVisualState
{
    public const int FlameFrameCount = 4;
    public const float FlameLifetimeSeconds = 0.36f;
    public const float FlameFrameDurationSeconds =
        FlameLifetimeSeconds / FlameFrameCount;

    public const float DebrisLifetimeSeconds = 0.48f;

    private const int DebrisPerBlock = 6;
    private const float Gravity = 520.0f;

    private readonly List<ExplosionFlameEffect> _flames = new();
    private readonly List<ExplosionDebrisParticle> _debris = new();

    private int _captureSequence;

    public IReadOnlyList<ExplosionFlameEffect> Flames => _flames;

    public IReadOnlyList<ExplosionDebrisParticle> Debris => _debris;

    public void CaptureExplosion(
        IReadOnlyList<BoardCoordinate> affectedCells,
        IReadOnlySet<BoardCoordinate> destroyedBlocks,
        IReadOnlyList<BoardCoordinate> detonationCells,
        int boardHeight,
        float tileSize)
    {
        ArgumentNullException.ThrowIfNull(affectedCells);
        ArgumentNullException.ThrowIfNull(destroyedBlocks);
        ArgumentNullException.ThrowIfNull(detonationCells);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(boardHeight);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tileSize);

        if (affectedCells.Count == 0)
            return;

        foreach (var cell in affectedCells)
        {
            float delay = CalculateStartDelay(
                cell,
                detonationCells);

            _flames.Add(new ExplosionFlameEffect(
                cell,
                delay,
                0.0f));
        }

        _captureSequence = unchecked(_captureSequence + 1);

        foreach (var cell in destroyedBlocks)
        {
            SpawnBlockDebris(
                cell,
                boardHeight,
                tileSize);
        }
    }

    public void Update(float deltaSeconds)
    {
        if (!float.IsFinite(deltaSeconds) || deltaSeconds <= 0.0f)
            return;

        UpdateFlames(deltaSeconds);
        UpdateDebris(deltaSeconds);
    }

    public void Clear()
    {
        _flames.Clear();
        _debris.Clear();
    }

    private void UpdateFlames(float deltaSeconds)
    {
        for (int i = _flames.Count - 1; i >= 0; i--)
        {
            var flame = _flames[i];
            float age = flame.AgeSeconds + deltaSeconds;

            if (age >= FlameLifetimeSeconds + flame.StartDelaySeconds)
            {
                _flames.RemoveAt(i);
                continue;
            }

            _flames[i] = flame with
            {
                AgeSeconds = age
            };
        }
    }

    private void UpdateDebris(float deltaSeconds)
    {
        for (int i = _debris.Count - 1; i >= 0; i--)
        {
            var particle = _debris[i];

            float age = particle.AgeSeconds + deltaSeconds;

            if (age >= DebrisLifetimeSeconds)
            {
                _debris.RemoveAt(i);
                continue;
            }

            float velocityY =
                particle.VelocityY - Gravity * deltaSeconds;

            _debris[i] = particle with
            {
                X = particle.X + particle.VelocityX * deltaSeconds,
                Y = particle.Y + velocityY * deltaSeconds,
                VelocityY = velocityY,
                RotationDegrees =
                    particle.RotationDegrees +
                    particle.RotationSpeedDegrees * deltaSeconds,
                AgeSeconds = age
            };
        }
    }

    private static float CalculateStartDelay(
        BoardCoordinate cell,
        IReadOnlyList<BoardCoordinate> detonationCells)
    {
        if (detonationCells.Count == 0)
            return 0.0f;

        int nearestDistance = int.MaxValue;

        foreach (var origin in detonationCells)
        {
            int distance =
                System.Math.Abs(cell.X - origin.X) +
                System.Math.Abs(cell.Y - origin.Y);

            nearestDistance = System.Math.Min(
                nearestDistance,
                distance);
        }

        // Небольшая задержка создаёт эффект распространения огня.
        return System.Math.Min(
            nearestDistance * 0.035f,
            0.14f);
    }

    private void SpawnBlockDebris(
        BoardCoordinate cell,
        int boardHeight,
        float tileSize)
    {
        float centerX = (cell.X + 0.5f) * tileSize;
        float centerY =
            (boardHeight - cell.Y - 0.5f) * tileSize;

        uint randomState = unchecked(
            (uint)(cell.X * 73856093) ^
            (uint)(cell.Y * 19349663) ^
            ((uint)_captureSequence * 83492791u));

        if (randomState == 0)
            randomState = 0xA341316Cu;

        for (int i = 0; i < DebrisPerBlock; i++)
        {
            float offsetX =
                (NextUnit(ref randomState) - 0.5f) *
                tileSize * 0.22f;

            float offsetY =
                (NextUnit(ref randomState) - 0.5f) *
                tileSize * 0.22f;

            float velocityX =
                (NextUnit(ref randomState) * 2.0f - 1.0f) * 140.0f;

            float velocityY =
                50.0f + NextUnit(ref randomState) * 150.0f;

            float rotation =
                NextUnit(ref randomState) * 360.0f;

            float rotationSpeed =
                (NextUnit(ref randomState) * 2.0f - 1.0f) * 720.0f;

            float size =
                4.0f + NextUnit(ref randomState) * 4.5f;

            _debris.Add(new ExplosionDebrisParticle(
                centerX + offsetX,
                centerY + offsetY,
                velocityX,
                velocityY,
                rotation,
                rotationSpeed,
                size,
                0.0f));
        }
    }

    private static float NextUnit(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;

        return (state & 0x00FFFFFFu) / 16777216.0f;
    }
}

public readonly record struct ExplosionFlameEffect(
    BoardCoordinate Cell,
    float StartDelaySeconds,
    float AgeSeconds);

public readonly record struct ExplosionDebrisParticle(
    float X,
    float Y,
    float VelocityX,
    float VelocityY,
    float RotationDegrees,
    float RotationSpeedDegrees,
    float Size,
    float AgeSeconds);
