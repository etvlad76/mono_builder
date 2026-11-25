namespace Engine.Core.World;

/// <summary>
/// One flat layer of tiles on a grid. Layers are drawn and queried independently
/// (floor, walls, decoration), which keeps solidity composable.
/// </summary>
public sealed class TileLayer
{
    private readonly TileId[] _tiles;

    public TileLayer(string name, int width, int height)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Layers need a name.", nameof(name));
        }

        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Layer dimensions must be positive.");
        }

        Name = name;
        Width = width;
        Height = height;
        _tiles = new TileId[width * height];
    }

    public string Name { get; }

    public int Width { get; }

    public int Height { get; }

    public bool Visible { get; set; } = true;

    /// <summary>Row-major cell access, bounds checked.</summary>
    public TileId this[int x, int y]
    {
        get => _tiles[Index(x, y)];
        set => _tiles[Index(x, y)] = value;
    }

    public TileId this[Engine.Core.Maths.GridPos pos]
    {
        get => this[pos.X, pos.Y];
        set => this[pos.X, pos.Y] = value;
    }

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public void Fill(TileId id) => Array.Fill(_tiles, id);

    public TileId[] ToArray() => (TileId[])_tiles.Clone();

    /// <summary>Replaces every cell from a row-major array, as loaded from level JSON.</summary>
    public void Load(IReadOnlyList<TileId> tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);

        if (tiles.Count != _tiles.Length)
        {
            throw new ArgumentException($"Expected {_tiles.Length} tiles for layer '{Name}', got {tiles.Count}.", nameof(tiles));
        }

        for (var i = 0; i < _tiles.Length; i++)
        {
            _tiles[i] = tiles[i];
        }
    }

    public void Load(IReadOnlyList<int> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        if (values.Count != _tiles.Length)
        {
            throw new ArgumentException($"Expected {_tiles.Length} tiles for layer '{Name}', got {values.Count}.", nameof(values));
        }

        for (var i = 0; i < _tiles.Length; i++)
        {
            _tiles[i] = new TileId(values[i]);
        }
    }

    private int Index(int x, int y)
    {
        if (!InBounds(x, y))
        {
            throw new ArgumentOutOfRangeException(nameof(x), $"Cell [{x},{y}] is outside layer '{Name}' ({Width}x{Height}).");
        }

        return (y * Width) + x;
    }
}
