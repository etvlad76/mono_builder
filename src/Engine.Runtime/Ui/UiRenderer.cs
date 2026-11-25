using Engine.Core.Maths;
using Engine.Core.Skin;
using Engine.Core.Ui;
using Engine.Runtime.Editor;
using Engine.Runtime.Graphics;
using Microsoft.Xna.Framework;

namespace Engine.Runtime.Ui;

/// <summary>
/// Draws solved <see cref="UiFrame"/>s. This is the only place UI data becomes pixels, so the
/// core tree never needs to know what a colour or a sprite batch is.
/// </summary>
public static class UiRenderer
{
    private static readonly Color Panel = new Color(16, 20, 28) * 0.92f;
    private static readonly Color Edge = new Color(74, 86, 110);
    private static readonly Color Text = new Color(226, 232, 244);
    private static readonly Color Dim = new Color(140, 152, 176);
    private static readonly Color Accent = new Color(246, 202, 94);
    private static readonly Color RowHighlight = new Color(44, 56, 80);
    private static readonly Color BarBack = new Color(30, 36, 48);
    private static readonly Color BarFill = new Color(120, 196, 240);

    public static void Draw(SpriteRenderer renderer, IReadOnlyList<UiFrame> frames)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(frames);

        foreach (var frame in frames)
        {
            switch (frame.Kind)
            {
                case UiNodeKind.Panel:
                    renderer.FillRect(frame.Bounds, Panel);
                    renderer.DrawOutline(frame.Bounds, Edge);
                    break;

                case UiNodeKind.Row:
                    DrawRow(renderer, frame);
                    break;

                case UiNodeKind.Label:
                    DrawLines(renderer, frame.Text, frame.Bounds, frame.Scale, Tone(frame.Tone), 0f, 0f);
                    break;

                case UiNodeKind.Bar:
                    DrawBar(renderer, frame);
                    break;

                case UiNodeKind.Portrait:
                    renderer.FillRect(frame.Bounds, BarBack);
                    renderer.DrawSkinFrame(frame.SkinId, Facing.Down, SkinClip.Idle, 0, frame.Bounds, Color.White);
                    renderer.DrawOutline(frame.Bounds, Edge);
                    break;
            }
        }
    }

    private static void DrawRow(SpriteRenderer renderer, UiFrame frame)
    {
        if (frame.Highlighted)
        {
            renderer.FillRect(frame.Bounds, RowHighlight);
            renderer.FillRect(new Rect(frame.Bounds.X, frame.Bounds.Y, 2f, frame.Bounds.Height), Accent);
        }

        var colour = frame.Highlighted ? Accent : Text;
        DrawLines(renderer, frame.Text.ToUpperInvariant(), frame.Bounds, frame.Scale, colour, 8f, 5f);
    }

    private static void DrawBar(SpriteRenderer renderer, UiFrame frame)
    {
        renderer.FillRect(frame.Bounds, BarBack);

        var fill = Math.Clamp(frame.Fill, 0f, 1f);
        if (fill > 0f)
        {
            renderer.FillRect(
                new Rect(frame.Bounds.X, frame.Bounds.Y, frame.Bounds.Width * fill, frame.Bounds.Height),
                BarFill);
        }

        renderer.DrawOutline(frame.Bounds, Edge);
    }

    /// <summary>Draws text line by line, fitting each line to the frame so nothing spills out.</summary>
    private static void DrawLines(
        SpriteRenderer renderer,
        string text,
        Rect bounds,
        int scale,
        Color colour,
        float insetX,
        float insetY)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var y = bounds.Y + insetY;

        foreach (var line in text.Split('\n'))
        {
            if (line.Length > 0)
            {
                BitmapFont.Draw(
                    renderer,
                    BitmapFont.Fit(line, bounds.Width - (insetX * 2f), scale),
                    new Vec2(bounds.X + insetX, y),
                    scale,
                    colour);
            }

            y += TextLayout.LineHeight(scale);
        }
    }

    private static Color Tone(UiTone tone) => tone switch
    {
        UiTone.Dim => Dim,
        UiTone.Accent => Accent,
        _ => Text,
    };
}
