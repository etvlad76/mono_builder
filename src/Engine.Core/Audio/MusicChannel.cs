namespace Engine.Core.Audio;

/// <summary>
/// Owns the track that is playing, its <see cref="MusicClock"/>, and the fade state of both
/// voices. Crossfading is done by ramping two backend music voices in opposite directions on
/// every simulation step - deterministic, testable, and independent of how the device mixes.
/// <para>
/// Fades are driven by <see cref="Advance"/>, so the owner must call it every step while music
/// matters. A fade that is never advanced simply holds its last volume; nothing leaks, because a
/// new <see cref="Play"/> or <see cref="Crossfade"/> retires the old voice immediately.
/// </para>
/// <para>
/// When only one music voice is available (a backend that cannot mix two tracks), a crossfade
/// degrades to a hard cut rather than staying silent.
/// </para>
/// </summary>
public sealed class MusicChannel
{
    private readonly IAudioBackend _backend;
    private readonly int[] _voices;
    private readonly List<BeatEvent> _beatEvents = new();

    private int _activeVoice = -1;
    private double _activeDuration;
    private MusicTrack? _track;
    private float _fadeInSeconds;
    private float _fadeInElapsed;

    private int _fadingVoice = -1;
    private float _fadingVolume;
    private float _fadeOutSeconds;
    private float _fadeOutElapsed;

    private bool _paused;

