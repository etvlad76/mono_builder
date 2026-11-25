namespace Engine.Core.Maths;

/// <summary>Integer cell coordinate in a tile grid. Y grows downward.</summary>
public readonly record struct GridPos(int X, int Y)
{
    public static GridPos FromWorld(Vec2 world, int tileSize) =>
        new((int)MathF.Floor(world.X / tileSize), (int)MathF.Floor(world.Y / tileSize));

    /// <summary>Top-left corner of the cell in world space.</summary>
    public Vec2 ToWorld(int tileSize) => new(X * tileSize, Y * tileSize);

    /// <summary>Centre of the cell in world space.</summary>
    public Vec2 ToWorldCenter(int tileSize) => new((X + 0.5f) * tileSize, (Y + 0.5f) * tileSize);

    public GridPos Offset(int dx, int dy) => new(X + dx, Y + dy);

    public int ManhattanDistanceTo(GridPos other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);

    public override string ToString() => $"[{X},{Y}]";
}
