using Engine.Core.Maths;
using Microsoft.Xna.Framework;
using Engine.Runtime.Graphics;

namespace Engine.Runtime.Editor;

/// <summary>
/// A 5x7 bitmap font drawn as rectangles, so the editor can label itself without a content
/// pipeline or a font dependency. Same spirit as the procedural skins: the art is data in code.
/// <para>
/// Glyphs are authored as 7 rows of 5 cells; <c>#</c> is ink. Lowercase renders as uppercase,
/// which is what the editor's labels want anyway.
/// </para>
/// </summary>
public static class BitmapFont
{
    public const int GlyphWidth = 5;
    public const int GlyphHeight = 7;

    private static readonly Dictionary<char, byte[]> Glyphs = Parse();

    /// <summary>Advance per character, in pixels, for a given scale.</summary>
    public static int Advance(int scale) => (GlyphWidth + 1) * scale;

    public static int Measure(string text, int scale) =>
        string.IsNullOrEmpty(text) ? 0 : (text.Length * Advance(scale)) - scale;

    /// <summary>Truncates to fit a width, ending with two dots when it had to cut.</summary>
    public static string Fit(string text, float maxWidth, int scale)
    {
        if (Measure(text, scale) <= maxWidth)
        {
            return text;
        }

        var keep = (int)((maxWidth + scale) / Advance(scale)) - 2;
        return keep <= 0 ? string.Empty : text[..keep] + "..";
    }

    public static void Draw(SpriteRenderer renderer, string text, Vec2 position, int scale, Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var x = position.X;

        foreach (var raw in text)
        {
            var character = char.ToUpperInvariant(raw);
            if (!Glyphs.TryGetValue(character, out var rows))
            {
                x += Advance(scale);
                continue;
            }

            for (var row = 0; row < GlyphHeight; row++)
            {
                var bits = rows[row];
                var column = 0;

                // Merge horizontal runs so a glyph costs a handful of quads, not one per pixel.
                while (column < GlyphWidth)
                {
                    if ((bits & (1 << (GlyphWidth - 1 - column))) == 0)
                    {
                        column++;
                        continue;
                    }

                    var start = column;
                    while (column < GlyphWidth && (bits & (1 << (GlyphWidth - 1 - column))) != 0)
                    {
                        column++;
                    }

                    renderer.FillRect(
                        new Rect(x + (start * scale), position.Y + (row * scale), (column - start) * scale, scale),
                        color);
                }
            }

            x += Advance(scale);
        }
    }

    private static Dictionary<char, byte[]> Parse()
    {
        var glyphs = new Dictionary<char, byte[]>();

        foreach (var rawLine in Source.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r').Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var key = line[0];
            var rows = line[1..].Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (rows.Length != GlyphHeight)
            {
                throw new InvalidOperationException($"Glyph '{key}' has {rows.Length} rows, expected {GlyphHeight}.");
            }

            var bits = new byte[GlyphHeight];
            for (var row = 0; row < GlyphHeight; row++)
            {
                for (var column = 0; column < GlyphWidth; column++)
                {
                    if (rows[row][column] == '#')
                    {
                        bits[row] |= (byte)(1 << (GlyphWidth - 1 - column));
                    }
                }
            }

            glyphs[key] = bits;
        }

        // Space has no line of its own in the table, so give it an empty glyph. '_' is a real
        // glyph now: actor names are type_NN, and a blank underscore made them unreadable.
        glyphs[' '] = new byte[GlyphHeight];
        return glyphs;
    }

    private const string Source = """
        _ ..... ..... ..... ..... ..... ..... #####
        A .###. #...# #...# ##### #...# #...# #...#
        B ####. #...# #...# ####. #...# #...# ####.
        C .###. #...# #.... #.... #.... #...# .###.
        D ####. #...# #...# #...# #...# #...# ####.
        E ##### #.... #.... ####. #.... #.... #####
        F ##### #.... #.... ####. #.... #.... #....
        G .###. #...# #.... #.### #...# #...# .###.
        H #...# #...# #...# ##### #...# #...# #...#
        I ##### ..#.. ..#.. ..#.. ..#.. ..#.. #####
        J ..### ...#. ...#. ...#. ...#. #..#. .##..
        K #...# #..#. #.#.. ##... #.#.. #..#. #...#
        L #.... #.... #.... #.... #.... #.... #####
        M #...# ##.## #.#.# #.#.# #...# #...# #...#
        N #...# ##..# #.#.# #..## #...# #...# #...#
        O .###. #...# #...# #...# #...# #...# .###.
        P ####. #...# #...# ####. #.... #.... #....
        Q .###. #...# #...# #...# #.#.# #..#. .##.#
        R ####. #...# #...# ####. #.#.. #..#. #...#
        S .#### #.... #.... .###. ....# ....# ####.
        T ##### ..#.. ..#.. ..#.. ..#.. ..#.. ..#..
        U #...# #...# #...# #...# #...# #...# .###.
        V #...# #...# #...# #...# #...# .#.#. ..#..
        W #...# #...# #...# #.#.# #.#.# ##.## #...#
        X #...# #...# .#.#. ..#.. .#.#. #...# #...#
        Y #...# #...# .#.#. ..#.. ..#.. ..#.. ..#..
        Z ##### ....# ...#. ..#.. .#... #.... #####
        0 .###. #...# #..## #.#.# ##..# #...# .###.
        1 ..#.. .##.. ..#.. ..#.. ..#.. ..#.. .###.
        2 .###. #...# ....# ...#. ..#.. .#... #####
        3 ####. ....# ....# .###. ....# ....# ####.
        4 ...#. ..##. .#.#. #..#. ##### ...#. ...#.
        5 ##### #.... ####. ....# ....# #...# .###.
        6 .###. #.... #.... ####. #...# #...# .###.
        7 ##### ....# ...#. ..#.. .#... .#... .#...
        8 .###. #...# #...# .###. #...# #...# .###.
        9 .###. #...# #...# .#### ....# ....# .###.
        : ..... ..#.. ..#.. ..... ..#.. ..#.. .....
        . ..... ..... ..... ..... ..... .##.. .##..
        , ..... ..... ..... ..... .##.. .##.. .#...
        / ....# ....# ...#. ..#.. .#... #.... #....
        - ..... ..... ..... ##### ..... ..... .....
        < ...#. ..#.. .#... #.... .#... ..#.. ...#.
        > .#... ..#.. ...#. ....# ...#. ..#.. .#...
        ( ...#. ..#.. .#... .#... .#... ..#.. ...#.
        ) .#... ..#.. ...#. ...#. ...#. ..#.. .#...
        [ .###. .#... .#... .#... .#... .#... .###.
        ] .###. ...#. ...#. ...#. ...#. ...#. .###.
        + ..... ..#.. ..#.. ##### ..#.. ..#.. .....
        * ..... ..#.. #.#.# .###. #.#.# ..#.. .....
        | ..#.. ..#.. ..#.. ..#.. ..#.. ..#.. ..#..
        = ..... ..... ##### ..... ##### ..... .....
        ! ..#.. ..#.. ..#.. ..#.. ..#.. ..... ..#..
        ? .###. #...# ....# ..##. ..#.. ..... ..#..
        # .#.#. .#.#. ##### .#.#. ##### .#.#. .....
        % ##..# ##.#. ...#. ..#.. .#... #.##. #..##
        """;
}
