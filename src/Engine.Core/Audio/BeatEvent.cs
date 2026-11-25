namespace Engine.Core.Audio;

/// <summary>
/// One beat boundary the music clock crossed during a step.
/// <para>
/// <see cref="Index"/> is monotonic for the life of the clock, so a listener can tell repeat 3 of
/// the loop from repeat 1; the musical position is <see cref="BeatInBar"/>, <see cref="Bar"/> and
/// <see cref="Loop"/>, all counted inside the current loop.
/// </para>
/// </summary>
public readonly struct BeatEvent
{
    public BeatEvent(long index, int beatInBar, long bar, long loop, double songSeconds)
    {
        Index = index;
        BeatInBar = beatInBar;
        Bar = bar;
        Loop = loop;
        SongSeconds = songSeconds;
    }

    /// <summary>Absolute beat number since the track started; never resets on a loop.</summary>
    public long Index { get; }

    /// <summary>0-based beat inside the bar.</summary>
    public int BeatInBar { get; }

    /// <summary>0-based bar inside the current loop.</summary>
    public long Bar { get; }

    /// <summary>0-based repeat of the loop.</summary>
    public long Loop { get; }

    /// <summary>Where this beat falls on the track's own timeline.</summary>
    public double SongSeconds { get; }

    public bool IsDownbeat => BeatInBar == 0;
}
