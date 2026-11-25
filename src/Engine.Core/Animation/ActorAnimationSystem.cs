using Engine.Core.Actors;
using Engine.Core.Time;

namespace Engine.Core.Animation;

/// <summary>
/// Advances every active actor's animation once per fixed step, using each actor's own movement
/// as the distance signal. Inactive actors are skipped, so despawned things stop costing time.
/// </summary>
public sealed class ActorAnimationSystem
{
    /// <summary>Returns the number of actors advanced.</summary>
    public int Update(ActorRegistry actors, in FrameTime time)
    {
        ArgumentNullException.ThrowIfNull(actors);

        var updated = 0;
        foreach (var actor in actors.All)
        {
            if (!actor.Active)
            {
                continue;
            }

            actor.Animation.Tick(time, actor.Position);
            updated++;
        }

        return updated;
    }
}
