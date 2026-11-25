namespace Engine.Core.Maths;

/// <summary>
/// Remembers where something was at the previous simulation step and where it is now,
/// so the renderer can draw at an in-between position using the fixed-step clock's alpha.
/// </summary>
public struct Interpolated2
{
    public Interpolated2(Vec2 value)
    {
        Previous = value;
        Current = value;
    }

    public Vec2 Previous { get; private set; }
    public Vec2 Current { get; private set; }

    /// <summary>Advances one simulation step. Call once per fixed update, not per render frame.</summary>
    public void Set(Vec2 value)
    {
        Previous = Current;
        Current = value;
    }

    /// <summary>Moves without interpolation (teleport, spawn, respawn).</summary>
    public void Snap(Vec2 value)
    {
        Previous = value;
        Current = value;
    }

    public Vec2 Sample(float alpha) => Vec2.Lerp(Previous, Current, alpha < 0f ? 0f : alpha > 1f ? 1f : alpha);
}
