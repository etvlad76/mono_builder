namespace Engine.Core.Skin;

/// <summary>
/// A mutable RGBA image the core can generate and inspect without any imaging library.
/// The runtime uploads it to a texture; the generator writes into it through the clipped
/// rectangle helpers.
/// </summary>
public sealed class SkinImage
{
    private readonly SkinColor[] _pixels;

    public SkinImage(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Image dimensions must be positive.");
        }

        Width = width;
        Height = height;
        _pixels = new SkinColor[width * height];
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Row-major RGBA pixels. Exposed for direct upload.</summary>
    public SkinColor[] Pixels => _pixels;

    /// <summary>Reads a pixel; out-of-range reads are transparent.</summary>
    public SkinColor this[int x, int y] => InBounds(x, y) ? _pixels[(y * Width) + x] : SkinColor.Transparent;

    /// <summary>Fills a rectangle, clipped to the image. Out-of-range areas are ignored, not an error.</summary>
    public void FillRect(int x, int y, int width, int height, SkinColor color)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var left = Math.Max(0, x);
        var top = Math.Max(0, y);
        var right = Math.Min(Width, x + width);
        var bottom = Math.Min(Height, y + height);

        for (var py = top; py < bottom; py++)
        {
            var row = py * Width;
            for (var px = left; px < right; px++)
            {
                _pixels[row + px] = color;
            }
        }
    }

    /// <summary>Draws a 1 px border around a rectangle, clipped to the image.</summary>
    public void OutlineRect(int x, int y, int width, int height, SkinColor color)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        FillRect(x, y, width, 1, color);
        FillRect(x, y + height - 1, width, 1, color);
        FillRect(x, y, 1, height, color);
        FillRect(x + width - 1, y, 1, height, color);
    }

    /// <summary>Counts opaque pixels inside a region. Used to validate generated skins.</summary>
    public int CountOpaque(SkinSourceRect region)
    {
        var count = 0;
        for (var y = region.Y; y < region.Y + region.Height; y++)
        {
            for (var x = region.X; x < region.X + region.Width; x++)
            {
                if (!this[x, y].IsTransparent)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
}
