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
using GameProject.Game.Bonuses;
using GameProject.Game.Explosions;
using GameProject.Game.Match;
using GameProject.Game.Players;
using GameProject.Game.Session;
using GameProject.Game.Visuals;

namespace GameProject;

internal sealed class BrowserGame : EngineGame
{
    private readonly TextureData _players34TextureData;
    private ReadOnlyQuery<BonusComponent> _bonuses;

    private TextureAtlas _bonusAtlas = null!;
    private readonly ExplosionVisualState _explosionVisualState = new();

    private TextureAtlas _flameAtlas = null!;
    private TextureHandle _debrisTexture;

    private TextureAtlas _players34Atlas = null!;
    private const int GrassTileCount = 4;

    private const int SolidWallTileIndex = 4;
    private const int DestructibleBlockTileIndex = 5;

    private const int Player1IdleTileIndex = 6;
    private const int Player2IdleTileIndex = 7;
    private const int BombTileIndex = 8;

    private const int Player1WalkATileIndex = 9;
    private const int Player1WalkBTileIndex = 10;

    private const int Player2WalkATileIndex = 11;
    private const int Player2WalkBTileIndex = 12;

    private const int BombFlashTileIndex = 13;

    private const int ArenaTileCount = 14;

    private const double PlayerAnimationFrameDuration = 0.14;

    private const float TileSize = 48.0f;

    private const int Player1TileIndex = 6;
    private const int Player2TileIndex = 7;

    private const float PlayerSize = 32.0f;
    private const float BombSize = 24.0f;

    // Время анимации каждого игрока.
    // Это локальное состояние отрисовки, не игровая симуляция.
    private readonly Dictionary<int, double> _playerAnimationTimes = new();

    // Время последнего Update для визуальных анимаций.
    private double _frameDeltaSeconds;

    // Общее визуальное время, используемое для анимации фитилей.
    private double _visualTimeSeconds;

    private GameSession _session = null!;
    private BoardPhysicsMap _boardPhysics = null!;
    private readonly List<(int PlayerId, PlayerInputActions Actions)>
        _playerActions = new();

    private readonly List<PlayerInputController> _playerInputs = new();

    private ReadOnlyQuery<BombComponent> _bombs;

    private readonly Dictionary<int, FixedVector2> _previousPositions = new();

    private readonly List<CommandHandlerSubscription> _commandSubscriptions = new();

    private readonly List<TextureHandle> _ownedTextures = new();
    private readonly TextureData _arenaTextureData;

    private TextureAtlas _arenaAtlas = null!;

    public BrowserGame(
        EngineRuntime runtime,
        TextureData arenaTextureData,
        TextureData players34TextureData)
        : base(runtime)
    {
        ArgumentNullException.ThrowIfNull(arenaTextureData);
        ArgumentNullException.ThrowIfNull(players34TextureData);

        _arenaTextureData = arenaTextureData;
        _players34TextureData = players34TextureData;
    }

