using Engine.Core.Actors;
using Engine.Core.Maths;
using Engine.Core.Skin;
using Engine.Runtime.Graphics;
using Microsoft.Xna.Framework;

namespace Engine.Runtime.Editor;

/// <summary>
/// Draws the editor chrome: status bar, hint bar, palette and inspector.
/// Immediate mode - every panel is a function of the data it shows, so there is no widget state
/// to keep in sync and nothing to tear down when the editor closes.
/// </summary>
public static class EditorOverlay
{
    private static readonly Color Panel = new Color(18, 22, 30) * 0.94f;
    private static readonly Color Bar = new Color(11, 14, 20) * 0.96f;
    private static readonly Color Edge = new Color(58, 68, 88);
    private static readonly Color Text = new Color(214, 222, 238);
    private static readonly Color Dim = new Color(124, 136, 160);
    private static readonly Color Accent = new Color(246, 202, 94);
    private static readonly Color SelectedRow = new Color(46, 58, 82);

    public static void DrawChrome(SpriteRenderer renderer, EditorLayout layout, string status, string hints)
    {
        renderer.FillRect(layout.Status, Bar);
        renderer.FillRect(new Rect(0, layout.Status.Bottom - 1f, layout.Status.Width, 1f), Edge);
        BitmapFont.Draw(renderer, BitmapFont.Fit(status, layout.Status.Width - 20f, 2), new Vec2(10f, 5f), 2, Text);

        renderer.FillRect(layout.Hints, Bar);
        renderer.FillRect(new Rect(0, layout.Hints.Y, layout.Hints.Width, 1f), Edge);
        BitmapFont.Draw(renderer, BitmapFont.Fit(hints, layout.Hints.Width - 20f, 2), new Vec2(10f, layout.Hints.Y + 5f), 2, Dim);
    }

    public static void DrawPalette(SpriteRenderer renderer, EditorLayout layout, EditorPalette palette)
    {
        renderer.FillRect(layout.Palette, Panel);
        renderer.FillRect(new Rect(layout.Palette.Right - 1f, layout.Palette.Y, 1f, layout.Palette.Height), Edge);

        foreach (var row in palette.LayoutRows(layout.Palette))
        {
            if (row.IsHeader)
            {
                BitmapFont.Draw(renderer, row.Label, new Vec2(row.Bounds.X, row.Bounds.Y + 1f), 2, Dim);
                continue;
            }

            var selected = row.ItemIndex == palette.Selected;
            if (selected)
            {
                renderer.FillRect(row.Bounds, SelectedRow);
                renderer.FillRect(new Rect(row.Bounds.X, row.Bounds.Y, 2f, row.Bounds.Height), Accent);
            }

            var item = palette.Items[row.ItemIndex];
            var label = BitmapFont.Fit(item.Label, row.Bounds.Width - 40f, 2);
            BitmapFont.Draw(renderer, label, new Vec2(row.Bounds.X + 8f, row.Bounds.Y + 5f), 2, selected ? Accent : Text);

            if (item.Tool == EditorTool.Actor)
            {
                renderer.DrawSkinFrame(
                    item.SkinId,
                    Facing.Down,
                    SkinClip.Idle,
                    0,
                    new Rect(row.Bounds.Right - 28f, row.Bounds.Y + 1f, 22f, 22f),
                    Color.White);
            }
        }
    }

    public static void DrawInspector(SpriteRenderer renderer, EditorLayout layout, EditorInspector inspector, Actor? actor)
    {
        renderer.FillRect(layout.Inspector, Panel);
        renderer.FillRect(new Rect(layout.Inspector.X, layout.Inspector.Y, 1f, layout.Inspector.Height), Edge);

        foreach (var row in inspector.Layout(layout.Inspector, actor))
        {
            var isHeader = row.Field == InspectorField.None;
            BitmapFont.Draw(renderer, BitmapFont.Fit(row.Label, row.Bounds.Width, 2), new Vec2(row.Bounds.X, row.Bounds.Y), 2, isHeader ? Accent : Dim);

            if (row.Value.Length == 0)
            {
                continue;
            }

            var focused = inspector.Focus == row.Field && row.Field != InspectorField.None;
            var value = BitmapFont.Fit(row.Value, row.Bounds.Width, 2);
            BitmapFont.Draw(renderer, value, new Vec2(row.Bounds.X, row.Bounds.Y + 16f), 2, focused ? Accent : (row.Editable ? Text : Dim));
        }
    }
}
