using Engine.Core.Maths;

namespace Engine.Core.Ui;

/// <summary>Where a root UI node sits inside the viewport, and which of its own corners it pivots on.</summary>
public enum UiAnchor
{
    TopLeft,
    Top,
    TopRight,
    Left,
    Center,
    Right,
    BottomLeft,
    Bottom,
    BottomRight,
}

public static class UiAnchorExtensions
{
    /// <summary>The point of a rectangle this anchor names.</summary>
    public static Vec2 PointOn(this UiAnchor anchor, Rect rect) => anchor switch
    {
        UiAnchor.TopLeft => new Vec2(rect.Left, rect.Top),
        UiAnchor.Top => new Vec2(rect.Center.X, rect.Top),
        UiAnchor.TopRight => new Vec2(rect.Right, rect.Top),
        UiAnchor.Left => new Vec2(rect.Left, rect.Center.Y),
        UiAnchor.Center => rect.Center,
        UiAnchor.Right => new Vec2(rect.Right, rect.Center.Y),
        UiAnchor.BottomLeft => new Vec2(rect.Left, rect.Bottom),
        UiAnchor.Bottom => new Vec2(rect.Center.X, rect.Bottom),
        UiAnchor.BottomRight => new Vec2(rect.Right, rect.Bottom),
        _ => rect.Center,
    };

    /// <summary>The fraction of a size this anchor names: (0,0) top-left to (1,1) bottom-right.</summary>
    public static Vec2 Fraction(this UiAnchor anchor) => anchor switch
    {
        UiAnchor.TopLeft => Vec2.Zero,
        UiAnchor.Top => new Vec2(0.5f, 0f),
        UiAnchor.TopRight => new Vec2(1f, 0f),
        UiAnchor.Left => new Vec2(0f, 0.5f),
        UiAnchor.Center => new Vec2(0.5f, 0.5f),
        UiAnchor.Right => new Vec2(1f, 0.5f),
        UiAnchor.BottomLeft => new Vec2(0f, 1f),
        UiAnchor.Bottom => new Vec2(0.5f, 1f),
        UiAnchor.BottomRight => new Vec2(1f, 1f),
        _ => new Vec2(0.5f, 0.5f),
    };
}
