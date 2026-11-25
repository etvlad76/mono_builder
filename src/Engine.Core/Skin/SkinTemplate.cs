using Engine.Core.Animation;
using Engine.Core.Maths;

namespace Engine.Core.Skin;

/// <summary>
/// The canonical skin template layout. Every conforming skin PNG is exactly
/// <see cref="Width"/> x <see cref="Height"/> pixels: a 16 x 4 grid of 16 px cells.
/// <para>
/// Rows are facings (down, left, right, up - the order of <see cref="Engine.Core.Maths.Facing"/>).
/// Columns are frames, grouped into clips: idle 0-1, walk 2-5, interact 6-9, state 10-13.
/// Columns 14-15 are unused and reserved for a future clip. Because the layout is fixed,
/// swapping an actor's appearance is one string: its <c>SkinId</c>.
/// </para>
/// </summary>
public static class SkinTemplate
{
    public const int CellSize = 16;
    public const int FacingRows = 4;
    public const int Columns = 16;

    /// <summary>Template pixel width (256).</summary>
    public const int Width = CellSize * Columns;

    /// <summary>Template pixel height (64).</summary>
    public const int Height = CellSize * FacingRows;

    /// <summary>Idle frames: columns 0-1.</summary>
    public const int IdleColumn = 0;

    /// <summary>Walk frames: columns 2-5.</summary>
    public const int WalkColumn = 2;

    /// <summary>Interact frames: columns 6-9.</summary>
    public const int InteractColumn = 6;

    /// <summary>Stateful object frames: columns 10-13.</summary>
    public const int StateColumn = 10;

    /// <summary>True when an image of this size is a valid skin for this template.</summary>
    public static bool Conforms(int width, int height) => width == Width && height == Height;

    /// <summary>First column of a clip's frame run.</summary>
    public static int ClipStartColumn(SkinClip clip) => clip switch
    {
        SkinClip.Idle => IdleColumn,
        SkinClip.Walk => WalkColumn,
        SkinClip.Interact => InteractColumn,
        SkinClip.State => StateColumn,
        _ => IdleColumn,
    };

    /// <summary>
    /// Source rectangle of one frame. Frames outside the clip's run clamp to its first or last
    /// frame, so a bad index can never sample a neighbouring clip or off the sheet.
    /// Pure arithmetic: no parsing, no allocation.
    /// </summary>
    public static SkinSourceRect FrameRect(Facing facing, SkinClip clip, int frame)
    {
        var frames = AnimationClips.Get(clip).FrameCount;
        var row = Math.Clamp(facing.ToSkinRow(), 0, FacingRows - 1);
        var column = ClipStartColumn(clip) + Math.Clamp(frame, 0, Math.Max(0, frames - 1));

        return new SkinSourceRect(column * CellSize, row * CellSize, CellSize, CellSize);
    }

    /// <summary>Throws with a useful message when a skin does not match the template.</summary>
    public static void RequireConformance(int width, int height, string what)
    {
        if (!Conforms(width, height))
        {
            throw new InvalidOperationException(
                $"{what} is {width}x{height}; a skin must be exactly {Width}x{Height} ({Columns} columns x {FacingRows} facing rows of {CellSize} px cells).");
        }
    }
}
