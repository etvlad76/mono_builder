using Engine.Core.Maths;
using Engine.Core.Ui;
using Engine.Runtime.Graphics;
using Engine.Runtime.Ui;

namespace Engine.Runtime.Scenes;

/// <summary>
/// The playtest HUD: bars and labels bound to <see cref="GameVars"/>, built as a
/// <see cref="UiNode"/> tree. It has no knowledge of any particular item or flag, so new content
/// shows up without touching this file.
/// </summary>
public static class HudView
{
    private static readonly StringComparer Ordering = StringComparer.Ordinal;

    public static void Draw(SpriteRenderer renderer, GameVars vars)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(vars);

        var node = Build(vars);
        if (node is null)
        {
            return;
        }

        UiRenderer.Draw(renderer, UiLayout.Solve(node, new Vec2(renderer.ViewWidth, renderer.ViewHeight)));
    }

    /// <summary>The tree, or null when the session holds nothing to show.</summary>
    public static UiNode? Build(GameVars vars)
    {
        if (vars.Items.Count == 0 && !vars.Flags.Values.Any(value => value))
        {
            return null;
        }

        var panel = new UiNode(UiNodeKind.Panel)
        {
            Anchor = UiAnchor.TopLeft,
            Pivot = UiAnchor.TopLeft,
            Offset = new Vec2(12f, 12f),
            Padding = 10f,
            Spacing = 6f,
            Flow = UiFlow.Column,
        };

        foreach (var entry in vars.Items.OrderBy(pair => pair.Key, Ordering))
        {
            var count = entry.Value;
            var limit = Math.Max(vars.GetItemLimit(entry.Key), count);

            panel.Add(new UiNode(UiNodeKind.Label)
            {
                Text = $"{entry.Key.ToUpperInvariant()} {count}/{limit}",
                Scale = 2,
                Tone = UiTone.Text,
            });

            panel.Add(new UiNode(UiNodeKind.Bar)
            {
                Fill = limit <= 0 ? 0f : count / (float)limit,
                Size = new Vec2(140f, 8f),
            });
        }

        var flags = vars.Flags
            .Where(pair => pair.Value)
            .Select(pair => pair.Key.ToUpperInvariant())
            .OrderBy(name => name, Ordering)
            .ToArray();

        if (flags.Length > 0)
        {
            panel.Add(new UiNode(UiNodeKind.Label)
            {
                Text = "FLAGS " + string.Join(" ", flags),
                Scale = 2,
                Tone = UiTone.Dim,
            });
        }

        return panel;
    }
}
