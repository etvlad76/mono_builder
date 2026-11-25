using Engine.Core.Maths;

namespace Engine.Core.Ui;

/// <summary>
/// Word wrapping and typewriter reveal for the 5x7 bitmap font, kept in the core so the same
/// metrics drive layout, hit-testing and drawing.
/// <para>
/// Metrics here mirror <c>BitmapFont</c> in the shell exactly: a glyph advances
/// <see cref="Advance"/> pixels and the last glyph costs one less, which is what makes
/// centring and fitting agree between solved layout and rendered text.
/// </para>
/// </summary>
public static class TextLayout
{
    public const int GlyphWidth = 5;
    public const int GlyphHeight = 7;

    /// <summary>Horizontal advance per character, in pixels.</summary>
    public static int Advance(int scale) => (GlyphWidth + 1) * scale;

    /// <summary>Baseline-to-baseline distance, in pixels. Includes a little leading.</summary>
    public static int LineHeight(int scale) => (GlyphHeight + 3) * scale;

    /// <summary>Width of one rendered line, in pixels.</summary>
    public static int MeasureLine(string? text, int scale) =>
        string.IsNullOrEmpty(text) ? 0 : (text.Length * Advance(scale)) - scale;

    /// <summary>Size of a block of text, honouring embedded newlines.</summary>
    public static Vec2 Measure(string? text, int scale)
    {
        if (string.IsNullOrEmpty(text))
        {
            return Vec2.Zero;
        }

        var lines = Split(text);
        var width = 0;
        foreach (var line in lines)
        {
            width = Math.Max(width, MeasureLine(line, scale));
        }

        return new Vec2(width, lines.Count * LineHeight(scale));
    }

    /// <summary>
    /// Greedy word wrap to a pixel width. Words longer than a whole line are hard-split rather
    /// than overflowing, and blank paragraphs are preserved as empty lines.
    /// </summary>
    public static IReadOnlyList<string> Wrap(string? text, float maxWidth, int scale)
    {
        var lines = new List<string>();

        if (string.IsNullOrEmpty(text))
        {
            lines.Add(string.Empty);
            return lines;
        }

        var advance = Math.Max(1, Advance(scale));
        var maxChars = maxWidth <= 0f ? int.MaxValue : Math.Max(1, (int)((maxWidth + scale) / advance));

        foreach (var paragraph in Split(text))
        {
            if (paragraph.Length == 0)
            {
                lines.Add(string.Empty);
                continue;
            }

            var current = string.Empty;

            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = current.Length == 0 ? word : current + " " + word;

                if (candidate.Length <= maxChars)
                {
                    current = candidate;
                    continue;
                }

                if (current.Length > 0)
                {
                    lines.Add(current);
                    current = string.Empty;
                }

                var rest = word;
                while (rest.Length > maxChars)
                {
                    lines.Add(rest[..maxChars]);
                    rest = rest[maxChars..];
                }

                current = rest;
            }

            lines.Add(current);
        }

        return lines;
    }

    /// <summary>
    /// Cuts wrapped lines down to the first <paramref name="visible"/> characters, counting the
    /// newline as free. Later lines stay as empty strings so revealed text never jumps upward.
    /// </summary>
    public static IReadOnlyList<string> Reveal(IReadOnlyList<string> lines, int visible)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var revealed = new List<string>(lines.Count);
        var remaining = Math.Max(0, visible);

        foreach (var line in lines)
        {
            if (remaining <= 0)
            {
                revealed.Add(string.Empty);
                continue;
            }

            if (line.Length <= remaining)
            {
                revealed.Add(line);
                remaining -= line.Length;
                continue;
            }

            revealed.Add(line[..remaining]);
            remaining = 0;
        }

        return revealed;
    }


    private static List<string> Split(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
}
