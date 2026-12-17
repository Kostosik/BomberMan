using Engine.Core.Commands;
using Engine.Core.Math;
using Engine.Core.Systems;
using Engine.Core.Time;
using Engine.ECS.Components;
using Engine.ECS.Entities;
using Engine.ECS.Queries;
using Engine.Graphics.Commands;
using Engine.Graphics.Resources;
using Engine.Input;
using Engine.Physics;
using Engine.Runtime;
using GameProject.Game.Board;
using GameProject.Game.Bombs;
using GameProject.Game.Explosions;
using GameProject.Game.Match;
using GameProject.Game.Players;
using GameProject.Game.Session;

namespace GameProject;

internal sealed class BrowserGame : EngineGame
{
    private const float TileSize = 48.0f;

    private const float PlayerSize = 32.0f;
    private const float BombSize = 24.0f;

    private GameSession _session = null!;
    private BoardPhysicsMap _boardPhysics = null!;
    private PlayerInputActions _player1Actions = null!;
    private PlayerInputActions _player2Actions = null!;

    private PlayerInputController _player1Input = null!;
    private PlayerInputController _player2Input = null!;

    private ReadOnlyQuery<BombComponent> _bombs;

    private readonly Dictionary<int, FixedVector2> _previousPositions = new();

    private readonly List<CommandHandlerSubscription> _commandSubscriptions = new();

    private readonly List<TextureHandle> _ownedTextures = new();
    private readonly TextureData _arenaTextureData;

    private TextureAtlas _arenaAtlas = null!;

    private TextureHandle _player1Texture;
    private TextureHandle _player2Texture;
    private TextureHandle _bombTexture;

    public BrowserGame(
        EngineRuntime runtime,
        TextureData arenaTextureData)
        : base(runtime)
    {
        ArgumentNullException.ThrowIfNull(arenaTextureData);

        _arenaTextureData = arenaTextureData;
    }

    protected override void ConfigureRuntime()
    {
        var world = Runtime.EcsWorld;

        // Создаём начальное игровое состояние до Runtime.Initialize().
        _session = new GameSession(
            world,
            [1, 2],
            Fixed32.FromInt(4));

        _boardPhysics = new BoardPhysicsMap(
            world,
            _session.Board);

        // Runtime уже зарегистрировал ECS World и остальные
        // собственные детерминированные состояния.
        Runtime.Simulation.RegisterDeterministicState(_session.Board);
        Runtime.Simulation.RegisterDeterministicState(_session.Match);

        // Привязки локальных игроков.
        _player1Actions = new PlayerInputActions(
            1,
            InputActions,
            "Keyboard.W",
            "Keyboard.S",
            "Keyboard.A",
            "Keyboard.D",
            "Keyboard.Space");

        _player2Actions = new PlayerInputActions(
            2,
            InputActions,
            "Keyboard.Up",
            "Keyboard.Down",
            "Keyboard.Left",
            "Keyboard.Right",
            "Keyboard.Enter");

        // Обработчики команд регистрируются до запуска Simulation.
        _commandSubscriptions.Add(
            Runtime.Simulation.CommandDispatcher.Register(
                new MovePlayerCommandHandler(world, _session.Match)));

        _commandSubscriptions.Add(
            Runtime.Simulation.CommandDispatcher.Register(
                new PlaceBombCommandHandler(world, _session.Match)));

        // Общий результат всех взрывов одного фиксированного шага.
        var explosionResult = new ExplosionBatchResult();

        // Запрос будет разрешать хранилище динамически,
        // когда в ECS появятся первые бомбы.
        _bombs = world.QueryBuilder()
            .BuildReadOnly<BombComponent>();

        // Системы игровой симуляции.
        Runtime.Scheduler.Add(
            new PlayerMovementSystem(
                world,
                _session.Board,
                _session.Match),
            SystemPhase.FixedUpdate)
            .Before<PhysicsSystem2D>();

        Runtime.Scheduler.Add(
            new BombFuseSystem(
                world,
                _session.Match),
            SystemPhase.FixedUpdate)
            .After<PlayerMovementSystem>()
            .Before<PhysicsSystem2D>();

        Runtime.Scheduler.Add(
            new BombPlacementSystem(
                world,
                _session.Board,
                _session.Match,
                Fixed32.FromInt(3)),
            SystemPhase.FixedUpdate)
            .After<BombFuseSystem>()
            .After<PhysicsSystem2D>();

        Runtime.Scheduler.Add(
            new ExplosionSystem(
                world,
                _session.Board,
                explosionResult,
                _session.Match),
            SystemPhase.FixedUpdate)
            .After<BombPlacementSystem>();

        Runtime.Scheduler.Add(
            new DamageSystem(
                world,
                _session.Board.Height,
                explosionResult),
            SystemPhase.FixedUpdate)
            .After<ExplosionSystem>();

        Runtime.Scheduler.Add(
            new BlockDestructionSystem(
                _session.Board,
                explosionResult,
                _boardPhysics),
            SystemPhase.FixedUpdate)
            .After<DamageSystem>();

        Runtime.Scheduler.Add(
            new BombRemovalSystem(
                world,
                explosionResult),
            SystemPhase.FixedUpdate)
            .After<BlockDestructionSystem>();

        Runtime.Scheduler.Add(
            new MatchSystem(
                world,
                _session.Match),
            SystemPhase.FixedUpdate)
            .After<BombRemovalSystem>();
    }

