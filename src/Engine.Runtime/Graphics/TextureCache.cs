using Engine.Core.Assets;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Runtime.Graphics;

/// <summary>
/// Texture cache for the runtime. Keys are asset paths relative to the content root
/// (for example "skins/template.png"). Loaded once per key and disposed on eviction.
/// <para>
/// PNGs are decoded at runtime with <see cref="Texture2D.FromStream"/> instead of going through
/// the content pipeline, because the skin model requires swapping a character's PNG by path at
/// any time. FromStream yields straight (non-premultiplied) alpha, so the sprite batch must
/// be started with <see cref="BlendState.NonPremultiplied"/>.
/// </para>
/// </summary>
public sealed class TextureCache : DisposableAssetCache<string, Texture2D>
{
    private readonly string _contentRoot;

    public TextureCache(GraphicsDevice device, string contentRoot)
        : base(key => Load(device, contentRoot, key))
    {
        _contentRoot = contentRoot;
    }

    /// <summary>True when an asset key resolves to a file on disk, without loading it.</summary>
    public bool Exists(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        return File.Exists(PathOf(key));
    }

    /// <summary>
    /// Reads a PNG's pixel dimensions from its header, without decoding it. Lets the editor check
    /// a skin against the template before anything loads it into a texture.
    /// </summary>
    public bool TryReadPngSize(string key, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (!Exists(key))
        {
            return false;
        }

        try
        {
            using var stream = File.OpenRead(PathOf(key));
            return PngHeader.TryReadSize(stream, out width, out height);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            width = 0;
            height = 0;
            return false;
        }
    }

    private string PathOf(string key)
    {
        var relative = key.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        return Path.Combine(_contentRoot, relative);
    }

    private static Texture2D Load(GraphicsDevice device, string contentRoot, string key)
    {
        var relative = key.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        var path = Path.Combine(contentRoot, relative);

        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Texture '{key}' was not found under '{contentRoot}'.", path);
        }

        using var stream = File.OpenRead(path);
        return Texture2D.FromStream(device, stream);
    }
}
