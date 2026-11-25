using Engine.Core.Actors;
using Engine.Core.Maths;
using Engine.Core.Skin;
using Engine.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Runtime.Graphics;

/// <summary>
/// Draws the tile grid and skin-based actors. The only place that converts core data
/// (Vec2, Rect, SkinSourceRect) into MonoGame types.
/// <para>
/// World content is drawn through <see cref="Camera"/>; the shell starts the sprite batch with
/// <see cref="WorldTransform"/>, and screen-space UI is drawn in a second pass without it.
/// </para>
/// <para>
/// Actors are drawn by looking up the source cell of their current clip and frame in
/// <see cref="SkinTemplate"/>, so any actor can wear any conforming skin.
/// </para>
/// </summary>
public sealed class SpriteRenderer : IDisposable
{
    private readonly SpriteBatch _batch;
    private readonly SkinLibrary _skins;
    private readonly Texture2D _pixel;
    private readonly Dictionary<int, Color> _tileColors = new()
    {
        [1] = new Color(52, 60, 76),
        [2] = new Color(104, 116, 140),
    };

    public SpriteRenderer(SpriteBatch batch, SkinLibrary skins)
    {
        _batch = batch ?? throw new ArgumentNullException(nameof(batch));
        _skins = skins ?? throw new ArgumentNullException(nameof(skins));

        _pixel = new Texture2D(batch.GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });
    }

    /// <summary>On-screen scale of one skin cell.</summary>
    public int ActorScale { get; set; } = 2;

    /// <summary>Camera applied to the world pass. Identity draws 1:1 in screen space.</summary>
    public Camera2D Camera { get; set; } = Camera2D.Identity;

    public int ViewWidth => _batch.GraphicsDevice.Viewport.Width;

    public int ViewHeight => _batch.GraphicsDevice.Viewport.Height;

    /// <summary>World-to-screen matrix for <see cref="SpriteBatch.Begin"/>.</summary>
    public Matrix WorldTransform
    {
        get
        {
            var half = new Vec2(ViewWidth, ViewHeight) * 0.5f;

            return Matrix.CreateTranslation(-Camera.Position.X, -Camera.Position.Y, 0f)
                * Matrix.CreateScale(Camera.Zoom, Camera.Zoom, 1f)
                * Matrix.CreateTranslation(half.X, half.Y, 0f);
        }
    }

    public void FillRect(Rect rect, Color color)
    {
        _batch.Draw(
            _pixel,
            new Rectangle(
                (int)MathF.Round(rect.X),
                (int)MathF.Round(rect.Y),
                Math.Max(1, (int)MathF.Round(rect.Width)),
                Math.Max(1, (int)MathF.Round(rect.Height))),
            color);
    }

    /// <summary>Draws a hollow rectangle. Used for editor cursors and selection marks.</summary>
    public void DrawOutline(Rect rect, Color color, int thickness = 1)
    {
        FillRect(new Rect(rect.X, rect.Y, rect.Width, thickness), color);
        FillRect(new Rect(rect.X, rect.Bottom - thickness, rect.Width, thickness), color);
        FillRect(new Rect(rect.X, rect.Y, thickness, rect.Height), color);
        FillRect(new Rect(rect.Right - thickness, rect.Y, thickness, rect.Height), color);
    }

    /// <summary>Draws one layer of a tile map as filled cells.</summary>
    public void DrawMap(TileMap map, int layerIndex)
    {
        if (layerIndex < 0 || layerIndex >= map.Layers.Count)
        {
            return;
        }

        var layer = map.Layers[layerIndex];
        if (!layer.Visible)
        {
            return;
        }

        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                var tile = layer[x, y];
                if (tile.IsEmpty)
                {
                    continue;
                }

                var color = _tileColors.TryGetValue(tile.Value, out var mapped) ? mapped : new Color(70, 70, 80);
                var cell = new Rectangle(x * map.TileSize, y * map.TileSize, map.TileSize, map.TileSize);
                _batch.Draw(_pixel, cell, color);

                // Darker top/left edges make cells read as a grid without a tile atlas.
                // Byte math on purpose: Color(float, float, float) expects 0..1, so passing
                // byte-derived values there clamps every channel to white.
                var edge = new Color(
                    (byte)(color.R * 0.72f),
                    (byte)(color.G * 0.72f),
                    (byte)(color.B * 0.72f));
                _batch.Draw(_pixel, new Rectangle(cell.X, cell.Y, cell.Width, 1), edge);
                _batch.Draw(_pixel, new Rectangle(cell.X, cell.Y, 1, cell.Height), edge);
            }
        }
    }

    /// <summary>
    /// Draws an actor from its skin at the interpolated position, using the actor's current
    /// clip and frame. Animation timing is owned by the core, so this is a pure lookup.
    /// A skin that cannot be resolved is skipped rather than thrown, so a hand-edited level
    /// with a bad path still opens in the editor.
    /// </summary>
    public void DrawActor(Actor actor, float alpha)
    {
        if (!actor.Active || string.IsNullOrEmpty(actor.SkinId))
        {
            return;
        }

        var position = actor.RenderPosition.Sample(alpha);
        var size = SkinTemplate.CellSize * ActorScale;
        var destination = new Rect(
            MathF.Round(position.X) - (size / 2),
            MathF.Round(position.Y) - (size / 2),
            size,
            size);

        DrawSkinFrame(actor.SkinId, actor.Facing, actor.Animation.Clip, actor.Animation.Frame, destination, Color.White);
    }

    /// <summary>
    /// Draws one frame of a skin into an arbitrary rectangle. The editor uses this for palette
    /// thumbnails; actors use it through <see cref="DrawActor"/>.
    /// </summary>
    public void DrawSkinFrame(string skinId, Facing facing, SkinClip clip, int frame, Rect destination, Color color)
    {
        if (!_skins.TryGet(skinId, out var skin))
        {
            return;
        }

        var source = SkinTemplate.FrameRect(facing, clip, frame);

        _batch.Draw(
            skin!,
            new Rectangle(
                (int)MathF.Round(destination.X),
                (int)MathF.Round(destination.Y),
                Math.Max(1, (int)MathF.Round(destination.Width)),
                Math.Max(1, (int)MathF.Round(destination.Height))),
            new Rectangle(source.X, source.Y, source.Width, source.Height),
            color);
    }

    public void Dispose() => _pixel.Dispose();
}
