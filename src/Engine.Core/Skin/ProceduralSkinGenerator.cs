using Engine.Core.Animation;
using Engine.Core.Maths;

namespace Engine.Core.Skin;

/// <summary>Silhouette family the placeholder generator can draw.</summary>
public enum SkinBodyStyle
{
    Humanoid = 0,
    Blob = 1,
    Box = 2,
}

/// <summary>
/// Draws a complete, template-conforming skin from a palette, so characters and objects can be
/// tried out before any art exists. Every cell of every clip is authored, including walk frames,
/// so animation is visible immediately.
/// <para>Deterministic: the same palette and style always produce identical pixels.</para>
/// </summary>
public static class ProceduralSkinGenerator
{
    private static readonly Facing[] Facings = { Facing.Down, Facing.Left, Facing.Right, Facing.Up };
    private static readonly SkinClip[] Clips = { SkinClip.Idle, SkinClip.Walk, SkinClip.Interact, SkinClip.State };

    /// <summary>Infers a silhouette from a skin name, so "proc:slime" reads as a blob without extra data.</summary>
    public static SkinBodyStyle StyleFromName(string name)
    {
        var lower = (name ?? string.Empty).ToLowerInvariant();

        if (lower.Contains("slime") || lower.Contains("blob") || lower.Contains("goo"))
        {
            return SkinBodyStyle.Blob;
        }

        if (lower.Contains("crate") || lower.Contains("chest") || lower.Contains("box") || lower.Contains("door")
            || lower.Contains("trigger"))
        {
            return SkinBodyStyle.Box;
        }

        return SkinBodyStyle.Humanoid;
    }

    /// <summary>Builds a full 256x64 skin image.</summary>
    public static SkinImage Generate(SkinPalette palette, SkinBodyStyle style)
    {
        ArgumentNullException.ThrowIfNull(palette);

        var image = new SkinImage(SkinTemplate.Width, SkinTemplate.Height);

        foreach (var facing in Facings)
        {
            foreach (var clip in Clips)
            {
                var definition = AnimationClips.Get(clip);
                for (var frame = 0; frame < definition.FrameCount; frame++)
                {
                    var cell = SkinTemplate.FrameRect(facing, clip, frame);
                    switch (style)
                    {
                        case SkinBodyStyle.Blob:
                            DrawBlob(image, cell, palette, facing, clip, frame);
                            break;
                        case SkinBodyStyle.Box:
                            DrawBox(image, cell, palette, clip, frame);
                            break;
                        default:
                            DrawHumanoid(image, cell, palette, facing, clip, frame);
                            break;
                    }
                }
            }
        }

        return image;
    }

    private static void DrawHumanoid(SkinImage image, SkinSourceRect cell, SkinPalette palette, Facing facing, SkinClip clip, int frame)
    {
        var x = cell.X;
        var y = cell.Y;
        var bob = clip == SkinClip.Idle && frame == 1 ? 1 : 0;
        var walking = clip == SkinClip.Walk;
        var leftLift = walking && frame % 2 == 1 ? 1 : 0;
        var rightLift = walking && frame % 2 == 0 ? 1 : 0;

        // Legs first so the body overlaps them.
        image.FillRect(x + 5, y + 13 - leftLift, 2, 3, palette.Outline);
        image.FillRect(x + 9, y + 13 - rightLift, 2, 3, palette.Outline);

        // Torso and belt.
        image.FillRect(x + 4, y + 7 + bob, 8, 6, palette.Primary);
        image.FillRect(x + 4, y + 10 + bob, 8, 1, palette.Secondary);

        // Head, hair, face.
        image.FillRect(x + 5, y + 2 + bob, 6, 5, palette.Flesh);
        if (facing == Facing.Up)
        {
            image.FillRect(x + 5, y + 2 + bob, 6, 4, palette.Outline);
        }
        else
        {
            image.FillRect(x + 5, y + 2 + bob, 6, 1, palette.Outline);
            if (facing == Facing.Down)
            {
                image.FillRect(x + 6, y + 4 + bob, 1, 1, palette.Outline);
                image.FillRect(x + 9, y + 4 + bob, 1, 1, palette.Outline);
            }
            else if (facing == Facing.Left)
            {
                image.FillRect(x + 6, y + 4 + bob, 1, 1, palette.Outline);
            }
            else
            {
                image.FillRect(x + 9, y + 4 + bob, 1, 1, palette.Outline);
            }
        }

        // Arms: interact raises them so the windup reads at a glance.
        if (clip == SkinClip.Interact)
        {
            switch (frame)
            {
                case 0:
                    image.FillRect(x + 3, y + 6, 1, 3, palette.Flesh);
                    image.FillRect(x + 12, y + 6, 1, 3, palette.Flesh);
                    break;
                case 1:
                    image.FillRect(x + 3, y + 5, 1, 4, palette.Flesh);
                    image.FillRect(x + 12, y + 5, 1, 4, palette.Flesh);
                    break;
                case 2:
                    image.FillRect(x + 2, y + 7, 2, 2, palette.Flesh);
                    image.FillRect(x + 12, y + 7, 2, 2, palette.Flesh);
                    break;
                default:
                    image.FillRect(x + 3, y + 8, 1, 3, palette.Flesh);
                    image.FillRect(x + 12, y + 8, 1, 3, palette.Flesh);
                    break;
            }
        }
        else
        {
            image.FillRect(x + 3, y + 8 + bob, 1, 3, palette.Flesh);
            image.FillRect(x + 12, y + 8 + bob, 1, 3, palette.Flesh);
        }
    }

