namespace Engine.Core.Skin;

/// <summary>
/// Colour set a procedural skin is drawn with. Derive one from a name with
/// <see cref="FromSeed"/> so the same id always produces the same character.
/// </summary>
public sealed record SkinPalette(
    SkinColor Primary,
    SkinColor Secondary,
    SkinColor Accent,
    SkinColor Outline,
    SkinColor Flesh)
{
    /// <summary>Neutral blue hero palette, used for the shipped example skin.</summary>
    public static SkinPalette Default { get; } = new(
        new SkinColor(74, 132, 214),
        new SkinColor(38, 86, 150),
        new SkinColor(235, 197, 159),
        new SkinColor(26, 32, 44),
        new SkinColor(235, 197, 159));

    /// <summary>
    /// Deterministic palette for a name: same name, same look, every run and every machine.
    /// Humanoids get any hue; blobs stay in goo greens and boxes in wood browns, so placeholder
    /// characters and objects stay distinguishable.
    /// </summary>
    public static SkinPalette FromSeed(string seed, SkinBodyStyle style = SkinBodyStyle.Humanoid)
    {
        var hash = Fnv1a(seed ?? string.Empty);
        var hue = (float)(hash % 360u);

        switch (style)
        {
            case SkinBodyStyle.Blob:
                hue = 108f + ((hash % 25u) - 12f);
                break;
            case SkinBodyStyle.Box:
                hue = 28f + ((hash % 21u) - 10f);
                break;
        }

        return new SkinPalette(
            Primary: FromHsv(hue, 0.62f, 0.86f),
            Secondary: FromHsv(hue + 28f, 0.55f, 0.60f),
            Accent: FromHsv(hue + 180f, 0.70f, 0.95f),
            Outline: FromHsv(hue, 0.55f, 0.20f),
            Flesh: FromHsv(30f, 0.34f, 0.93f));
    }

    private static uint Fnv1a(string text)
    {
        var hash = 2166136261u;
        foreach (var c in text)
        {
            hash ^= c;
            hash *= 16777619u;
        }

        return hash;
    }

    private static SkinColor FromHsv(float hue, float saturation, float value)
    {
        var h = ((hue % 360f) + 360f) % 360f;
        var c = value * saturation;
        var x = c * (1f - MathF.Abs(((h / 60f) % 2f) - 1f));
        var m = value - c;

        float r, g, b;
        if (h < 60f)
        {
            (r, g, b) = (c, x, 0f);
        }
        else if (h < 120f)
        {
            (r, g, b) = (x, c, 0f);
        }
        else if (h < 180f)
        {
            (r, g, b) = (0f, c, x);
        }
        else if (h < 240f)
        {
            (r, g, b) = (0f, x, c);
        }
        else if (h < 300f)
        {
            (r, g, b) = (x, 0f, c);
        }
        else
        {
            (r, g, b) = (c, 0f, x);
        }

        return new SkinColor(
            (byte)MathF.Round((r + m) * 255f),
            (byte)MathF.Round((g + m) * 255f),
            (byte)MathF.Round((b + m) * 255f),
            255);
    }
}
