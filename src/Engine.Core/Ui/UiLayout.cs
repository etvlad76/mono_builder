using Engine.Core.Maths;

namespace Engine.Core.Ui;

/// <summary>
/// Turns a <see cref="UiNode"/> tree into flat, solved <see cref="UiFrame"/>s.
/// <para>
/// Two passes: measure bottom-up (content determines size unless the node states one), then place
/// top-down (anchor the root in the viewport, then stack children inside the parent's padding).
/// Nothing here knows about fonts, colours or the mouse, so the same tree solves identically in
/// the shell and in a headless test.
/// </para>
/// </summary>
public static class UiLayout
{
    /// <summary>Default portrait edge when a portrait node does not state a size.</summary>
    public const float PortraitSize = 64f;

    public const float BarWidth = 120f;
    public const float BarHeight = 10f;

    public static IReadOnlyList<UiFrame> Solve(UiNode root, Vec2 viewport)
    {
        ArgumentNullException.ThrowIfNull(root);

        var frames = new List<UiFrame>();
        var size = Measure(root);
        var fraction = root.Pivot.Fraction();
        var anchor = root.Anchor.PointOn(new Rect(0f, 0f, viewport.X, viewport.Y));
        var origin = anchor + root.Offset - new Vec2(size.X * fraction.X, size.Y * fraction.Y);

        Place(root, new Rect(origin.X, origin.Y, size.X, size.Y), frames);
        return frames;
    }

    /// <summary>Final size of a node: its stated size, or its content.</summary>
    public static Vec2 Measure(UiNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        var content = ContentSize(node);
        return new Vec2(node.Size.X > 0f ? node.Size.X : content.X, node.Size.Y > 0f ? node.Size.Y : content.Y);
    }

    private static Vec2 ContentSize(UiNode node) => node.Kind switch
    {
        UiNodeKind.Label => TextLayout.Measure(node.Text, node.Scale),
        UiNodeKind.Portrait => new Vec2(
            node.Size.X > 0f ? node.Size.X : PortraitSize,
            node.Size.Y > 0f ? node.Size.Y : PortraitSize),
        UiNodeKind.Bar => new Vec2(
            node.Size.X > 0f ? node.Size.X : BarWidth,
            node.Size.Y > 0f ? node.Size.Y : BarHeight),
        UiNodeKind.Row => TextLayout.Measure(node.Text, node.Scale) + new Vec2(node.Padding * 2f, node.Padding * 2f),
        _ => ChildrenSize(node) + new Vec2(node.Padding * 2f, node.Padding * 2f),
    };

    private static Vec2 ChildrenSize(UiNode node)
    {
        var width = 0f;
        var height = 0f;
        var count = 0;

        foreach (var child in node.Children)
        {
            var size = Measure(child);

            if (node.Flow == UiFlow.Column)
            {
                width = MathF.Max(width, size.X);
                height += size.Y;
            }
            else
            {
                width += size.X;
                height = MathF.Max(height, size.Y);
            }

            count++;
        }

        var gaps = count > 1 ? node.Spacing * (count - 1) : 0f;

        return node.Flow == UiFlow.Column
            ? new Vec2(width, height + gaps)
            : new Vec2(width + gaps, height);
    }

    private static void Place(UiNode node, Rect bounds, List<UiFrame> frames)
    {
        frames.Add(new UiFrame(
            node.Kind,
            node.Id,
            bounds,
            node.Text,
            node.Fill,
            node.Tone,
            node.Scale,
            node.Highlighted,
            node.SkinId));

        if (node.Children.Count == 0)
        {
            return;
        }

        var padding = MathF.Max(0f, node.Padding);
        var content = new Rect(
            bounds.X + padding,
            bounds.Y + padding,
            MathF.Max(0f, bounds.Width - (padding * 2f)),
            MathF.Max(0f, bounds.Height - (padding * 2f)));

        var cursor = node.Flow == UiFlow.Column ? content.Y : content.X;

        foreach (var child in node.Children)
        {
            var measured = Measure(child);

            // A child with no stated size across a column stretches to the panel's content width;
            // in a row it stretches to the content height.
            var width = child.Size.X > 0f
                ? child.Size.X
                : (node.Flow == UiFlow.Column ? content.Width : measured.X);

            var height = child.Size.Y > 0f
                ? child.Size.Y
                : (node.Flow == UiFlow.Row ? content.Height : measured.Y);

            var rect = node.Flow == UiFlow.Column
                ? new Rect(content.X, cursor, width, height)
                : new Rect(cursor, content.Y, width, height);

            Place(child, rect, frames);
            cursor += (node.Flow == UiFlow.Column ? height : width) + node.Spacing;
        }
    }
}
