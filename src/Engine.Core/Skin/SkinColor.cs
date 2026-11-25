namespace Engine.Core.Skin;

/// <summary>An 8-bit RGBA colour. Kept in the core so skin data never needs a graphics type.</summary>
public readonly record struct SkinColor(byte R, byte G, byte B, byte A = 255)
{
    public static readonly SkinColor Transparent = new(0, 0, 0, 0);

    public bool IsTransparent => A == 0;
}
