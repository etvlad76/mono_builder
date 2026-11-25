namespace Engine.Core.Actors;

/// <summary>
/// Back-to-front order for drawing actors: lower <see cref="Actor.Layer"/> first, then the actor
/// further down the screen, so a layer-1 actor always covers layer-0 actors regardless of Y.
/// <para>
/// Both scenes draw through this and the editor picks through <see cref="ForPicking"/>, so the
/// actor you see on top is the one a click selects.
/// </para>
/// </summary>
public static class ActorDrawOrder
{
    /// <summary>Draw order: layer ascending, then Y ascending (lower on screen draws later).</summary>
    public static IEnumerable<Actor> ForDrawing(IEnumerable<Actor> actors) =>
        actors.OrderBy(actor => actor.Layer).ThenBy(actor => actor.Position.Y);

    /// <summary>Hit-test order: the inverse of <see cref="ForDrawing"/>, so the topmost actor wins.</summary>
    public static IEnumerable<Actor> ForPicking(IEnumerable<Actor> actors) =>
        actors.OrderByDescending(actor => actor.Layer).ThenByDescending(actor => actor.Position.Y);
}