    protected override void OnInitialize()
    {
        _player1Input = new PlayerInputController(
            1,
            Runtime.Services.Input,
            Runtime.Simulation,
            _player1Actions);

        _player2Input = new PlayerInputController(
            2,
            Runtime.Services.Input,
            Runtime.Simulation,
            _player2Actions);

        CreateTextures();
        ConfigureCamera();

        // Сохраняем исходные позиции для интерполяции.
        foreach (var player in _session.Players)
        {
            var position = Runtime.EcsWorld
                .GetReadOnly<WorldTransform2D>(player.Value)
                .Position;

            _previousPositions[player.Key] = position;
        }

        _session.BeginPreparing();
        _session.Start();

        Console.WriteLine("BomberMan match started.");
    }

    protected override void OnUpdate(TimeSnapshot time)
    {
        if (_session.Match.Phase != MatchPhase.Running)
            return;

        // Input.Update() уже вызван базовым EngineGame.
        _player1Input.Update();
        _player2Input.Update();
    }

    protected override void OnFixedUpdate(SimulationTime time)
    {
        // OnFixedUpdate вызывается перед системами Runtime.
        // Поэтому сохраняем позицию до очередного перемещения.
        foreach (var player in _session.Players)
        {
            var entity = player.Value;

            if (!Runtime.EcsWorld.Exists(entity))
                continue;

            _previousPositions[player.Key] =
                Runtime.EcsWorld
                    .GetReadOnly<WorldTransform2D>(entity)
                    .Position;
        }
    }

    protected override void OnRender(double interpolationAlpha)
    {
        RenderBoard();
        RenderBombs();
        RenderPlayers(interpolationAlpha);
    }

    private void CreateTextures()
    {
        // PNG уже декодирован браузером.
        // Здесь создаём только графический ресурс движка.
        var arenaTexture =
            Runtime.Services.Graphics.Textures.Create(_arenaTextureData);

        _ownedTextures.Add(arenaTexture);

        _arenaAtlas = new TextureAtlas(
            arenaTexture,
            _arenaTextureData.Description,
            tileWidth: 24,
            tileHeight: 24);

        if (_arenaAtlas.Count != 6)
        {
            throw new InvalidDataException(
                $"Expected 6 arena tiles, found {_arenaAtlas.Count}.");
        }

        // Временные текстуры игроков и бомбы пока оставляем.
        _player1Texture = CreateColorTexture(60, 170, 245);
        _player2Texture = CreateColorTexture(245, 175, 55);
        _bombTexture = CreateColorTexture(30, 30, 34);
    }

    private TextureHandle CreateColorTexture(
        byte red,
        byte green,
        byte blue)
    {
        var texture = Runtime.Services.Graphics.Textures.Create(
            new TextureData(
                1,
                1,
                TextureFormat.Rgba8,
                new byte[]
                {
                    red,
                    green,
                    blue,
                    255
                }));

        _ownedTextures.Add(texture);

        return texture;
    }

