namespace Engine.Core.Audio;

/// <summary>
/// The musical timeline of one track, advanced by simulation time rather than by the audio
/// device. This is the whole point of the design: gameplay, hazards and visual pulses read one
/// clock that is deterministic and testable, while the shell just plays samples.
/// <para>
/// Feed <see cref="Advance"/> the fixed step delta and collect the beat boundaries it crossed.
/// While the track is in its lead-in (<see cref="OffsetSeconds"/>) musical time is negative and
/// no beat fires; beat 0 fires on the first step at or after the first downbeat.
/// </para>
/// <para>
/// Looping wraps the musical position and the beat/bar counters, but <see cref="Beat"/> and
/// <see cref="ElapsedBeats"/> keep counting, so "schedule this in eight beats" survives a loop
/// point. That is correct as long as the loop is a whole number of beats; a loop that is not
/// shifts the bar grid by the remainder on every repeat.
/// </para>
/// </summary>
public sealed class MusicClock
{
    /// <summary>Ceiling per step, so a huge delta cannot spin the beat loop.</summary>
    private const int MaxEventsPerAdvance = 32;

    private long _nextBeat;
    private double _songSeconds;
    private bool _started;

    public MusicClock(double bpm = 120d, int beatsPerBar = 4, double offsetSeconds = 0d, double loopSeconds = 0d)
    {
        // Lenient construction: a hand-edited level with "bpm": 0 still plays at 120 rather than
        // dividing by zero in the middle of a playtest.
        Bpm = IsPositive(bpm) ? bpm : 120d;
        BeatsPerBar = beatsPerBar > 0 ? beatsPerBar : 4;
        OffsetSeconds = IsPositive(offsetSeconds) ? offsetSeconds : 0d;
        LoopSeconds = IsPositive(loopSeconds) ? loopSeconds : 0d;
        BeatsPerLoop = LoopSeconds > 0d
            ? Math.Max(1L, (long)Math.Round(LoopSeconds / SecondsPerBeat))
            : 0L;
    }

    public double Bpm { get; }

    public int BeatsPerBar { get; }

    public double OffsetSeconds { get; }

    /// <summary>Musical loop length in seconds; zero means the track does not loop.</summary>
    public double LoopSeconds { get; }

    /// <summary>Whole beats in one loop, or zero when looping is off.</summary>
    public long BeatsPerLoop { get; }

    public double SecondsPerBeat => 60d / Bpm;

    public bool IsRunning => _started;

    /// <summary>Monotonic seconds since <see cref="Start"/>, including the lead-in.</summary>
    public double SongSeconds => _songSeconds;

    /// <summary>Seconds on the beat grid; negative during the lead-in.</summary>
    public double MusicSeconds => _songSeconds - OffsetSeconds;

    /// <summary>Fractional beats since the grid started; negative during the lead-in.</summary>
    public double ElapsedBeats => MusicSeconds / SecondsPerBeat;

    /// <summary>Absolute beat number, monotonic across loops.</summary>
    public long Beat => (long)Math.Floor(ElapsedBeats);

    /// <summary>Fraction of the current beat already elapsed, in [0, 1).</summary>
    public double BeatPhase
    {
        get
        {
            var elapsed = ElapsedBeats;
            return elapsed - Math.Floor(elapsed);
        }
    }

    /// <summary>Beat number inside the current loop.</summary>
    public long BeatInLoop => LoopSeconds > 0d ? Mod(Beat, BeatsPerLoop) : Beat;

    public int BeatInBar => (int)(BeatInLoop % BeatsPerBar);

    public long BarIndex => BeatInLoop / BeatsPerBar;

    public long LoopIndex => LoopSeconds > 0d ? FloorDiv(Beat, BeatsPerLoop) : 0L;

    /// <summary>Progress through the bar, 0 at the downbeat and approaching 1 before the next.</summary>
    public double BarPhase => (BeatInBar + BeatPhase) / BeatsPerBar;

    /// <summary>Position inside the current loop, negative during the lead-in.</summary>
    public double LoopPositionSeconds
    {
        get
        {
            var music = MusicSeconds;
            return LoopSeconds > 0d ? Mod(music, LoopSeconds) : music;
        }
    }

    /// <summary>Seconds until the next beat; during the lead-in, until beat 0.</summary>
    public double SecondsToNextBeat
    {
        get
        {
            if (!_started)
            {
                return 0d;
            }

            var elapsed = ElapsedBeats;
            if (elapsed < 0d)
            {
                return -elapsed * SecondsPerBeat;
            }

            return (1d - BeatPhase) * SecondsPerBeat;
        }
    }

    /// <summary>Starts the clock at zero. Calling it again restarts, so a track replay is explicit.</summary>
    public void Start()
    {
        _started = true;
        _songSeconds = 0d;
        _nextBeat = 0L;
    }

    public void Reset()
    {
        _started = false;
        _songSeconds = 0d;
        _nextBeat = 0L;
    }

    /// <summary>
    /// Adds simulation time and appends every beat boundary crossed to <paramref name="beats"/>.
    /// Returns how many were appended. The caller owns the list, which keeps this allocation-free
    /// on the hot path.
    /// </summary>
    public int Advance(double deltaSeconds, List<BeatEvent>? beats = null)
    {
        if (!_started || !IsPositive(deltaSeconds))
        {
            return 0;
        }

        _songSeconds += deltaSeconds;

        var elapsed = ElapsedBeats;
        if (elapsed < 0d)
        {
            return 0;
        }

        var last = (long)Math.Floor(elapsed);
        var count = 0;

        while (_nextBeat <= last)
        {
            beats?.Add(CreateEvent(_nextBeat));
            count++;
            _nextBeat++;

            if (count >= MaxEventsPerAdvance)
            {
                // Pathological delta: keep the clock honest instead of freezing the game here.
                _nextBeat = last + 1;
                break;
            }
        }

        return count;
    }

    private BeatEvent CreateEvent(long index)
    {
        var wrapped = LoopSeconds > 0d ? Mod(index, BeatsPerLoop) : index;
        var loop = LoopSeconds > 0d ? FloorDiv(index, BeatsPerLoop) : 0L;

        return new BeatEvent(
            index,
            (int)(wrapped % BeatsPerBar),
            wrapped / BeatsPerBar,
            loop,
            OffsetSeconds + (index * SecondsPerBeat));
    }

    private static bool IsPositive(double value) =>
        value > 0d && !double.IsNaN(value) && !double.IsInfinity(value);

    private static long Mod(long value, long modulus)
    {
        var result = value % modulus;
        return result < 0L ? result + modulus : result;
    }

    private static long FloorDiv(long value, long divisor)
    {
        var quotient = value / divisor;
        return value % divisor < 0L ? quotient - 1L : quotient;
    }

    private static double Mod(double value, double modulus)
    {
        var result = value % modulus;
        return result < 0d ? result + modulus : result;
    }
}
