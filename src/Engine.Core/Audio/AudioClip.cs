namespace Engine.Core.Audio;

/// <summary>
/// A one-shot sound request: which sound, how loud, how detuned, how far to one side.
/// <para>
/// Pitch and pan use the same -1..1 range the platform mixer exposes, so a caller can pass a
/// value straight through without knowing about MonoGame. Both are clamped on construction,
/// which means a bad value cannot reach the audio device.
/// </para>
/// </summary>
public readonly struct AudioClip
{
    public AudioClip(string id, float volume = 1f, float pitch = 0f, float pan = 0f)
    {
        Id = id ?? string.Empty;
        Volume = Clamp(volume, 0f, 1f);
        Pitch = Clamp(pitch, -1f, 1f);
        Pan = Clamp(pan, -1f, 1f);
    }

    public string Id { get; }

    public float Volume { get; }

    /// <summary>-1 = one octave down, 0 = unchanged, 1 = one octave up.</summary>
    public float Pitch { get; }

    /// <summary>-1 = hard left, 0 = centre, 1 = hard right.</summary>
    public float Pan { get; }

    private static float Clamp(float value, float min, float max) =>
        float.IsNaN(value) ? 0f : Math.Clamp(value, min, max);
}
