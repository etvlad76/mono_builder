using Engine.Core.Maths;

namespace Engine.Core.World;

/// <summary>
/// A 2D tile world: a fixed grid of cells, split into named layers, with a catalog that
/// resolves tile types. Pure data plus queries; no rendering or collision resolution.
/// </summary>
public sealed class TileMap
{
    private readonly List<TileLayer> _layers = new();

    public TileMap(int width, int height, int tileSize = 16, TileCatalog? catalog = null)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Map dimensions must be positive.");
        }

        if (tileSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tileSize), tileSize, "Tile size must be positive.");
        }

        Width = width;
        Height = height;
        TileSize = tileSize;
        Catalog = catalog ?? new TileCatalog();
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Pixels per cell.</summary>
    public int TileSize { get; }

    public TileCatalog Catalog { get; }

    public IReadOnlyList<TileLayer> Layers => _layers;

    public TileLayer AddLayer(string name)
    {
        if (_layers.Any(layer => string.Equals(layer.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Layer '{name}' already exists.");
        }

        var layer = new TileLayer(name, Width, Height);
        _layers.Add(layer);
        return layer;
    }

    public TileLayer? FindLayer(string name) =>
        _layers.FirstOrDefault(layer => string.Equals(layer.Name, name, StringComparison.OrdinalIgnoreCase));

    public TileLayer GetLayer(int index) => _layers[index];

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public bool InBounds(GridPos pos) => InBounds(pos.X, pos.Y);

    public TileId GetTile(int x, int y, int layerIndex = 0) => _layers[layerIndex][x, y];

    public TileId GetTile(GridPos pos, int layerIndex = 0) => _layers[layerIndex][pos.X, pos.Y];

    public void SetTile(int x, int y, TileId id, int layerIndex = 0) => _layers[layerIndex][x, y] = id;

    /// <summary>
    /// True if any layer has a solid tile at this cell. Out-of-bounds cells count as solid,
    /// so actors cannot leave the map without explicit handling.
    /// </summary>
    public bool IsSolid(int x, int y)
    {
        if (!InBounds(x, y))
        {
            return true;
        }

        for (var i = 0; i < _layers.Count; i++)
        {
            if (Catalog.IsSolid(_layers[i][x, y]))
            {
                return true;
            }
        }

        return false;
    }

    public bool IsSolid(GridPos pos) => IsSolid(pos.X, pos.Y);

    /// <summary>World position of the centre of a cell.</summary>
    public Vec2 CellCenter(GridPos pos) => pos.ToWorldCenter(TileSize);

    /// <summary>Cell containing a world position.</summary>
    public GridPos CellAt(Vec2 world) => GridPos.FromWorld(world, TileSize);

    public IEnumerable<GridPos> Cells()
    {
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                yield return new GridPos(x, y);
            }
        }
    }
}
