using Engine.Core.Math;
using Engine.ECS;
using Engine.ECS.Components;
using Engine.ECS.Entities;
using Engine.Physics.Components;
using Engine.Physics.Materials;
using Engine.Physics.Shapes;
using GameProject.Game.Physics;

namespace GameProject.Game.Board;

public sealed class BoardPhysicsMap
{
    private readonly World _world;

    private readonly Dictionary<BoardCoordinate, EntityId>
        _obstacles = new();

    public BoardPhysicsMap(
        World world,
        BoardState board)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(board);

        _world = world;

        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                var cell = new BoardCoordinate(x, y);

                if (board.GetCell(cell) == BoardCellType.Empty)
                    continue;

                CreateObstacle(cell, board.Height);
            }
        }
    }

    public void RemoveCellCollider(BoardCoordinate cell)
    {
        if (!_obstacles.Remove(cell, out var entity))
            return;

        if (_world.Exists(entity))
            _world.DestroyEntity(entity);
    }

    private void CreateObstacle(
        BoardCoordinate cell,
        int boardHeight)
    {
        var half = Fixed32.FromRatio(1, 2);

        var position = new FixedVector2(
            Fixed32.FromInt(cell.X) + half,
            Fixed32.FromInt(boardHeight - cell.Y) - half);

        var entity = _world.CreateEntity();

        _world.Add(
            entity,
            new WorldTransform2D(position));

        _world.Add(
            entity,
            PhysicsBody2D.Static());

        var collider = new Collider2D(
            new AabbShape2D(FixedVector2.One));

        collider.CollisionLayer = GamePhysicsLayers.Board;
        collider.CollisionMask =
            GamePhysicsLayers.AllPlayers |
            GamePhysicsLayers.Bomb;

        collider.Material = new PhysicsMaterial2D(
            Fixed32.Zero,
            Fixed32.Zero);

        _world.Add(entity, collider);

        _obstacles.Add(cell, entity);
    }
}