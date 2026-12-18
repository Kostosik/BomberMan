namespace GameProject.Game.Board;

public static class BoardFactory
{
    private static readonly string[] DefaultLayout =
    [
        "#############",
        "#S..+...+..S#",
        "#.#.#.#.#.#.#",
        "#.+.+.+.+.+.#",
        "#.#.#.#.#.#.#",
        "#.+.+...+.+.#",
        "#.#.#.#.#.#.#",
        "#.+.+.+.+.+.#",
        "#.#.#.#.#.#.#",
        "#S..+...+..S#",
        "#############"
    ];

    public static BoardDefinition CreateDefaultDefinition()
    {
        int height = DefaultLayout.Length;
        int width = DefaultLayout[0].Length;

        var cells = new BoardCellType[width * height];
        var spawnPoints = new List<BoardCoordinate>();

        for (int y = 0; y < height; y++)
        {
            if (DefaultLayout[y].Length != width)
                throw new InvalidOperationException(
                    "Arena rows must have equal width.");

            for (int x = 0; x < width; x++)
            {
                var coordinate = new BoardCoordinate(x, y);

                cells[y * width + x] = DefaultLayout[y][x] switch
                {
                    '#' => BoardCellType.Solid,
                    '+' => BoardCellType.Destructible,
                    '.' => BoardCellType.Empty,

                    'S' => AddSpawnPoint(
                        spawnPoints,
                        coordinate),

                    var symbol => throw new InvalidOperationException(
                        $"Unknown arena symbol '{symbol}'.")
                };
            }
        }

        ValidateLayout(width, height, cells, spawnPoints);

        return new BoardDefinition(
            width,
            height,
            cells,
            spawnPoints.ToArray());
    }

    public static BoardState CreateState(
        BoardDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return new BoardState(definition);
    }

    private static BoardCellType AddSpawnPoint(
        List<BoardCoordinate> spawnPoints,
        BoardCoordinate coordinate)
    {
        spawnPoints.Add(coordinate);
        return BoardCellType.Empty;
    }

    private static void ValidateLayout(
        int width,
        int height,
        BoardCellType[] cells,
        List<BoardCoordinate> spawnPoints)
    {
        if (width != 13 || height != 11)
            throw new InvalidOperationException(
                "Default arena must be 13x11.");

        if (spawnPoints.Count != 4)
            throw new InvalidOperationException(
                "Default arena must have exactly four spawn points.");

        BoardCellType GetCell(int x, int y) =>
            cells[y * width + x];

        // The perimeter must be indestructible.
        for (int x = 0; x < width; x++)
        {
            if (GetCell(x, 0) != BoardCellType.Solid ||
                GetCell(x, height - 1) != BoardCellType.Solid)
            {
                throw new InvalidOperationException(
                    "Arena perimeter must be solid.");
            }
        }

        for (int y = 0; y < height; y++)
        {
            if (GetCell(0, y) != BoardCellType.Solid ||
                GetCell(width - 1, y) != BoardCellType.Solid)
            {
                throw new InvalidOperationException(
                    "Arena perimeter must be solid.");
            }
        }

        // The cell layout must be symmetric on both axes.
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (GetCell(x, y) != GetCell(width - 1 - x, y) ||
                    GetCell(x, y) != GetCell(x, height - 1 - y))
                {
                    throw new InvalidOperationException(
                        "Arena layout must be symmetric.");
                }
            }
        }

        // Spawn points must also be symmetric.
        foreach (var spawn in spawnPoints)
        {
            var horizontalMirror = new BoardCoordinate(
                width - 1 - spawn.X,
                spawn.Y);

            var verticalMirror = new BoardCoordinate(
                spawn.X,
                height - 1 - spawn.Y);

            if (!spawnPoints.Contains(horizontalMirror) ||
                !spawnPoints.Contains(verticalMirror))
            {
                throw new InvalidOperationException(
                    "Spawn points must be symmetric.");
            }

            if (GetCell(spawn.X, spawn.Y) != BoardCellType.Empty)
                throw new InvalidOperationException(
                    "Spawn point must be empty.");

            int inwardX = spawn.X < width / 2 ? 1 : -1;
            int inwardY = spawn.Y < height / 2 ? 1 : -1;

            if (GetCell(spawn.X + inwardX, spawn.Y) != BoardCellType.Empty ||
                GetCell(spawn.X, spawn.Y + inwardY) != BoardCellType.Empty)
            {
                throw new InvalidOperationException(
                    "Spawn point must have two clear exit cells.");
            }
        }
    }
}