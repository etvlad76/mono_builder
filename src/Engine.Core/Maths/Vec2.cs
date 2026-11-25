namespace Engine.Core.Maths;

/// <summary>
/// Minimal 2D vector used across Engine.Core. Exists so game logic never depends on
/// Microsoft.Xna.Framework.Vector2; the runtime converts at the render boundary.
/// </summary>
public readonly struct Vec2 : IEquatable<Vec2>
{
    public static readonly Vec2 Zero = new(0f, 0f);
    public static readonly Vec2 One = new(1f, 1f);
    public static readonly Vec2 UnitX = new(1f, 0f);
    public static readonly Vec2 UnitY = new(0f, 1f);

    public Vec2(float x, float y)
    {
        X = x;
        Y = y;
    }

    public float X { get; }
    public float Y { get; }

    public float LengthSquared => X * X + Y * Y;
    public float Length => MathF.Sqrt(LengthSquared);
    public bool IsZero => X == 0f && Y == 0f;

    public Vec2 Normalized()
    {
        var length = Length;
        return length <= float.Epsilon ? Zero : new Vec2(X / length, Y / length);
    }

    public static Vec2 Lerp(Vec2 from, Vec2 to, float t) =>
        new(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t);

    public static float Distance(Vec2 a, Vec2 b) => (a - b).Length;

    public static Vec2 Round(Vec2 value) => new(MathF.Round(value.X), MathF.Round(value.Y));

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator -(Vec2 a) => new(-a.X, -a.Y);
    public static Vec2 operator *(Vec2 a, float scale) => new(a.X * scale, a.Y * scale);
    public static Vec2 operator *(float scale, Vec2 a) => new(a.X * scale, a.Y * scale);
    public static Vec2 operator /(Vec2 a, float scale) => new(a.X / scale, a.Y / scale);

    public bool Equals(Vec2 other) => X.Equals(other.X) && Y.Equals(other.Y);
    public override bool Equals(object? obj) => obj is Vec2 other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(X, Y);
    public override string ToString() => $"({X:0.###}, {Y:0.###})";

    public static bool operator ==(Vec2 a, Vec2 b) => a.Equals(b);
    public static bool operator !=(Vec2 a, Vec2 b) => !a.Equals(b);
}
