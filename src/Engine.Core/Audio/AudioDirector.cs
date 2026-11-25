namespace Engine.Core.Audio;

/// <summary>
/// The single audio object a scene holds: music, sound effects and the beat timeline, plus the
/// mixer that joins them. Everything is policy; <see cref="IAudioBackend"/> is the only thing
/// that touches samples.
/// <para>
/// Call <see cref="Update"/> once per simulation step. Music only advances while it is called,
/// which is what makes "pause stops the beat" work: the pause overlay calls
/// <see cref="SetPaused"/> and the scene simply stops receiving updates.
/// </para>
/// <para>
/// Beat listeners run on the simulation thread, in the middle of the update, so they may mutate
/// gameplay state directly. Do not start long work there.
/// </para>
/// </summary>
public sealed class AudioDirector : IDisposable
{
    private readonly IAudioBackend _backend;
    private readonly List<Action<BeatEvent>> _scheduled = new();
    private float _publishedMaster = -1f;

    public AudioDirector(IAudioBackend backend)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));

        Mix = new AudioMix();
        Music = new MusicChannel(backend);
        Sfx = new SfxPool(backend);
    }

    public AudioMix Mix { get; }

    public MusicChannel Music { get; }

    public SfxPool Sfx { get; }

    /// <summary>The playing (or last) track's beat timeline.</summary>
    public MusicClock Clock => Music.Clock;

    public MusicTrack? Track => Music.Track;

    public bool IsPlayingMusic => Music.IsPlaying;

    public bool IsPaused => Music.IsPaused;

    /// <summary>Why the last track or sound failed to load, or null.</summary>
    public string? LastError { get; private set; }

    /// <summary>Fires on every beat, including downbeats.</summary>
    public event Action<BeatEvent>? Beat;

    /// <summary>Fires on downbeats only; the convenience hook for bar-length pulses or hazards.</summary>
    public event Action<BeatEvent>? Bar;

    public bool PlayMusic(MusicTrack track, float fadeSeconds = 0f)
    {
        var ok = Music.Play(track, Mix.MusicGain, fadeSeconds);
        LastError = ok ? null : Music.LastError;
        return ok;
    }

    public bool CrossfadeTo(MusicTrack track, float seconds)
    {
        var ok = Music.Crossfade(track, Mix.MusicGain, seconds);
        LastError = ok ? null : Music.LastError;
        return ok;
    }

    public void StopMusic(float fadeSeconds = 0f) => Music.Stop(fadeSeconds);

    public bool PlaySfx(string id, float volume = 1f, float pitch = 0f, float pan = 0f) =>
        PlaySfx(new AudioClip(id, volume, pitch, pan));

    public bool PlaySfx(AudioClip clip)
    {
        // A dropped trigger is ordinary policy (cooldown, cap), not a load error to report.
        return Sfx.Play(clip, Mix.SfxGain);
    }

    /// <summary>
    /// Runs a callback on the next beat boundary, once. Beat-synced events use this instead of
    /// watching the clock themselves; the director fires them in step with the music.
    /// </summary>
    public void ScheduleOnBeat(Action<BeatEvent> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        _scheduled.Add(callback);
    }

    /// <summary>Freezes music, beat time and in-flight one-shots together.</summary>
    public void SetPaused(bool paused)
    {
        Music.SetPaused(paused);

        if (paused)
        {
            Sfx.StopAll();
        }
    }

    /// <summary>One simulation step: mix, clock, crossings. The only method that makes time pass.</summary>
    public void Update(double deltaSeconds)
    {
        PublishMaster();
        Music.Advance(deltaSeconds, Mix.MusicGain);
        Sfx.Update(deltaSeconds);
        DispatchBeats();
    }

    /// <summary>Stops everything. The backend itself belongs to whoever constructed it.</summary>
    public void Dispose()
    {
        Music.Stop();
        Sfx.StopAll();
        _scheduled.Clear();
        Beat = null;
        Bar = null;
    }

    private void DispatchBeats()
    {
        var beats = Music.BeatEvents;
        if (beats.Count == 0)
        {
            return;
        }

        for (var i = 0; i < beats.Count; i++)
        {
            var beat = beats[i];

            if (_scheduled.Count > 0)
            {
                // Snapshot: a callback may schedule the next beat, which must not run in this one.
                var pending = _scheduled.ToArray();
                _scheduled.Clear();

                foreach (var callback in pending)
                {
                    callback(beat);
                }
            }

            Beat?.Invoke(beat);

            if (beat.IsDownbeat)
            {
                Bar?.Invoke(beat);
            }
        }
    }

    private void PublishMaster()
    {
        if (Math.Abs(Mix.Master - _publishedMaster) < 0.0001f)
        {
            return;
        }

        _publishedMaster = Mix.Master;
        _backend.SetMasterVolume(Mix.Master);
    }
}
