namespace Engine.Core.Maths;

/// <summary>
/// Screen/world transform for 2D views. Pure data: the runtime builds a matrix from it,
/// everything else converts with <see cref="ScreenToWorld"/> / <see cref="WorldToScreen"/>.
/// <para>
/// The camera position is the world point shown at the centre of the viewport, so panning
/// and zooming are independent of window size until the moment of conversion.
/// </para>
/// </summary>
public readonly struct Camera2D
{
    public const float MinZoom = 0.5f;
    public const float MaxZoom = 4f;

    /// <summary>Unzoomed view with the world origin at the viewport centre.</summary>
    public static readonly Camera2D Identity = new(Vec2.Zero, 1f);

    public Camera2D(Vec2 position, float zoom)
    {
        Position = position;
        Zoom = Math.Clamp(zoom, MinZoom, MaxZoom);
    }

    /// <summary>World point drawn at the viewport centre.</summary>
    public Vec2 Position { get; }

    public float Zoom { get; }

    public Vec2 ScreenToWorld(Vec2 screen, Vec2 viewport) =>
        Position + (screen - (viewport * 0.5f)) / Zoom;

    public Vec2 WorldToScreen(Vec2 world, Vec2 viewport) =>
        ((world - Position) * Zoom) + (viewport * 0.5f);

    /// <summary>Moves the view by a world-space delta.</summary>
    public Camera2D Moved(Vec2 worldDelta) => new(Position + worldDelta, Zoom);

    /// <summary>
    /// Zooms while keeping the world point under <paramref name="screenAnchor"/> fixed,
    /// which is what makes wheel-zoom feel like it targets the cursor.
    /// </summary>
    public Camera2D ZoomedAt(float zoom, Vec2 screenAnchor, Vec2 viewport)
    {
        var anchorWorld = ScreenToWorld(screenAnchor, viewport);
        var clamped = Math.Clamp(zoom, MinZoom, MaxZoom);
        var position = anchorWorld - ((screenAnchor - (viewport * 0.5f)) / clamped);
        return new Camera2D(position, clamped);
    }

    public override string ToString() => $"camera {Position} x{Zoom:0.##}";
}
