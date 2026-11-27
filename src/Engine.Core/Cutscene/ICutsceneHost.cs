using Engine.Core.Actors;
using Engine.Core.Audio;
using Engine.Core.Maths;

namespace Engine.Core.Cutscene;

/// <summary>
/// Everything a <see cref="CutsceneRunner"/> needs from the world, so the runner itself stays
/// pure C# and can be driven headlessly.
/// <para>
/// The runtime supplies this over its playtest scene: actors from the level's
/// <see cref="ActorRegistry"/>, the camera it draws with, the dialogue box on its state stack,
/// the <see cref="AudioDirector"/>, and the session's flags.
/// </para>
/// </summary>
public interface ICutsceneHost
{
    /// <summary>Pixels per grid cell, used to turn authored cells into world positions.</summary>
    int TileSize { get; }

    /// <summary>The world point currently drawn at the centre of the viewport.</summary>
    Vec2 CameraPosition { get; set; }

    /// <summary>Resolves an authored actor name; null when nothing matches.</summary>
    Actor? FindActor(string name);

    /// <summary>
    /// Opens a conversation by file id. Returns false when the file, or the requested node,
    /// cannot be loaded - the runner reports that instead of waiting forever.
    /// </summary>
    bool TrySay(string dialogueId, string? nodeId);

    /// <summary>
    /// How many conversations have been dismissed so far, counting from any number.
    /// <para>
    /// A <c>say</c> step waits for this to move past what it saw when it made its request. Using a
    /// count rather than "is the box open right now" means a line the player dismisses inside a
    /// single frame still ends the step, and a box pushed through a deferred state stack cannot be
    /// mistaken for one that never appeared.
    /// </para>
    /// </summary>
    int DialogueCompletions { get; }

    /// <summary>True while a dialogue box is on screen.</summary>
    bool IsDialogueOpen { get; }

    /// <summary>Fires a one-shot sound. False means it was dropped, not that the cutscene failed.</summary>
    bool PlaySound(string id, float volume, float pitch, float pan);

    /// <summary>Starts or crossfades to a track. False means the asset could not be played.</summary>
    bool PlayMusic(MusicTrack track, float fadeSeconds);

    void StopMusic(float fadeSeconds);

    void SetFlag(string flag, bool value);
}
