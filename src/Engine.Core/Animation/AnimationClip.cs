using Engine.Core.Skin;

namespace Engine.Core.Animation;

/// <summary>What drives frame advancement for a clip.</summary>
public enum AnimationDriver
{
    /// <summary>Advance per simulation tick. Use for windups, holds and object states.</summary>
    Ticks = 0,

    /// <summary>Advance per pixel travelled. Use for locomotion so a slow walker animates slowly.</summary>
    Distance = 1,
}

/// <summary>
/// Timing definition of one clip. <see cref="UnitsPerFrame"/> is interpreted by
/// <see cref="Driver"/>: ticks per frame, or pixels travelled per frame.
/// </summary>
public readonly record struct AnimationClip(
    SkinClip Clip,
    int FrameCount,
    AnimationDriver Driver,
    float UnitsPerFrame,
    bool Loop);

/// <summary>
/// The canonical clip table. Every timing value lives here, so animation feel is tuned in one
/// place rather than per character.
/// </summary>
public static class AnimationClips
{
    /// <summary>Two-frame breathing loop, half a second per frame of simulated time.</summary>
    public static readonly AnimationClip Idle = new(SkinClip.Idle, 2, AnimationDriver.Ticks, 30f, Loop: true);

    /// <summary>
    /// Locomotion driven by distance: 12 px per frame means a character at 96 px/s cycles
    /// 8 frames per second, and at 48 px/s cycles 4 - the walk always matches the ground speed.
    /// </summary>
    public static readonly AnimationClip Walk = new(SkinClip.Walk, 4, AnimationDriver.Distance, 12f, Loop: true);

    /// <summary>One-shot action: 4 frames x 5 ticks = 20 ticks (333 ms of simulated time).</summary>
    public static readonly AnimationClip Interact = new(SkinClip.Interact, 4, AnimationDriver.Ticks, 5f, Loop: false);

    /// <summary>One-shot object state change: 4 frames x 8 ticks, then holds the last frame.</summary>
    public static readonly AnimationClip State = new(SkinClip.State, 4, AnimationDriver.Ticks, 8f, Loop: false);

    public static AnimationClip Get(SkinClip clip) => clip switch
    {
        SkinClip.Walk => Walk,
        SkinClip.Interact => Interact,
        SkinClip.State => State,
        _ => Idle,
    };
}
