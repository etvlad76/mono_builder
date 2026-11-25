using Engine.Core.Skin;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Runtime.Graphics;

/// <summary>
/// Turns an <c>Actor.SkinId</c> into a texture.
/// <list type="bullet">
/// <item><c>proc:name</c> - generated on demand from a deterministic palette, cached per id.</item>
/// <item>anything else - a PNG path under the content root, loaded once and cached.</item>
/// </list>
/// Every skin is validated against <see cref="SkinTemplate"/>, so a wrong-sized sheet fails loudly
/// instead of drawing garbage.
/// </summary>
public sealed class SkinLibrary : IDisposable
{
    public const string ProceduralPrefix = "proc:";

    private readonly GraphicsDevice _device;
    private readonly TextureCache _files;
    private readonly Dictionary<string, Texture2D> _generated = new(StringComparer.Ordinal);

    public SkinLibrary(GraphicsDevice device, TextureCache files)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    public static bool IsProcedural(string skinId) =>
        skinId.StartsWith(ProceduralPrefix, StringComparison.Ordinal);

    /// <summary>
    /// True when a skin id can be resolved: a procedural name of at least one character, or a
    /// file whose PNG header is exactly the template size. Used by the editor to reject typos and
    /// wrong-sized sheets instead of crashing the first time it draws them.
    /// </summary>
    public bool Exists(string skinId)
    {
        if (string.IsNullOrWhiteSpace(skinId))
        {
            return false;
        }

        if (IsProcedural(skinId))
        {
            return skinId.Length > ProceduralPrefix.Length;
        }

        return _files.TryReadPngSize(skinId, out var width, out var height)
            && SkinTemplate.Conforms(width, height);
    }

    public Texture2D Get(string skinId)
    {
        if (string.IsNullOrWhiteSpace(skinId))
        {
            throw new ArgumentException("A skin id is required.", nameof(skinId));
        }

        if (IsProcedural(skinId))
        {
            if (_generated.TryGetValue(skinId, out var cached))
            {
                return cached;
            }

            var name = skinId[ProceduralPrefix.Length..];
            var style = ProceduralSkinGenerator.StyleFromName(name);
            var image = ProceduralSkinGenerator.Generate(SkinPalette.FromSeed(name, style), style);
            SkinTemplate.RequireConformance(image.Width, image.Height, $"generated skin '{skinId}'");

            var texture = CreateTexture(_device, image);
            _generated[skinId] = texture;
            return texture;
        }

        var file = _files.Get(skinId);
        SkinTemplate.RequireConformance(file.Width, file.Height, $"skin '{skinId}'");
        return file;
    }

    /// <summary>
    /// Resolves a skin without throwing. Drawing uses this so a hand-edited level with a bad skin
    /// path renders nothing instead of taking the game down; validation uses <see cref="Exists"/>.
    /// </summary>
    public bool TryGet(string skinId, out Texture2D? texture)
    {
        if (string.IsNullOrWhiteSpace(skinId))
        {
            texture = null;
            return false;
        }

        try
        {
            texture = Get(skinId);
            return true;
        }
        catch (Exception ex) when (ex is FileNotFoundException or InvalidOperationException or ArgumentException)
        {
            texture = null;
            return false;
        }
    }

    /// <summary>Uploads a core image buffer to a texture. Straight alpha, matching Texture2D.FromStream.</summary>
    public static Texture2D CreateTexture(GraphicsDevice device, SkinImage image)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(image);

        var texture = new Texture2D(device, image.Width, image.Height);
        var data = new Color[image.Pixels.Length];

        for (var i = 0; i < data.Length; i++)
        {
            var pixel = image.Pixels[i];
            data[i] = new Color((int)pixel.R, (int)pixel.G, (int)pixel.B, (int)pixel.A);
        }

        texture.SetData(data);
        return texture;
    }

    public void Dispose()
    {
        foreach (var texture in _generated.Values)
        {
            texture.Dispose();
        }

        _generated.Clear();
    }
}
