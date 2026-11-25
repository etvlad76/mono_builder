namespace Engine.Core.World;

/// <summary>
/// Registry of tile definitions. The grid stores only <see cref="TileId"/> values, so
/// solidity and tags live here once per tile type instead of once per cell.
/// </summary>
public sealed class TileCatalog
{
    private readonly Dictionary<int, TileDefinition> _definitions = new();

    public int Count => _definitions.Count;

    public IReadOnlyCollection<TileDefinition> All => _definitions.Values;

    /// <summary>Adds a tile type. Defining the same id twice is an authoring mistake and throws.</summary>
    public TileCatalog Define(TileDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (definition.Id.IsEmpty)
        {
            throw new ArgumentException("Tile id 0 is reserved for empty cells.", nameof(definition));
        }

        if (string.IsNullOrWhiteSpace(definition.Name))
        {
            throw new ArgumentException("Tile definitions need a name.", nameof(definition));
        }

        if (!_definitions.TryAdd(definition.Id.Value, definition))
        {
            throw new InvalidOperationException($"Tile id {definition.Id.Value} is already defined.");
        }

        return this;
    }

    public TileCatalog Define(int id, string name, bool solid = false, string? tag = null) =>
        Define(new TileDefinition(new TileId(id), name, solid, tag));

    public bool TryGet(TileId id, out TileDefinition definition) => _definitions.TryGetValue(id.Value, out definition!);

    public TileDefinition Get(TileId id) =>
        _definitions.TryGetValue(id.Value, out var definition)
            ? definition
            : throw new KeyNotFoundException($"Tile id {id.Value} is not defined in the catalog.");

    /// <summary>Unknown and empty tiles are not solid.</summary>
    public bool IsSolid(TileId id) => _definitions.TryGetValue(id.Value, out var definition) && definition.Solid;
}
