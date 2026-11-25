using System.Text;
using Engine.Core.Input;
using Engine.Core.Maths;
using Microsoft.Xna.Framework.Input;

namespace Engine.Runtime.Input;

/// <summary>
/// Captures the keyboard and mouse into a pure-data <see cref="InputSnapshot"/> once per simulation step.
/// Edges (pressed/released) are computed against the previous poll, so a press is seen by
/// exactly one fixed step even when several steps run in one render frame.
/// <para>
/// Typed characters arrive through the window's text-input event and are queued until the next
/// poll, which is what lets the editor's text fields see real characters instead of key codes.
/// </para>
/// </summary>
public sealed class KeyboardInputSource : IInputSource
{
    private readonly StringBuilder _typed = new();
    private InputButton _previous = InputButton.None;
    private MouseState _previousMouse;
    private bool _mouseInitialised;

    public InputSnapshot Current { get; private set; } = InputSnapshot.Empty;

    /// <summary>Queues a typed character for the next poll. Call from the window's TextInput event.</summary>
    public void PushText(char character)
    {
        if (!char.IsControl(character))
        {
            _typed.Append(character);
        }
    }

    public void Poll()
    {
        var keyboard = Keyboard.GetState();
        var mouse = Mouse.GetState();

        var modifiers = InputModifiers.None;
        if (keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl))
        {
            modifiers |= InputModifiers.Ctrl;
        }

        if (keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift))
        {
            modifiers |= InputModifiers.Shift;
        }

        if (keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt))
        {
            modifiers |= InputModifiers.Alt;
        }

        var held = ReadButtons(keyboard, modifiers);
        var pressed = held & ~_previous;
        var released = _previous & ~held;

        var axis = Vec2.Zero;
        if ((held & InputButton.Left) != 0)
        {
            axis -= Vec2.UnitX;
        }

        if ((held & InputButton.Right) != 0)
        {
            axis += Vec2.UnitX;
        }

        if ((held & InputButton.Up) != 0)
        {
            axis -= Vec2.UnitY;
        }

        if ((held & InputButton.Down) != 0)
        {
            axis += Vec2.UnitY;
        }

        var left = mouse.LeftButton == ButtonState.Pressed;
        var right = mouse.RightButton == ButtonState.Pressed;
        var middle = mouse.MiddleButton == ButtonState.Pressed;
        var wheel = _mouseInitialised ? (mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue) / 120f : 0f;

        var pointer = new PointerState(
            new Vec2(mouse.X, mouse.Y),
            left,
            right,
            middle,
            leftPressed: _mouseInitialised && left && _previousMouse.LeftButton == ButtonState.Released,
            wheelDelta: wheel);

        var typed = _typed.ToString();
        _typed.Clear();

        Current = new InputSnapshot(held, pressed, released, axis, pointer, typed);
        _previous = held;
        _previousMouse = mouse;
        _mouseInitialised = true;
    }

    private static InputButton ReadButtons(KeyboardState keyboard, InputModifiers modifiers)
    {
        var buttons = InputButton.None;

        if (keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up))
        {
            buttons |= InputButton.Up;
        }

        // Chord, not a key: Ctrl+S saves and must not also feed the S pan axis.
        var save = keyboard.IsKeyDown(Keys.S) && (modifiers & InputModifiers.Ctrl) != 0;

        if ((keyboard.IsKeyDown(Keys.S) && !save) || keyboard.IsKeyDown(Keys.Down))
        {
            buttons |= InputButton.Down;
        }

        if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left))
        {
            buttons |= InputButton.Left;
        }

        if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right))
        {
            buttons |= InputButton.Right;
        }

        if (keyboard.IsKeyDown(Keys.Space) || keyboard.IsKeyDown(Keys.Enter))
        {
            buttons |= InputButton.Confirm;
        }

        if (keyboard.IsKeyDown(Keys.E))
        {
            buttons |= InputButton.Interact;
        }

        if (keyboard.IsKeyDown(Keys.Escape) || keyboard.IsKeyDown(Keys.P))
        {
            buttons |= InputButton.Pause;
        }

        if (keyboard.IsKeyDown(Keys.X))
        {
            buttons |= InputButton.Cancel;
        }

        if (keyboard.IsKeyDown(Keys.F1))
        {
            buttons |= InputButton.EditorToggle;
        }

        if (keyboard.IsKeyDown(Keys.F5))
        {
            buttons |= InputButton.Playtest;
        }

        if (save)
        {
            buttons |= InputButton.Save;
        }

        if (keyboard.IsKeyDown(Keys.Tab))
        {
            buttons |= InputButton.Cycle;
        }

        if (keyboard.IsKeyDown(Keys.Back))
        {
            buttons |= InputButton.Backspace;
        }

        if (keyboard.IsKeyDown(Keys.Enter))
        {
            buttons |= InputButton.Submit;
        }

        if (keyboard.IsKeyDown(Keys.Escape))
        {
            buttons |= InputButton.Escape;
        }

        return buttons;
    }
}
