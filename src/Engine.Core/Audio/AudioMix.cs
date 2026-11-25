namespace Engine.Core.Audio;

/// <summary>
/// The mixer's three gains, and the mute switches that sit on top of them.
/// <para>
/// <see cref="Master"/> is published to the backend as a device-wide gain (MonoGame's
/// <c>SoundEffect.MasterVolume</c>), so it affects voices that are already playing. The channel
/// gains are multiplied into each voice the director starts or updates, which is why music
/// follows a slider change immediately while a one-shot keeps the level it started with.
/// </para>
/// <para>Every value is clamped, so a settings file cannot produce a negative or overdriven mix.</para>
/// </summary>
public sealed class AudioMix
{
    private float _master = 1f;
    private float _music = 0.8f;
    private float _sfx = 1f;

    /// <summary>Device-wide gain, 0..1. Applied by the backend, not by the channel gains.</summary>
    public float Master
    {
        get => _master;
        set => _master = Clamp01(value);
    }

    /// <summary>Music bus gain, 0..1. Multiplied into the track volume on every step.</summary>
    public float Music
    {
        get => _music;
        set => _music = Clamp01(value);
    }

    /// <summary>Sound-effect bus gain, 0..1. Multiplied into each triggered clip.</summary>
    public float Sfx
    {
        get => _sfx;
        set => _sfx = Clamp01(value);
    }

    public bool MusicMuted { get; set; }

    public bool SfxMuted { get; set; }

    /// <summary>What the music channel multiplies into the track volume.</summary>
    public float MusicGain => MusicMuted ? 0f : _music;

    /// <summary>What the SFX pool multiplies into a clip's own volume.</summary>
    public float SfxGain => SfxMuted ? 0f : _sfx;

    private static float Clamp01(float value) => float.IsNaN(value) ? 0f : Math.Clamp(value, 0f, 1f);
}
