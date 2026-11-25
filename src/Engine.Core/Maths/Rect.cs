namespace Engine.Core.Maths;

/// <summary>Axis-aligned rectangle in world space (Y down).</summary>
public readonly struct Rect
{
    public Rect(float x, float y, float width, float height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public float X { get; }
    public float Y { get; }
    public float Width { get; }
    public float Height { get; }

    public float Left => X;
    public float Top => Y;
    public float Right => X + Width;
    public float Bottom => Y + Height;
    public Vec2 Center => new(X + Width * 0.5f, Y + Height * 0.5f);

    public static Rect FromCenter(Vec2 center, float width, float height) =>
        new(center.X - width * 0.5f, center.Y - height * 0.5f, width, height);

    public static Rect FromCorners(Vec2 min, Vec2 max) =>
        new(min.X, min.Y, max.X - min.X, max.Y - min.Y);

    public bool Contains(Vec2 point) =>
        point.X >= Left && point.X < Right && point.Y >= Top && point.Y < Bottom;

    public bool Intersects(Rect other) =>
        Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;

    public override string ToString() => $"Rect({X:0.###}, {Y:0.###}, {Width:0.###}x{Height:0.###})";
}