    protected override void ConfigureRuntime()
    {
        var world = Runtime.EcsWorld;

        // Создаём начальное игровое состояние до Runtime.Initialize().
        _session = new GameSession(
            world,
            [1, 2, 3, 4],
            Fixed32.FromInt(4));

        _boardPhysics = new BoardPhysicsMap(
            world,
            _session.Board);

        // Runtime уже зарегистрировал ECS World и остальные
        // собственные детерминированные состояния.
        Runtime.Simulation.RegisterDeterministicState(_session.Board);
        Runtime.Simulation.RegisterDeterministicState(_session.Match);

        // Привязки локальных игроков.
        var playerBindings = new[]
        {
            (PlayerId: 1, Up: "Keyboard.W", Down: "Keyboard.S",
                Left: "Keyboard.A", Right: "Keyboard.D", Bomb: "Keyboard.Space"),

            (PlayerId: 2, Up: "Keyboard.Up", Down: "Keyboard.Down",
                Left: "Keyboard.Left", Right: "Keyboard.Right", Bomb: "Keyboard.Enter"),

            (PlayerId: 3, Up: "Keyboard.T", Down: "Keyboard.G",
                Left: "Keyboard.F", Right: "Keyboard.H", Bomb: "Keyboard.R"),

            (PlayerId: 4, Up: "Keyboard.I", Down: "Keyboard.K",
                Left: "Keyboard.J", Right: "Keyboard.L", Bomb: "Keyboard.P")
        };

        foreach (var binding in playerBindings)
        {
            var actions = new PlayerInputActions(
                binding.PlayerId,
                InputActions,
                binding.Up,
                binding.Down,
                binding.Left,
                binding.Right,
                binding.Bomb);

            _playerActions.Add((binding.PlayerId, actions));
        }

        // Обработчики команд регистрируются до запуска Simulation.
        _commandSubscriptions.Add(
            Runtime.Simulation.CommandDispatcher.Register(
                new MovePlayerCommandHandler(world, _session.Match)));

        _commandSubscriptions.Add(
            Runtime.Simulation.CommandDispatcher.Register(
                new PlaceBombCommandHandler(world, _session.Match)));

        // Общий результат всех взрывов одного фиксированного шага.
        var explosionResult = new ExplosionBatchResult();

        var bonusRandom = new BonusDropRandomState(
    unchecked((ulong)Random.Shared.NextInt64()));

        Runtime.Simulation.RegisterDeterministicState(bonusRandom);

        // Запрос будет разрешать хранилище динамически,
        // когда в ECS появятся первые бомбы.
        _bombs = world.QueryBuilder()
            .BuildReadOnly<BombComponent>();
        _bonuses = world.QueryBuilder()
            .BuildReadOnly<BonusComponent>();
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
            new ExplosionVisualCaptureSystem(
                world,
                _session.Board,
                explosionResult,
                _explosionVisualState,
                TileSize),
            SystemPhase.FixedUpdate)
            .After<ExplosionSystem>()
            .Before<DamageSystem>();

        Runtime.Scheduler.Add(
            new DamageSystem(
                world,
                _session.Board.Height,
                explosionResult),
            SystemPhase.FixedUpdate)
            .After<ExplosionSystem>();

        Runtime.Scheduler.Add(
            new BonusDropSystem(
                world,
                _session.Board,
                explosionResult,
                bonusRandom),
            SystemPhase.FixedUpdate)
            .After<DamageSystem>()
            .Before<BlockDestructionSystem>();

        Runtime.Scheduler.Add(
            new BlockDestructionSystem(
                _session.Board,
                explosionResult,
                _boardPhysics),
            SystemPhase.FixedUpdate)
            .After<DamageSystem>();

        Runtime.Scheduler.Add(
            new BonusPickupSystem(
                world,
                _session.Match,
                _session.Board.Height),
            SystemPhase.FixedUpdate)
            .After<BlockDestructionSystem>()
            .Before<BombRemovalSystem>();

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
        foreach (var binding in _playerActions)
        {
            _playerInputs.Add(
                new PlayerInputController(
                    binding.PlayerId,
                    Runtime.Services.Input,
                    Runtime.Simulation,
                    binding.Actions));
        }

        CreateTextures();
        ConfigureCamera();

        // Сохраняем исходные позиции для интерполяции.
        foreach (var player in _session.Players)
        {
            var position = Runtime.EcsWorld
                .GetReadOnly<WorldTransform2D>(player.Value)
                .Position;
            _playerAnimationTimes[player.Key] = 0.0;
            _previousPositions[player.Key] = position;
        }

        _session.BeginPreparing();
        _session.Start();

