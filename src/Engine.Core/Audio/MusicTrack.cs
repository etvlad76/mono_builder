namespace Engine.Core.Audio;

/// <summary>
/// A level's background track: what to play, and the tempo grid gameplay can sync to.
/// <para>
/// This is what <c>levels/*.json</c> carries in its <c>music</c> block. Defaults are forgiving so a
/// hand-written <c>{ "track": "..." }</c> plays at 120 BPM in 4/4 without further ceremony.
/// </para>
/// <para>
/// <see cref="LoopSeconds"/> is the musical loop length. Leave it at zero to use the decoded
/// asset duration (the common case, and the only correct one when the file's loop is exact).
/// Set it when the file has a lead-in or trailing silence that should not count toward the beat
/// grid - the loop point must still land on a bar, or bar numbers drift one beat per repeat.
/// </para>
/// </summary>
public sealed class MusicTrack
{
    /// <summary>A <c>proc:</c> name or a path under the content root, e.g. <c>audio/boss.wav</c>.</summary>
    public string Id { get; set; } = string.Empty;

    public double Bpm { get; set; } = 120d;

    public int BeatsPerBar { get; set; } = 4;

    /// <summary>Seconds of the file before the first downbeat. The clock holds beat 0 until then.</summary>
    public double OffsetSeconds { get; set; }

    /// <summary>Musical loop length in seconds; zero means "the asset's duration".</summary>
    public double LoopSeconds { get; set; }

    /// <summary>Per-track gain, 0..1, before the music bus gain.</summary>
    public float Volume { get; set; } = 0.7f;

    public bool Loop { get; set; } = true;
}
