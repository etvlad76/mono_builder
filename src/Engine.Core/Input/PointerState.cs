using Engine.Core.Maths;

namespace Engine.Core.Input;

/// <summary>
/// Mouse state for one simulation step, in window pixels (Y down).
/// Pure data: the platform shell fills it, core and editor logic read it.
/// </summary>
public readonly struct PointerState
{
    public static readonly PointerState Empty = default;

    public PointerState(
        Vec2 position,
        bool leftHeld = false,
        bool rightHeld = false,
        bool middleHeld = false,
        bool leftPressed = false,
        float wheelDelta = 0f)
    {
        Position = position;
        LeftHeld = leftHeld;
        RightHeld = rightHeld;
        MiddleHeld = middleHeld;
        LeftPressed = leftPressed;
        WheelDelta = wheelDelta;
    }

    public Vec2 Position { get; }

    public bool LeftHeld { get; }

    public bool RightHeld { get; }

    public bool MiddleHeld { get; }

    /// <summary>Left button went down since the previous step.</summary>
    public bool LeftPressed { get; }

    /// <summary>Wheel movement this step, in notches. Positive is up/away from the user.</summary>
    public float WheelDelta { get; }

    public override string ToString() =>
        $"({Position.X:0}, {Position.Y:0}) L={LeftHeld} R={RightHeld} M={MiddleHeld}";
}
