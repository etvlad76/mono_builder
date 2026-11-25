namespace Engine.Core.Maths;

/// <summary>
/// Four-way facing. The numeric order matches the row order of the standard 2D skin
/// template (down, left, right, up), so <see cref="FacingExtensions.ToSkinRow"/> is the row index.
/// </summary>
public enum Facing
{
    Down = 0,
    Left = 1,
    Right = 2,
    Up = 3,
}

public static class FacingExtensions
{
    /// <summary>Dominant-axis facing for a movement delta. Zero deltas face <see cref="Facing.Down"/>.</summary>
    public static Facing FromDelta(Vec2 delta)
    {
        if (delta.IsZero)
        {
            return Facing.Down;
        }

        return MathF.Abs(delta.X) >= MathF.Abs(delta.Y)
            ? (delta.X >= 0f ? Facing.Right : Facing.Left)
            : (delta.Y >= 0f ? Facing.Down : Facing.Up);
    }

    /// <summary>One-cell step in this direction.</summary>
    public static GridPos Step(this Facing facing) => facing switch
    {
        Facing.Up => new GridPos(0, -1),
        Facing.Down => new GridPos(0, 1),
        Facing.Left => new GridPos(-1, 0),
        Facing.Right => new GridPos(1, 0),
        _ => new GridPos(0, 0),
    };

    public static Facing Opposite(this Facing facing) => facing switch
    {
        Facing.Up => Facing.Down,
        Facing.Down => Facing.Up,
        Facing.Left => Facing.Right,
        Facing.Right => Facing.Left,
        _ => facing,
    };

    /// <summary>Row of this facing inside a standard 2D skin template.</summary>
    public static int ToSkinRow(this Facing facing) => (int)facing;

    public static Facing FromSkinRow(int row) => row switch
    {
        1 => Facing.Left,
        2 => Facing.Right,
        3 => Facing.Up,
        _ => Facing.Down,
    };
}