        Console.WriteLine("BomberMan match started.");
    }

    protected override void OnUpdate(TimeSnapshot time)
    {
        _frameDeltaSeconds = System.Math.Clamp(
            time.Delta.TotalSeconds,
            0.0,
            0.1);

        _visualTimeSeconds += _frameDeltaSeconds;

        _explosionVisualState.Update((float)_frameDeltaSeconds);

        if (_session.Match.Phase != MatchPhase.Running)
            return;

        foreach (var input in _playerInputs)
            input.Update();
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
        RenderExplosionEffects();
        RenderBonuses();
    }

    private void CreateTextures()
    {
        var arenaTexture =
            Runtime.Services.Graphics.Textures.Create(_arenaTextureData);

        _ownedTextures.Add(arenaTexture);

        _arenaAtlas = new TextureAtlas(
            arenaTexture,
            _arenaTextureData.Description,
            tileWidth: 24,
            tileHeight: 24);

        if (_arenaAtlas.Count != ArenaTileCount)
        {
            throw new InvalidDataException(
                $"Expected {ArenaTileCount} arena tiles, found {_arenaAtlas.Count}.");
        }

        var players34Texture =
    Runtime.Services.Graphics.Textures.Create(_players34TextureData);

        _ownedTextures.Add(players34Texture);

        _players34Atlas = new TextureAtlas(
            players34Texture,
            _players34TextureData.Description,
            tileWidth: 24,
            tileHeight: 24);

        if (_players34Atlas.Count != 6)
        {
            throw new InvalidDataException(
                $"Expected 6 player tiles, found {_players34Atlas.Count}.");
        }

        var flameData = CreateFlameAtlasData();

        var flameTexture =
            Runtime.Services.Graphics.Textures.Create(flameData);

        _ownedTextures.Add(flameTexture);

        _flameAtlas = new TextureAtlas(
            flameTexture,
            flameData.Description,
            tileWidth: 24,
            tileHeight: 24);

        if (_flameAtlas.Count != ExplosionVisualState.FlameFrameCount)
        {
            throw new InvalidDataException(
                $"Expected {ExplosionVisualState.FlameFrameCount} flame frames, " +
                $"found {_flameAtlas.Count}.");
        }

        var debrisData = CreateDebrisTextureData();

        _debrisTexture =
            Runtime.Services.Graphics.Textures.Create(debrisData);

        _ownedTextures.Add(_debrisTexture);

        var bonusTextureData = CreateBonusAtlasData();

        var bonusTexture =
            Runtime.Services.Graphics.Textures.Create(bonusTextureData);

        _ownedTextures.Add(bonusTexture);

        _bonusAtlas = new TextureAtlas(
            bonusTexture,
            bonusTextureData.Description,
            tileWidth: 24,
            tileHeight: 24);

        if (_bonusAtlas.Count != 3)
        {
            throw new InvalidDataException(
                $"Expected 3 bonus tiles, found {_bonusAtlas.Count}.");
        }
    }


    private static TextureData CreateBonusAtlasData()
    {
        const int tileSize = 24;
        const int tileCount = 3;

        int width = tileSize * tileCount;
        int height = tileSize;

        var pixels = new byte[width * height * 4];

        for (int tile = 0; tile < tileCount; tile++)
        {
            for (int y = 0; y < tileSize; y++)
            {
                for (int x = 0; x < tileSize; x++)
                {
                    float dx = x - 11.5f;
                    float dy = y - 11.5f;
                    float distanceSquared = dx * dx + dy * dy;

                    if (distanceSquared > 100.0f)
                        continue;

                    byte red;
                    byte green;
                    byte blue;

                    if (distanceSquared >= 72.0f)
                    {
                        red = 255;
                        green = 205;
                        blue = 90;
                    }
                    else
                    {
                        (red, green, blue) = tile switch
                        {
                            0 => ((byte)105, (byte)38, (byte)32),
                            1 => ((byte)130, (byte)52, (byte)18),
                            2 => ((byte)20, (byte)75, (byte)120),
                            _ => throw new InvalidOperationException()
                        };
                    }

                    SetBonusPixel(
                        pixels,
                        width,
                        tile * tileSize + x,
                        y,
                        red,
                        green,
                        blue,
                        255);

                    DrawBonusSymbol(
                        pixels,
                        width,
                        tile,
                        tile * tileSize + x,
                        y);
                }
            }
        }

        var description = new TextureDescription(
            width,
            height,
            TextureFormat.Rgba8)
        {
            ColorSpace = TextureColorSpace.Srgb,
            Sampler = TextureSamplerDescription.Default
        };

        return new TextureData(description, pixels);
    }

    private static void DrawBonusSymbol(
        byte[] pixels,
        int textureWidth,
        int tile,
        int textureX,
        int y)
    {
        int x = textureX % 24;

        switch (tile)
        {
            case 0:
                {
                    // Тёмный корпус бомбы.
                    int dx = x - 11;
                    int dy = y - 13;

                    if (dx * dx + dy * dy <= 25)
                    {
                        SetBonusPixel(
                            pixels, textureWidth,
                            textureX, y,
                            24, 24, 30, 255);
                    }

                    // Блик.
                    if (x is 9 or 10 && y is 11 or 12)
                    {
                        SetBonusPixel(
                            pixels, textureWidth,
                            textureX, y,
                            210, 210, 220, 255);
                    }

                    // Фитиль.
                    if ((x == 14 && y is 7 or 8) ||
                        (x == 15 && y == 6) ||
                        (x == 16 && y == 5))
                    {
                        SetBonusPixel(
                            pixels, textureWidth,
                            textureX, y,
                            255, 215, 90, 255);
                    }

                    break;
                }

            case 1:
                {
                    if (y < 5 || y > 19)
                        break;

                    int distanceFromCenter = Math.Abs(x - 12);

                    int outerWidth = y < 9
                        ? y - 5
                        : 7 - (y - 9) / 3;

                    outerWidth = Math.Clamp(outerWidth, 1, 6);

                    if (distanceFromCenter <= outerWidth)
                    {
                        SetBonusPixel(
                            pixels, textureWidth,
                            textureX, y,
                            255, 105, 20, 255);
                    }

                    int innerWidth = Math.Max(0, outerWidth - 2);

                    if (y >= 11 &&
                        y <= 18 &&
                        distanceFromCenter <= innerWidth)
                    {
                        SetBonusPixel(
                            pixels, textureWidth,
                            textureX, y,
                            255, 225, 95, 255);
                    }

                    break;
                }

            case 2:
                {
                    // Две стрелки, символизирующие скорость.
                    int distanceFromCenter = Math.Abs(y - 12);

                    if (x == 7 + distanceFromCenter ||
                        x == 14 + distanceFromCenter)
                    {
                        SetBonusPixel(
                            pixels, textureWidth,
                            textureX, y,
                            235, 250, 255, 255);
                    }

                    break;
                }
        }
    }

    private static void SetBonusPixel(
        byte[] pixels,
        int width,
        int x,
        int y,
        byte red,
        byte green,
        byte blue,
        byte alpha)
    {
        int index = (y * width + x) * 4;

        pixels[index] = red;
        pixels[index + 1] = green;
        pixels[index + 2] = blue;
        pixels[index + 3] = alpha;
    }

    private void RenderBonuses()
    {
        foreach (var item in _bonuses)
        {
            ref readonly var bonus = ref item.Component;

            int tileIndex = bonus.Type switch
            {
                BonusType.BombCapacity => 0,
                BonusType.BlastRadius => 1,
                BonusType.MovementSpeed => 2,
                _ => throw new ArgumentOutOfRangeException()
            };

            float centerX =
                (bonus.Cell.X + 0.5f) * TileSize;

            float centerY =
                (_session.Board.Height - bonus.Cell.Y - 0.5f)
                * TileSize;

            // Небольшое покачивание бонуса над поверхностью.
            float bob = MathF.Sin(
                (float)_visualTimeSeconds * 4.0f +
                bonus.Cell.X * 0.7f +
                bonus.Cell.Y * 0.5f) * 2.0f;

            const float size = 28.0f;

            DrawAtlasTile(
                _bonusAtlas,
                tileIndex,
                centerX - size * 0.5f,
                centerY - size * 0.5f + bob,
                size,
                size);
        }
    }

    private static TextureData CreateFlameAtlasData()
    {
        const int tileSize = 24;
        const int frameCount = ExplosionVisualState.FlameFrameCount;

        int width = tileSize * frameCount;
        int height = tileSize;

        var pixels = new byte[width * height * 4];

        for (int frame = 0; frame < frameCount; frame++)
        {
            float frameAlpha = frame switch
            {
                0 => 1.0f,
                1 => 0.90f,
                2 => 0.68f,
                _ => 0.38f
            };

            for (int y = 0; y < tileSize; y++)
            {
                for (int x = 0; x < tileSize; x++)
                {
                    float vertical = (y + 0.5f) / tileSize;

                    float normalizedX =
                        ((x + 0.5f) / tileSize) * 2.0f - 1.0f;

                    float centerShift =
                        MathF.Sin(vertical * 6.0f + frame * 1.15f) * 0.075f;

                    float halfWidth =
                        0.045f + 0.40f * MathF.Pow(vertical, 0.72f);

                    halfWidth +=
                        MathF.Sin((x + frame * 2) * 0.8f) * 0.012f;

                    float distance =
                        MathF.Abs(normalizedX - centerShift) / halfWidth;

                    if (distance >= 1.0f)
                        continue;

                    float edgeAlpha =
                        Math.Clamp((1.0f - distance) * 5.0f, 0.0f, 1.0f);

                    float verticalAlpha =
                        Math.Clamp(vertical * 8.0f, 0.0f, 1.0f);

                    float alpha =
                        edgeAlpha * verticalAlpha * frameAlpha;

                    byte green;
                    byte blue;

                    if (distance > 0.72f)
                    {
                        green = 72;
                        blue = 8;
                    }
                    else if (distance > 0.43f)
                    {
                        green = 135;
                        blue = 5;
                    }
                    else if (distance > 0.19f)
                    {
                        green = 210;
                        blue = 30;
                    }
                    else
                    {
                        green = 248;
                        blue = 170;
                    }

                    int textureX = frame * tileSize + x;

                    SetRgbaPixel(
                        pixels,
                        width,
                        textureX,
                        y,
                        255,
                        green,
                        blue,
                        (byte)Math.Clamp(
                            (int)(alpha * 255.0f),
                            0,
                            255));
                }
            }
        }

        return CreateEffectTextureData(width, height, pixels);
    }

    private static TextureData CreateDebrisTextureData()
    {
        const int size = 8;

        var pixels = new byte[size * size * 4];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inside =
                    x >= 1 && x <= 6 &&
                    y >= 2 && y <= 5;

                if (!inside)
                    continue;

                bool border =
                    x == 1 || x == 6 ||
                    y == 2 || y == 5;

                byte red;
                byte green;
                byte blue;

                if (border)
                {
                    red = 85;
                    green = 42;
                    blue = 20;
                }
                else if (y == 3)
                {
                    red = 205;
                    green = 135;
                    blue = 65;
                }
                else
                {
                    red = 145;
                    green = 82;
                    blue = 37;
                }

                SetRgbaPixel(
                    pixels,
                    size,
                    x,
                    y,
                    red,
                    green,
                    blue,
                    255);
            }
        }

        return CreateEffectTextureData(size, size, pixels);
    }

    private static TextureData CreateEffectTextureData(
        int width,
        int height,
        byte[] pixels)
    {
        var description = new TextureDescription(
            width,
            height,
            TextureFormat.Rgba8)
        {
            ColorSpace = TextureColorSpace.Srgb,
            Sampler = TextureSamplerDescription.Default
        };

        return new TextureData(description, pixels);
    }

    private static void SetRgbaPixel(
        byte[] pixels,
        int textureWidth,
        int x,
        int y,
        byte red,
        byte green,
        byte blue,
        byte alpha)
    {
        int index = (y * textureWidth + x) * 4;

        pixels[index] = red;
        pixels[index + 1] = green;
        pixels[index + 2] = blue;
        pixels[index + 3] = alpha;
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
                int floorTileIndex = (x * 3 + y * 5) % GrassTileCount;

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
                        SolidWallTileIndex,
                        left,
                        bottom,
                        TileSize,
                        TileSize);
                }
                else if (cell == BoardCellType.Destructible)
                {
                    DrawArenaTile(
                        DestructibleBlockTileIndex,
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
        DrawAtlasTile(
            _arenaAtlas,
            tileIndex,
            x,
            y,
            width,
            height);
    }

    private void DrawAtlasTile(
        TextureAtlas atlas,
        int tileIndex,
        float x,
        float y,
        float width,
        float height)
    {
        var region = atlas.GetRegion(tileIndex);

        Runtime.Services.Graphics.Submit(
            new DrawWorldTextureData(
                atlas.Texture,
                new Vector2(x, y),
                new Vector2(width, height),
                region.UV));
    }


    private void RenderExplosionEffects()
    {
        foreach (var flame in _explosionVisualState.Flames)
        {
            float age =
                flame.AgeSeconds - flame.StartDelaySeconds;

            if (age < 0.0f ||
                age >= ExplosionVisualState.FlameLifetimeSeconds)
            {
                continue;
            }

            int frameIndex = Math.Clamp(
                (int)(age / ExplosionVisualState.FlameFrameDurationSeconds),
                0,
                ExplosionVisualState.FlameFrameCount - 1);

            float pulse =
                1.0f + 0.035f * MathF.Sin(
                    age * 34.0f +
                    flame.Cell.X * 0.7f +
                    flame.Cell.Y * 0.4f);

            float size = TileSize * 0.92f * pulse;

            float centerX =
                (flame.Cell.X + 0.5f) * TileSize;

            float centerY =
                (_session.Board.Height - flame.Cell.Y - 0.5f) * TileSize;

            DrawAtlasTile(
                _flameAtlas,
                frameIndex,
                centerX - size * 0.5f,
                centerY - size * 0.5f,
                size,
                size);
        }

        foreach (var particle in _explosionVisualState.Debris)
        {
            float normalizedAge = Math.Clamp(
                particle.AgeSeconds /
                    ExplosionVisualState.DebrisLifetimeSeconds,
                0.0f,
                1.0f);

            // Частицы постепенно уменьшаются.
            float scale = 1.0f - normalizedAge;

            float width = particle.Size * 1.3f * scale;
            float height = particle.Size * 0.72f * scale;

            if (width < 0.5f || height < 0.5f)
                continue;

            Runtime.Services.Graphics.Submit(
                new DrawWorldTextureData(
                    _debrisTexture,
                    new Vector2(
                        particle.X - width * 0.5f,
                        particle.Y - height * 0.5f),
                    new Vector2(width, height),
                    new Rectangle(0, 0, 1, 1),
                    RotationDegrees: particle.RotationDegrees));
        }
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

            float remainingFuse = bomb.FuseRemaining.ToFloat();

            // По мере приближения взрыва учащаем мигание.
            double flashInterval = remainingFuse switch
            {
                > 2.0f => 0.45,
                > 1.0f => 0.20,
                _ => 0.08
            };

            bool isFlashing =
                ((long)(_visualTimeSeconds / flashInterval) & 1L) != 0;

            int tileIndex = isFlashing
                ? BombFlashTileIndex
                : BombTileIndex;

            DrawArenaTile(
                tileIndex,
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

            TextureAtlas playerAtlas;

            int idleTileIndex;
            int walkATileIndex;
            int walkBTileIndex;

            switch (state.PlayerSlot)
            {
                case 0:
                    playerAtlas = _arenaAtlas;
                    idleTileIndex = 6;
                    walkATileIndex = 9;
                    walkBTileIndex = 10;
                    break;

                case 1:
                    playerAtlas = _arenaAtlas;
                    idleTileIndex = 7;
                    walkATileIndex = 11;
                    walkBTileIndex = 12;
                    break;

                case 2:
                    playerAtlas = _players34Atlas;
                    idleTileIndex = 0;
                    walkATileIndex = 1;
                    walkBTileIndex = 2;
                    break;

                case 3:
                    playerAtlas = _players34Atlas;
                    idleTileIndex = 3;
                    walkATileIndex = 4;
                    walkBTileIndex = 5;
                    break;

                default:
                    throw new InvalidOperationException(
                        $"Unsupported player slot: {state.PlayerSlot}.");
            }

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

            bool isMoving =
                current.X != previous.X ||
                current.Y != previous.Y;

            int tileIndex;

            if (!isMoving)
            {
                _playerAnimationTimes[player.Key] = 0.0;
                tileIndex = idleTileIndex;
            }
            else
            {
                double animationTime =
                    _playerAnimationTimes.TryGetValue(
                        player.Key,
                        out var elapsed)
                            ? elapsed + _frameDeltaSeconds
                            : _frameDeltaSeconds;

                _playerAnimationTimes[player.Key] = animationTime;

                int animationFrame =
                    (int)(animationTime / PlayerAnimationFrameDuration) % 2;

                tileIndex = animationFrame == 0
                    ? walkATileIndex
                    : walkBTileIndex;
            }

            DrawAtlasTile(
                playerAtlas,
                tileIndex,
                centerX - PlayerSize * 0.5f,
                centerY - PlayerSize * 0.5f,
                PlayerSize,
                PlayerSize);
        }
    }

    protected override void OnShutdown()
    {
        foreach (var subscription in _commandSubscriptions)
            subscription.Dispose();

        _commandSubscriptions.Clear();
        _playerAnimationTimes.Clear();
        _explosionVisualState.Clear();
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