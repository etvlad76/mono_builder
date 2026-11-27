using Engine.Core.Audio;
using Engine.Core.Maths;

namespace Engine.Core.Cutscene;

/// <summary>Shared authored defaults, in one place so the reader and the runner cannot disagree.</summary>
public static class CutsceneDefaults
{
    /// <summary>Pixels per second for a <c>moveActor</c> that does not state a speed (3 cells/s at 32 px).</summary>
    public const float MoveSpeed = 96f;

    /// <summary>Seconds for a <c>cameraPan</c> that does not state a duration.</summary>
    public const float CameraPanSeconds = 1f;

    /// <summary>Tempo for a <c>playMusic</c> step that does not state a BPM.</summary>
    public const double Tempo = 120d;

    /// <summary>Gain for a <c>playMusic</c> step that does not state a volume.</summary>
    public const float MusicVolume = 0.7f;
}

/// <summary>
/// One node of an authored cutscene.
/// <para>
/// Steps are immutable: the runner keeps its progress in its own cursors, so the same
/// <see cref="CutsceneScript"/> can be replayed without being reloaded or reset.
/// </para>
/// <para>
/// The tree is deliberately uniform - every node is an object with a <c>type</c>, and containers
/// carry <c>steps</c> - so one algorithmic rule reads, validates and walks the whole file.
/// </para>
/// </summary>
public abstract record CutsceneStep;

/// <summary>Steps that run one after another. The top level of a file is an implicit sequence.</summary>
public sealed record SequenceStep(IReadOnlyList<CutsceneStep> Steps) : CutsceneStep;

/// <summary>How a <see cref="ParallelStep"/> decides it is finished.</summary>
public enum ParallelMode
{
    /// <summary>Every child must finish; the group lasts as long as its slowest step.</summary>
    All,

    /// <summary>The first child to finish ends the group and abandons the rest.</summary>
    Any,
}

/// <summary>
/// Steps that all start together. Two characters can walk while the camera pans, or one actor
/// can hold a pose while a second sequence plays a line.
/// </summary>
public sealed record ParallelStep(IReadOnlyList<CutsceneStep> Steps, ParallelMode Mode = ParallelMode.All)
    : CutsceneStep;

/// <summary>
/// Walks an actor to the centre of a grid cell.
/// <para>
/// Deliberately a straight-line tween: cutscenes place their characters rather than solving
/// navigation, so tile solidity and pathfinding are not consulted.
/// </para>
/// </summary>
public sealed record MoveActorStep(string Actor, GridPos To, float Speed = CutsceneDefaults.MoveSpeed)
    : CutsceneStep;

/// <summary>Turns an actor to a facing without moving it.</summary>
public sealed record FaceActorStep(string Actor, Facing Facing) : CutsceneStep;

/// <summary>
/// Sets an actor's state for a while, then restores the previous one.
/// <see cref="Seconds"/> of 0 holds the state for the rest of the cutscene.
/// </summary>
public sealed record PlayAnimationStep(string Actor, string State, float Seconds = 0f) : CutsceneStep;

/// <summary>
/// Hands a conversation to the dialogue box and waits for it to be dismissed.
/// <see cref="Node"/> empty starts at the script's own start node.
/// </summary>
public sealed record SayStep(string Dialogue, string? Node = null) : CutsceneStep;

/// <summary>Burns time without doing anything else.</summary>
public sealed record WaitStep(float Seconds) : CutsceneStep;

/// <summary>Pans the camera to the centre of a grid cell over <see cref="Seconds"/>.</summary>
public sealed record CameraPanStep(GridPos To, float Seconds = CutsceneDefaults.CameraPanSeconds) : CutsceneStep;

/// <summary>Fires a one-shot sound. A dropped voice (cooldown, cap) is ordinary, not an error.</summary>
public sealed record PlaySoundStep(string Sound, float Volume = 1f, float Pitch = 0f, float Pan = 0f)
    : CutsceneStep;

/// <summary>Starts or crossfades to a track, using the same <see cref="MusicTrack"/> a level carries.</summary>
public sealed record PlayMusicStep(MusicTrack Track, float FadeSeconds = 0f) : CutsceneStep;

/// <summary>Stops the music, optionally fading.</summary>
public sealed record StopMusicStep(float FadeSeconds = 0f) : CutsceneStep;

/// <summary>Sets or clears a session flag - the same store dialogue effects write to.</summary>
public sealed record SetFlagStep(string Flag, bool Value = true) : CutsceneStep;

/// <summary>
/// A whole cutscene as authored in <c>cutscenes/&lt;id&gt;.json</c>: a top-level sequence of steps.
/// </summary>
public sealed class CutsceneScript
{
    private static readonly IReadOnlyList<CutsceneStep> NoSteps = Array.Empty<CutsceneStep>();

    public CutsceneScript(string id, IReadOnlyList<CutsceneStep>? steps = null)
    {
        Id = id ?? string.Empty;
        Steps = steps ?? NoSteps;
    }

    public string Id { get; }

    /// <summary>The top-level sequence. Always walked in order; use a parallel step to overlap.</summary>
    public IReadOnlyList<CutsceneStep> Steps { get; }
}