    public MusicChannel(IAudioBackend backend)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));

        var count = Math.Clamp(backend.MusicVoiceCount, 1, 2);
        _voices = new int[count];
        for (var i = 0; i < count; i++)
        {
            _voices[i] = i;
        }
    }

    /// <summary>Beat/bar timeline of the current (or last) track. Always present, never null.</summary>
    public MusicClock Clock { get; private set; } = new();

    public MusicTrack? Track => _track;

    public bool IsPlaying => _track is not null;

    public bool IsPaused => _paused;

    public bool IsCrossfading => _fadingVoice >= 0;

    /// <summary>Set when a track id could not be decoded; the previous track is untouched.</summary>
    public string? LastError { get; private set; }

    /// <summary>
    /// Beat boundaries crossed by the most recent <see cref="Advance"/>. Valid until the next
    /// call; the list is reused so the steady state allocates nothing.
    /// </summary>
    public IReadOnlyList<BeatEvent> BeatEvents => _beatEvents;

    /// <summary>
    /// Starts a track from its beginning. An existing track is stopped immediately (crossfade
    /// when you want the overlap), and <paramref name="fadeSeconds"/> fades the new one in.
    /// </summary>
    public bool Play(MusicTrack track, float gain, float fadeSeconds = 0f)
    {
        ArgumentNullException.ThrowIfNull(track);
        LastError = null;

        if (_backend.TryLoad(track.Id) is not { } asset)
        {
            LastError = $"audio '{track.Id}' could not be loaded";
            return false;
        }

        StopImmediate();

        _track = track;
        _activeVoice = _voices[0];
        _activeDuration = asset.DurationSeconds;
        _backend.StartMusic(_activeVoice, asset, 0f, track.Loop);

        _fadeInSeconds = Math.Max(0f, fadeSeconds);
        _fadeInElapsed = 0f;
        _paused = false;

        Clock = CreateClock(track, asset);
        Clock.Start();
        _beatEvents.Clear();
        ApplyVolume(gain, FadeInPhase());

        return true;
    }

    /// <summary>
    /// Fades to another track. Asking for the track that is already playing is a no-op that
    /// returns true (the desired state already holds); <see cref="Play"/> is how to restart it.
    /// </summary>
    public bool Crossfade(MusicTrack track, float gain, float seconds)
    {
        ArgumentNullException.ThrowIfNull(track);
        LastError = null;

        if (_track is not null && string.Equals(_track.Id, track.Id, StringComparison.Ordinal))
        {
            return true;
        }

        if (seconds <= 0f || _track is null || _activeVoice < 0 || _voices.Length < 2)
        {
            return Play(track, gain, Math.Max(0f, seconds));
        }

        if (_backend.TryLoad(track.Id) is not { } asset)
        {
            LastError = $"audio '{track.Id}' could not be loaded";
            return false;
        }

        // Two voices maximum: a fade still in flight is retired so it cannot compete for the slot.
        if (_fadingVoice >= 0)
        {
            _backend.StopMusic(_fadingVoice);
            _fadingVoice = -1;
        }

        _fadingVoice = _activeVoice;
        _fadingVolume = _track.Volume;
        _fadeOutSeconds = seconds;
        _fadeOutElapsed = 0f;

        _activeVoice = _voices[1];
        _activeDuration = asset.DurationSeconds;
        _backend.StartMusic(_activeVoice, asset, 0f, track.Loop);

        _track = track;
        _fadeInSeconds = seconds;
        _fadeInElapsed = 0f;

        Clock = CreateClock(track, asset);
        Clock.Start();
        _beatEvents.Clear();
        ApplyVolume(gain, FadeInPhase());

        return true;
    }

    /// <summary>Stops the track, optionally fading out. A fade still completes after this call.</summary>
    public void Stop(float fadeSeconds = 0f)
    {
        if (_track is null)
        {
            if (fadeSeconds <= 0f)
            {
                StopImmediate();
            }

            return;
        }

        if (fadeSeconds <= 0f)
        {
            StopImmediate();
            return;
        }

        if (_fadingVoice >= 0)
        {
            _backend.StopMusic(_fadingVoice);
            _fadingVoice = -1;
        }

        _fadingVoice = _activeVoice;
        _fadingVolume = _track.Volume;
        _fadeOutSeconds = fadeSeconds;
        _fadeOutElapsed = 0f;

        _activeVoice = -1;
        _track = null;
        _paused = false;
        _beatEvents.Clear();
        Clock.Reset();
    }

    /// <summary>
    /// Freezes the clock and the audible track together. This is what keeps a pause menu from
    /// desynchronising the beat: both stop, and both resume on the same musical step.
    /// </summary>
    public void SetPaused(bool paused)
    {
        if (_paused == paused)
        {
            return;
        }

        _paused = paused;

        foreach (var voice in _voices)
        {
            _backend.SetMusicPaused(voice, paused);
        }
    }

    /// <summary>
    /// Advances the beat clock, the fades and the applied music volume. Returns how many beats
    /// were crossed; <see cref="BeatEvents"/> holds them.
    /// </summary>
    public int Advance(double deltaSeconds, float gain)
    {
        _beatEvents.Clear();

        var dt = deltaSeconds > 0d && !double.IsNaN(deltaSeconds) ? deltaSeconds : 0d;

        if (_track is not null && _activeVoice >= 0)
        {
            if (!_paused)
            {
                Clock.Advance(dt, _beatEvents);
                _fadeInElapsed += (float)dt;
            }

            ApplyVolume(gain, FadeInPhase());

            // A one-shot stinger ends when its asset does; without this the beat clock would
            // keep counting into silence and drive hazards that have no music behind them.
            if (!_track.Loop && _activeDuration > 0d && Clock.MusicSeconds >= _activeDuration)
            {
                StopImmediate();
            }
        }

        if (_fadingVoice >= 0)
        {
            if (!_paused)
            {
                _fadeOutElapsed += (float)dt;
            }

            var phase = _fadeOutSeconds <= 0f ? 1f : Math.Clamp(_fadeOutElapsed / _fadeOutSeconds, 0f, 1f);
            _backend.SetMusicVolume(_fadingVoice, Math.Clamp(_fadingVolume * gain * (1f - phase), 0f, 1f));

            if (phase >= 1f)
            {
                _backend.StopMusic(_fadingVoice);
                _fadingVoice = -1;
            }
        }

        return _beatEvents.Count;
    }

    private float FadeInPhase() =>
        _fadeInSeconds <= 0f ? 1f : Math.Clamp(_fadeInElapsed / _fadeInSeconds, 0f, 1f);

    private void ApplyVolume(float gain, float fadePhase)
    {
        if (_activeVoice < 0 || _track is null)
        {
            return;
        }

        _backend.SetMusicVolume(_activeVoice, Math.Clamp(_track.Volume * gain * fadePhase, 0f, 1f));
    }

    private void StopImmediate()
    {
        if (_activeVoice >= 0)
        {
            _backend.StopMusic(_activeVoice);
            _activeVoice = -1;
        }

        if (_fadingVoice >= 0)
        {
            _backend.StopMusic(_fadingVoice);
            _fadingVoice = -1;
        }

        _track = null;
        _paused = false;
        Clock.Reset();

        // Beat events from the step that just ran are kept: stopping must not swallow the last
        // beat a track reached. The next Advance clears them.
    }

    private static MusicClock CreateClock(MusicTrack track, AudioAsset asset)
    {
        var loopSeconds = track.Loop
            ? track.LoopSeconds > 0d ? track.LoopSeconds : asset.DurationSeconds
            : 0d;

        return new MusicClock(track.Bpm, track.BeatsPerBar, track.OffsetSeconds, loopSeconds);
    }
}
