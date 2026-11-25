namespace Engine.Core.Skin;

/// <summary>Named animation clips the template reserves columns for.</summary>
public enum SkinClip
{
    /// <summary>Standing still; loops slowly.</summary>
    Idle = 0,

    /// <summary>Locomotion; advances with distance travelled.</summary>
    Walk = 1,

    /// <summary>One-shot action (windup, strike, recover).</summary>
    Interact = 2,

    /// <summary>One-shot state change for objects (lid opening, door swinging).</summary>
    State = 3,
}

/// <summary>A source rectangle inside a skin PNG, in pixels.</summary>
public readonly record struct SkinSourceRect(int X, int Y, int Width, int Height);