    private static void DrawBlob(SkinImage image, SkinSourceRect cell, SkinPalette palette, Facing facing, SkinClip clip, int frame)
    {
        var x = cell.X;
        var y = cell.Y;

        var squash = 0;
        var lift = 0;
        if (clip == SkinClip.Walk)
        {
            squash = frame % 2 == 0 ? 0 : 1;
            lift = frame % 2 == 0 ? 0 : 1;
        }
        else if (clip == SkinClip.Interact)
        {
            squash = frame >= 2 ? 2 : 0;
            lift = frame >= 2 ? 2 : 0;
        }
        else if (clip == SkinClip.State)
        {
            squash = frame;
        }

        // Fill most of the cell: a blob that only covered a corner read as a dot on screen.
        var left = 3 - squash;
        var width = 10 + (squash * 2);
        var top = 5 + lift;
        var height = 10 - lift;

        image.FillRect(x + left, y + top, width, height, palette.Primary);
        image.FillRect(x + left + 1, y + top - 1, width - 2, 1, palette.Primary);
        image.FillRect(x + left, y + top + height - 1, width, 1, palette.Secondary);
        image.FillRect(x + left + 1, y + top + 1, 2, 1, palette.Accent);

        if (facing != Facing.Up)
        {
            var eyeY = y + top + 2;
            if (facing == Facing.Down)
            {
                image.FillRect(x + left + 3, eyeY, 1, 1, palette.Outline);
                image.FillRect(x + left + width - 4, eyeY, 1, 1, palette.Outline);
            }
            else if (facing == Facing.Left)
            {
                image.FillRect(x + left + 3, eyeY, 1, 1, palette.Outline);
            }
            else
            {
                image.FillRect(x + left + width - 4, eyeY, 1, 1, palette.Outline);
            }
        }
    }

    private static void DrawBox(SkinImage image, SkinSourceRect cell, SkinPalette palette, SkinClip clip, int frame)
    {
        var x = cell.X;
        var y = cell.Y;
        var wobble = clip == SkinClip.Walk && frame % 2 == 1 ? 1 : 0;

        var left = x + 2;
        var top = y + 4 + wobble;
        const int Width = 12;
        const int Height = 10;

        image.FillRect(left, top, Width, Height, palette.Primary);
        image.OutlineRect(left, top, Width, Height, palette.Outline);
        image.FillRect(left, top + 4, Width, 1, palette.Secondary);

        if (clip == SkinClip.State && frame > 0)
        {
            // Lid lifts and the dark interior shows, one step per frame.
            image.FillRect(left + 1, top + 1, Width - 2, 3, palette.Outline);
            image.FillRect(left, top - frame, Width, 2, palette.Secondary);
            image.OutlineRect(left, top - frame, Width, 2, palette.Outline);
        }
        else
        {
            image.FillRect(left, top, Width, 2, palette.Secondary);
        }
    }
}
