namespace Engine.Core.World;

/// <summary>
/// Identifier of a tile type. <see cref="Empty"/> (0) means "nothing here".
/// Values are stable and are what level JSON stores.
/// </summary>
public readonly record struct TileId(int Value)
{
    public static readonly TileId Empty = new(0);

    public bool IsEmpty => Value == 0;

    public override string ToString() => IsEmpty ? "empty" : $"tile:{Value}";
}

/// <summary>Static description of a tile type: what it is called, whether it blocks, and how it is tagged.</summary>
public sealed record TileDefinition(TileId Id, string Name, bool Solid = false, string? Tag = null);
