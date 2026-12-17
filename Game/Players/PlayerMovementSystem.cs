using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.ECS;
using Engine.ECS.Components;
using Engine.ECS.Entities;
using Engine.ECS.Queries;
using Engine.Physics.Components;
using Engine.Physics.Queries;
using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Match;
using GameProject.Game.Physics;

namespace GameProject.Game.Players;

public sealed class PlayerMovementSystem : IFixedUpdateSystem
{
    private readonly World _world;
    private readonly MatchState _match;
    private readonly BoardState _board;

    private readonly Query<
        PlayerComponent,
        PlayerMovementComponent,
        WorldTransform2D,
        PhysicsBody2D> _players;

    private readonly Query<
        BombComponent,
        Collider2D> _bombs;

    public PlayerMovementSystem(
        World world,
        BoardState board,
        MatchState match)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(match);

        _world = world;
        _board = board;
        _match = match;

        _players = world.QueryBuilder()
            .Build<
                PlayerComponent,
                PlayerMovementComponent,
                WorldTransform2D,
                PhysicsBody2D>();

        _bombs = world.QueryBuilder()
            .Build<
                BombComponent,
                Collider2D>();
    }

    public void FixedUpdate(FixedSystemContext context)
    {
        if (_match.Phase != MatchPhase.Running)
            return;

        foreach (var item in _players)
        {
            ref var player = ref item.First;
            ref var movement = ref item.Second;
            ref var transform = ref item.Third;
            ref var body = ref item.Fourth;

            if (!player.IsAlive)
            {
                movement.DesiredDirection = PlayerDirection.None;
                body.Velocity = FixedVector2.Zero;
                body.AngularVelocity = Fixed32.Zero;
                continue;
            }

            body.Velocity =
                GetDirectionVector(movement.DesiredDirection) *
                movement.Speed;

            body.AngularVelocity = Fixed32.Zero;

            if (body.Velocity != FixedVector2.Zero)
                body.WakeUp();

            UpdateOwnerBombs(
                player.PlayerId,
                transform.Position);
        }
    }

    private void UpdateOwnerBombs(
        int playerId,
        FixedVector2 position)
    {
        foreach (var item in _bombs)
        {
            ref var bomb = ref item.First;
            ref var collider = ref item.Second;

            if (bomb.OwnerPlayerId != playerId ||
                !bomb.OwnerCanLeave)
            {
                continue;
            }

            if (PlayerCollisionShape.OverlapsCell(
                    position,
                    bomb.Cell,
                    _board.Height))
            {
                continue;
            }

            bomb.MarkOwnerExited();

            // Владелец снова начинает сталкиваться со своей бомбой.
            collider.CollisionMask |=
                bomb.OwnerCollisionLayer;
        }
    }

    private static FixedVector2 GetDirectionVector(
        PlayerDirection direction)
    {
        return direction switch
        {
            PlayerDirection.Up =>
                new FixedVector2(Fixed32.Zero, Fixed32.One),

            PlayerDirection.Down =>
                new FixedVector2(Fixed32.Zero, -Fixed32.One),

            PlayerDirection.Left =>
                new FixedVector2(-Fixed32.One, Fixed32.Zero),

            PlayerDirection.Right =>
                new FixedVector2(Fixed32.One, Fixed32.Zero),

            _ => FixedVector2.Zero
        };
    }
}