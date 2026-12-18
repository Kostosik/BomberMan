using Engine.Core.Math;
using Engine.ECS;
using Engine.ECS.Components;
using Engine.ECS.Entities;
using Engine.Physics.Components;
using Engine.Physics.Materials;
using Engine.Physics.Shapes;
using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Match;
using GameProject.Game.Physics;

namespace GameProject.Game.Players;

public static class PlayerFactory
{
    public static EntityId Create(
        World world,
        BoardDefinition board,
        MatchParticipant participant,
        int playerSlot,
        Fixed32 movementSpeed)
    {
        ArgumentNullException.ThrowIfNull(world);

        var spawn = participant.SpawnPoint;

        if (!board.Contains(spawn) ||
            board.GetInitialCell(spawn) != BoardCellType.Empty)
        {
            throw new ArgumentException(
                "Player spawn point must be an empty board cell.",
                nameof(participant));
        }

        var position = new FixedVector2(
            Fixed32.FromFloat(spawn.X + 0.5f),
            Fixed32.FromFloat(board.Height - spawn.Y - 0.5f));

        var entity = world.CreateEntity();

        var initialFacingDirection =
    spawn.X < board.Width / 2
        ? PlayerDirection.Right
        : PlayerDirection.Left;

        world.Add(
            entity,
            new PlayerComponent(
                participant.PlayerId,
                playerSlot));

        world.Add(
            entity,
            new BombPlacementRequestComponent());
        world.Add(
            entity,
            new BombThrowRequestComponent());
        world.Add(
            entity,
            new PlayerBombLoadoutComponent(
                maxActiveBombs: 1,
                blastRadius: 1));
        world.Add(
            entity,
            new PlayerBombAbilitiesComponent());

        world.Add(
            entity,
            new PlayerMovementComponent(
                movementSpeed,
                initialFacingDirection));

        world.Add(
            entity,
            new WorldTransform2D(position));

        var body = PhysicsBody2D.Dynamic(Fixed32.One);
        body.GravityScale = Fixed32.Zero;

        world.Add(entity, body);

        var colliderSize = Fixed32.FromRatio(7, 10);

        var collider = new Collider2D(
            new AabbShape2D(
                new FixedVector2(colliderSize, colliderSize)));

        collider.CollisionLayer =
            GamePhysicsLayers.GetPlayerLayer(playerSlot);

        collider.CollisionMask =
            GamePhysicsLayers.Board |
            GamePhysicsLayers.Bomb;

        collider.Material = new PhysicsMaterial2D(
            Fixed32.Zero,
            Fixed32.Zero);

        world.Add(entity, collider);

        return entity;
    }
}