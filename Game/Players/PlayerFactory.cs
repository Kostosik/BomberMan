using Engine.Core.Math;
using Engine.ECS;
using Engine.ECS.Components;
using Engine.ECS.Entities;
using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Match;

namespace GameProject.Game.Players;

public static class PlayerFactory
{
    public static EntityId Create(
        World world,
        BoardDefinition board,
        MatchParticipant participant,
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

        world.Add(entity, new PlayerComponent(participant.PlayerId));

        world.Add(
            entity,
            new BombPlacementRequestComponent());

        world.Add(
            entity,
            new PlayerBombLoadoutComponent(
                maxActiveBombs: 1,
                blastRadius: 1));

        world.Add(
            entity,
            new PlayerMovementComponent(movementSpeed));

        world.Add(
            entity,
            new WorldTransform2D(position));

        return entity;
    }
}