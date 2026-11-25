using Engine.Core.Maths;

namespace Engine.Core.Input;

/// <summary>Logical buttons the engine understands, independent of any physical device.</summary>
[Flags]
public enum InputButton
{
    None = 0,
    Up = 1 << 0,
    Down = 1 << 1,
    Left = 1 << 2,
    Right = 1 << 3,
    Confirm = 1 << 4,
    Cancel = 1 << 5,
    Pause = 1 << 6,
    Interact = 1 << 7,

    // Authoring tools. Kept in the same enum so one snapshot drives gameplay and the editor.
    EditorToggle = 1 << 8,
    Playtest = 1 << 9,
    Save = 1 << 10,
    Cycle = 1 << 11,
    Backspace = 1 << 12,
    Submit = 1 << 13,
    Escape = 1 << 14,
}

/// <summary>Held modifier keys. Read by tools that use chords such as Ctrl+S.</summary>
[Flags]
public enum InputModifiers
{
    None = 0,
    Ctrl = 1 << 0,
    Shift = 1 << 1,
    Alt = 1 << 2,
}

/// <summary>
/// Immutable per-step input state. Produced by a platform input source, consumed by core states.
/// </summary>
public readonly struct InputSnapshot
{
    public static readonly InputSnapshot Empty = new(InputButton.None, InputButton.None, InputButton.None, Vec2.Zero);

    public InputSnapshot(InputButton held, InputButton pressed, InputButton released, Vec2 moveAxis)
        : this(held, pressed, released, moveAxis, PointerState.Empty, string.Empty)
    {
    }

    public InputSnapshot(
        InputButton held,
        InputButton pressed,
        InputButton released,
        Vec2 moveAxis,
        PointerState pointer,
        string typedText)
    {
        Held = held;
        Pressed = pressed;
        Released = released;
        MoveAxis = moveAxis;
        Pointer = pointer;
        TypedText = typedText ?? string.Empty;
    }

    public InputButton Held { get; }

    /// <summary>Buttons that went down since the previous snapshot.</summary>
    public InputButton Pressed { get; }

    /// <summary>Buttons that came up since the previous snapshot.</summary>
    public InputButton Released { get; }

    /// <summary>Raw directional axis, components in -1..1. Not normalised, so diagonals are faster.</summary>
    public Vec2 MoveAxis { get; }

    public PointerState Pointer { get; }

    /// <summary>Characters typed this step, for text fields. Empty unless a field has focus.</summary>
    public string TypedText { get; }

    public bool IsHeld(InputButton button) => (Held & button) != 0;

    public bool WasPressed(InputButton button) => (Pressed & button) != 0;

    public bool WasReleased(InputButton button) => (Released & button) != 0;

    public override string ToString() => $"Held={Held}, Pressed={Pressed}, Axis={MoveAxis}";
}

/// <summary>Anything that can report the current input state. Implemented by the platform shell.</summary>
public interface IInputSource
{
    InputSnapshot Current { get; }
}
