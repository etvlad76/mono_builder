using Engine.Core.Dialogue;
using Engine.Core.Input;
using Engine.Core.Maths;
using Engine.Core.States;
using Engine.Core.Time;
using Engine.Core.Ui;
using Engine.Runtime.Graphics;
using Engine.Runtime.Ui;

namespace Engine.Runtime.Scenes;

/// <summary>
/// The dialogue box, as a state-stack overlay: it blocks input only, so the world keeps
/// simulating and stays visible underneath while a conversation plays out.
/// <para>
/// Geometry, text and choices come from the core tree in <see cref="GameVars"/>-free form - this
/// class only maps runner state onto nodes and maps clicks back onto choice rows. The same solved
/// frames drive drawing and hit-testing.
/// </para>
/// </summary>
public sealed class DialogueOverlay : GameState, IScreenDrawableState
{
    private const string ChoicePrefix = "choice:";
    private const float BoxWidth = 720f;
    private const float Padding = 16f;
    private const float PortraitSize = 96f;
    private const float Gap = 16f;
    private const float BottomMargin = 24f;
    private const int Scale = 2;

    private readonly DialogueRunner _runner;
    private readonly StateStack _stack;
    private readonly IInputSource _input;

    /// <summary>Frames from the last solve, so a click is tested against what was drawn.</summary>
    private IReadOnlyList<UiFrame> _frames = Array.Empty<UiFrame>();

    public DialogueOverlay(DialogueRunner runner, StateStack stack, IInputSource input)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _stack = stack ?? throw new ArgumentNullException(nameof(stack));
        _input = input ?? throw new ArgumentNullException(nameof(input));
    }

    /// <summary>Viewport used for layout. Refreshed by the draw pass each frame.</summary>
    public Vec2 Viewport { get; set; } = new(960f, 576f);

    public override bool BlocksInputBelow => true;

    public override void Update(in FrameTime time)
    {
        _runner.Tick(time.DeltaSeconds);

        var input = _input.Current;
        var confirm = input.WasPressed(InputButton.Confirm)
            || input.WasPressed(InputButton.Submit)
            || input.WasPressed(InputButton.Interact);

        if (_runner.HasChoices)
        {
            if (input.WasPressed(InputButton.Up))
            {
                _runner.Move(-1);
            }

            if (input.WasPressed(InputButton.Down))
            {
                _runner.Move(1);
            }

            var hovered = ChoiceAt(input.Pointer.Position);
            if (hovered >= 0)
            {
                _runner.Select(hovered);
            }

            if (_runner.Revealed && (confirm || (input.Pointer.LeftPressed && hovered >= 0)))
            {
                _runner.Choose();
            }
        }
        else if (confirm || input.Pointer.LeftPressed)
        {
            // The first confirm finishes the reveal; the next one closes the line.
            _runner.Advance();
        }

        if (_runner.Finished)
        {
            _stack.Pop();
        }
    }

    public void DrawScreen(SpriteRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);

        Viewport = new Vec2(renderer.ViewWidth, renderer.ViewHeight);
        UiRenderer.Draw(renderer, Build());
    }

    /// <summary>Builds and solves the box, and remembers the frames for hit-testing.</summary>
    public IReadOnlyList<UiFrame> Build()
    {
        var node = _runner.Node;
        if (node is null)
        {
            _frames = Array.Empty<UiFrame>();
            return _frames;
        }

        var textWidth = BoxWidth - (Padding * 2f) - PortraitSize - Gap;
        var lines = TextLayout.Wrap(node.Text, textWidth, Scale);
        var revealed = TextLayout.Reveal(lines, _runner.VisibleChars);

        var panel = new UiNode(UiNodeKind.Panel)
        {
            Anchor = UiAnchor.Bottom,
            Pivot = UiAnchor.Bottom,
            Offset = new Vec2(0f, -BottomMargin),
            Size = new Vec2(BoxWidth, 0f),
            Padding = Padding,
            Spacing = 10f,
            Flow = UiFlow.Column,
        };

        var header = new UiNode(UiNodeKind.Panel)
        {
            Flow = UiFlow.Row,
            Spacing = Gap,
            Padding = 0f,
        };

        header.Add(new UiNode(UiNodeKind.Portrait)
        {
            SkinId = _runner.PortraitSkin,
            Size = new Vec2(PortraitSize, PortraitSize),
        });

        var text = new UiNode(UiNodeKind.Panel)
        {
            Flow = UiFlow.Column,
            Spacing = 6f,
            Padding = 0f,
            Size = new Vec2(textWidth, 0f),
        };

        text.Add(new UiNode(UiNodeKind.Label)
        {
            Text = _runner.SpeakerName.ToUpperInvariant(),
            Tone = UiTone.Accent,
            Scale = Scale,
        });

        text.Add(new UiNode(UiNodeKind.Label)
        {
            Text = string.Join('\n', revealed),
            Tone = UiTone.Text,
            Scale = Scale,
        });

        header.Add(text);
        panel.Add(header);

        if (_runner.HasChoices)
        {
            var choices = new UiNode(UiNodeKind.Panel)
            {
                Flow = UiFlow.Column,
                Spacing = 4f,
                Padding = 0f,
            };

            for (var i = 0; i < _runner.Choices.Count; i++)
            {
                choices.Add(new UiNode(UiNodeKind.Row)
                {
                    Id = ChoicePrefix + i,
                    Text = _runner.Choices[i].Text,
                    Highlighted = i == _runner.Selected,
                    Padding = 6f,
                    Scale = Scale,
                });
            }

            panel.Add(choices);
        }

        _frames = UiLayout.Solve(panel, Viewport);
        return _frames;
    }

    /// <summary>Index of the choice row under a screen point, or -1.</summary>
    private int ChoiceAt(Vec2 point)
    {
        foreach (var frame in _frames)
        {
            if (!frame.Id.StartsWith(ChoicePrefix, StringComparison.Ordinal) || !frame.Bounds.Contains(point))
            {
                continue;
            }

            return int.TryParse(frame.Id.AsSpan(ChoicePrefix.Length), out var index) ? index : -1;
        }

        return -1;
    }
}
