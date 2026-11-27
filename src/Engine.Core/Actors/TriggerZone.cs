using Engine.Core.Maths;

namespace Engine.Core.Actors;

/// <summary>
/// A rectangular zone attached to an actor that starts a cutscene when the player walks into it.
/// <para>
/// It lives on the actor rather than in a list of its own so placement, dragging, selection and
/// deletion are the editor's existing actor interactions - and so a trigger is addressable by
/// actor name like every other authored object.
/// </para>
/// <para>
/// The rectangle is centred on the actor's position and measured in whole cells, which keeps a
/// zone aligned to the grid without storing pixel corners that could drift from the position.
/// </para>
/// </summary>
public sealed record TriggerZone(string CutsceneId, int Width = 1, int Height = 1, bool Once = true)
{
    /// <summary>World-space rectangle for an actor standing at <paramref name="center"/>.</summary>
    public Rect Bounds(Vec2 center, int tileSize)
    {
        var width = Math.Max(1, Width) * tileSize;
        var height = Math.Max(1, Height) * tileSize;

        return Rect.FromCenter(center, width, height);
    }
}