    private void ConfigureCamera()
    {
        var camera = Runtime.Services.Camera;

        var boardWidth = _session.Board.Width * TileSize;
        var boardHeight = _session.Board.Height * TileSize;

        var viewport = camera.ViewportSize;

        camera.Zoom = MathF.Min(
            viewport.X / boardWidth,
            viewport.Y / boardHeight);

        camera.Position = new Vector2(
            boardWidth * 0.5f,
            boardHeight * 0.5f);
    }

    private void RenderBoard()
    {
        var board = _session.Board;

        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                var cell = board.GetCell(
                    new BoardCoordinate(x, y));

                float left = x * TileSize;
                float bottom = (board.Height - 1 - y) * TileSize;

                // Четыре варианта травы: индексы 0–3.
                int floorTileIndex = (x * 3 + y * 5) % 4;

                DrawArenaTile(
                    floorTileIndex,
                    left,
                    bottom,
                    TileSize,
                    TileSize);

                // Каменная стена: индекс 4.
                if (cell == BoardCellType.Solid)
                {
                    DrawArenaTile(
                        4,
                        left,
                        bottom,
                        TileSize,
                        TileSize);
                }
                // Деревянный ящик: индекс 5.
                else if (cell == BoardCellType.Destructible)
                {
                    DrawArenaTile(
                        5,
                        left,
                        bottom,
                        TileSize,
                        TileSize);
                }
            }
        }
    }

    private void DrawArenaTile(
    int tileIndex,
    float x,
    float y,
    float width,
    float height)
    {
        var region = _arenaAtlas.GetRegion(tileIndex);

        Runtime.Services.Graphics.Submit(
            new DrawWorldTextureData(
                _arenaAtlas.Texture,
                new Vector2(x, y),
                new Vector2(width, height),
                region.UV));
    }

    private void RenderBombs()
    {
        foreach (var item in _bombs)
        {
            ref readonly var bomb = ref item.Component;

            float centerX =
                (bomb.Cell.X + 0.5f) * TileSize;

            float centerY =
                (_session.Board.Height - bomb.Cell.Y - 0.5f)
                * TileSize;

            DrawRectangle(
                _bombTexture,
                centerX - BombSize * 0.5f,
                centerY - BombSize * 0.5f,
                BombSize,
                BombSize);
        }
    }

    private void RenderPlayers(double interpolationAlpha)
    {
        var world = Runtime.EcsWorld;

        var alpha = Fixed32.FromFloat(
            (float)System.Math.Clamp(
                interpolationAlpha,
                0.0,
                1.0));

        foreach (var player in _session.Players)
        {
            var entity = player.Value;

            if (!world.Exists(entity))
                continue;

            ref readonly var state =
                ref world.GetReadOnly<PlayerComponent>(entity);

            if (!state.IsAlive)
                continue;

            var current =
                world.GetReadOnly<WorldTransform2D>(entity).Position;

            var previous = _previousPositions.TryGetValue(
                player.Key,
                out var savedPosition)
                    ? savedPosition
                    : current;

            var position = FixedVector2.Lerp(
                previous,
                current,
                alpha);

            float centerX = position.X.ToFloat() * TileSize;
            float centerY = position.Y.ToFloat() * TileSize;

            var texture = player.Key == 1
                ? _player1Texture
                : _player2Texture;

            DrawRectangle(
                texture,
                centerX - PlayerSize * 0.5f,
                centerY - PlayerSize * 0.5f,
                PlayerSize,
                PlayerSize);
        }
    }

    private void DrawRectangle(
        TextureHandle texture,
        float x,
        float y,
        float width,
        float height)
    {
        Runtime.Services.Graphics.Submit(
            new DrawWorldTextureData(
                texture,
                new Vector2(x, y),
                new Vector2(width, height),
                new Rectangle(0, 0, 1, 1)));
    }

    protected override void OnShutdown()
    {
        foreach (var subscription in _commandSubscriptions)
            subscription.Dispose();

        _commandSubscriptions.Clear();

        foreach (var texture in _ownedTextures)
        {
            if (texture.IsValid)
                Runtime.Services.Graphics.Textures.Destroy(texture);
        }

        _ownedTextures.Clear();
        _previousPositions.Clear();

        Console.WriteLine("BomberMan match stopped.");
    }
}