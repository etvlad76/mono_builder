namespace Engine.Core.Audio;

/// <summary>
/// A decoded audio asset as the shell reports it: an id, a real duration, and nothing else.
/// <para>
/// The duration matters to gameplay because the music clock needs to know where a loop ends;
/// talking about <c>SoundEffect</c> or <c>Song</c> here would drag MonoGame into the core.
/// </para>
/// </summary>
public readonly struct AudioAsset
{
    public AudioAsset(string id, double durationSeconds)
    {
        Id = id ?? string.Empty;
        DurationSeconds = durationSeconds > 0d && !double.IsNaN(durationSeconds) ? durationSeconds : 0d;
    }

    /// <summary>What the caller asked for: a <c>proc:</c> name or a file under the content root.</summary>
    public string Id { get; }

    /// <summary>Decoded length in seconds; zero when the backend could not measure it.</summary>
    public double DurationSeconds { get; }

    public override string ToString() => $"{Id} ({DurationSeconds:0.###}s)";
}
