namespace Engine.Core.Audio;

/// <summary>
/// Everything the audio director needs from the platform, and nothing more.
/// <para>
/// It is deliberately dumb: it loads bytes, starts and stops voices at an index, sets a volume,
/// pauses music and sets a master gain. All policy - crossfades, pooling, cooldowns, beat
/// timing - lives in the core, so it can be tested without an audio device.
/// </para>
/// <para>
/// Voice indices are supplied by the backend through <see cref="MusicVoiceCount"/> and
/// <see cref="SfxVoiceCount"/>; an out-of-range index is ignored rather than thrown, because a
/// missing device must never take the game down.
/// </para>
/// </summary>
public interface IAudioBackend
{
    /// <summary>Music voices available. Two are needed for a crossfade; one degrades to a hard cut.</summary>
    int MusicVoiceCount { get; }

    /// <summary>One-shot voices available. The pool steals the oldest when they are all busy.</summary>
    int SfxVoiceCount { get; }

    /// <summary>Decodes an id, or returns null with the reason logged by the shell.</summary>
    AudioAsset? TryLoad(string id);

    void StartMusic(int voice, AudioAsset asset, float volume, bool loop);

    void SetMusicVolume(int voice, float volume);

    void SetMusicPaused(int voice, bool paused);

    void StopMusic(int voice);

    void StartVoice(int voice, AudioAsset asset, float volume, float pitch, float pan);

    void StopVoice(int voice);

    /// <summary>True while that one-shot voice is still sounding. The pool frees slots with this.</summary>
    bool IsVoiceActive(int voice);

    void SetMasterVolume(float volume);
}
