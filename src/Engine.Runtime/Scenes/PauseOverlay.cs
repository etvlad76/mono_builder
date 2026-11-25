using Engine.Core.Audio;
using Engine.Core.Input;
using Engine.Core.Maths;
using Engine.Core.States;
using Engine.Core.Time;
using Engine.Runtime.Graphics;
using Microsoft.Xna.Framework;

namespace Engine.Runtime.Scenes;

/// <summary>
/// Pause menu overlay. Blocks updates and input to gameplay but still lets it draw,
/// which is exactly what <see cref="IGameState.BlocksDrawBelow"/> = false means.
/// </summary>
public sealed class PauseOverlay : GameState, IScreenDrawableState
{
    private readonly StateStack _stack;
    private readonly IInputSource _input;
    private readonly AudioDirector? _audio;

    public PauseOverlay(StateStack stack, IInputSource input, AudioDirector? audio = null)
    {
        _stack = stack ?? throw new ArgumentNullException(nameof(stack));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _audio = audio;
    }

    public override bool BlocksUpdateBelow => true;

    public override bool BlocksInputBelow => true;

    public override bool BlocksDrawBelow => false;

    // Pausing gameplay also pauses music and the beat clock, so resuming never leaves the two
    // out of step. One-shots in flight are cut so they do not ring over the menu.
    public override void Enter(in FrameTime time) => _audio?.SetPaused(true);

    public override void Exit() => _audio?.SetPaused(false);

    public override void Update(in FrameTime time)
    {
        if (_input.Current.WasPressed(InputButton.Pause) || _input.Current.WasPressed(InputButton.Cancel))
        {
            _stack.Pop();
        }
    }

    public void DrawScreen(SpriteRenderer renderer)
    {
        renderer.FillRect(new Rect(0, 0, renderer.ViewWidth, renderer.ViewHeight), new Color(8, 10, 16) * 0.55f);

        var panelWidth = 300f;
        var panelHeight = 76f;
        var panelX = (renderer.ViewWidth - panelWidth) * 0.5f;
        var panelY = (renderer.ViewHeight - panelHeight) * 0.5f;
        renderer.FillRect(new Rect(panelX, panelY, panelWidth, panelHeight), new Color(30, 36, 50) * 0.95f);

        // Pause glyph plus a placeholder label bar (no SpriteFont until the content pipeline exists).
        var glyphY = panelY + (panelHeight * 0.5f) - 10f;
        renderer.FillRect(new Rect(panelX + 30f, glyphY, 12f, 20f), Color.White);
        renderer.FillRect(new Rect(panelX + 50f, glyphY, 12f, 20f), Color.White);
        renderer.FillRect(new Rect(panelX + 90f, glyphY + 7f, 170f, 6f), new Color(150, 165, 190));
    }
}
