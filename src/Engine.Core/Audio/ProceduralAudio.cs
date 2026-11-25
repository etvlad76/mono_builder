namespace Engine.Core.Audio;

/// <summary>
/// The audio equivalent of <c>proc:</c> skins: deterministic placeholder sounds synthesised as
/// 16-bit PCM WAV bytes, so the engine and the level format have something audible without a
/// content pipeline or a checked-in binary asset.
/// <list type="bullet">
/// <item><c>proc:metronome</c> - two bars of 120 BPM 4/4 clicks, accent on the downbeat, 4.000 s.</item>
/// <item><c>proc:click</c>, <c>proc:thud</c>, <c>proc:chime</c> - one-shot effect examples.</item>
/// </list>
/// The metronome's clicks land exactly on the beat grid the clock reports, which is what the
/// self test asserts; that is the cheap proof that "music time" and "authored BPM" agree.
/// </summary>
public static class ProceduralAudio
{
    public const string Prefix = "proc:";
    public const int SampleRate = 22050;
    public const double MetronomeBpm = 120d;
    public const int MetronomeBeatsPerBar = 4;
    public const int MetronomeBars = 2;

    public static bool IsProcedural(string? id) =>
        id is not null && id.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>
    /// Builds the WAV bytes for a <c>proc:</c> id. Returns false for an unknown name so the
    /// caller can report a typo instead of playing silence.
    /// </summary>
    public static bool TryCreate(string? id, out byte[] wav, out double durationSeconds)
    {
        wav = Array.Empty<byte>();
        durationSeconds = 0d;

        if (!IsProcedural(id))
        {
            return false;
        }

        var name = id![Prefix.Length..].Trim().ToLowerInvariant();
        var samples = name switch
        {
            "metronome" => MetronomeSamples(),
            "click" => Click(),
            "thud" => Thud(),
            "chime" => Chime(),
            _ => null,
        };

        if (samples is null)
        {
            return false;
        }

        wav = Encode(samples, SampleRate);
        durationSeconds = samples.Length / (double)SampleRate;
        return true;
    }

    /// <summary>One bar of clicks as 16-bit samples; shared by the metronome and the self test.</summary>
    public static short[] MetronomeSamples()
    {
        var beats = MetronomeBeatsPerBar * MetronomeBars;
        var secondsPerBeat = 60d / MetronomeBpm;
        var total = (int)Math.Round(beats * secondsPerBeat * SampleRate);
        var buffer = new float[total];

        for (var beat = 0; beat < beats; beat++)
        {
            var start = (int)Math.Round(beat * secondsPerBeat * SampleRate);
            var accent = beat % MetronomeBeatsPerBar == 0;
            AddTone(buffer, start, accent ? 1500d : 1000d, accent ? 0.6d : 0.4d, 0.045d, 60d);
        }

        return ToPcm16(buffer);
    }

    private static short[] Click()
    {
        var buffer = new float[(int)Math.Round(0.05d * SampleRate)];
        AddTone(buffer, 0, 900d, 0.5d, 0.05d, 45d);
        return ToPcm16(buffer);
    }

    private static short[] Thud()
    {
        const double seconds = 0.16d;
        var total = (int)Math.Round(seconds * SampleRate);
        var buffer = new float[total];
        var phase = 0d;

        for (var i = 0; i < total; i++)
        {
            var t = i / (double)SampleRate;
            var hz = 90d - (40d * (t / seconds));
            phase += 2d * Math.PI * hz / SampleRate;
            buffer[i] = (float)(Math.Sin(phase) * Math.Exp(-18d * t) * 0.7d);
        }

        return ToPcm16(buffer);
    }

    private static short[] Chime()
    {
        const double seconds = 0.45d;
        var total = (int)Math.Round(seconds * SampleRate);
        var buffer = new float[total];

        for (var i = 0; i < total; i++)
        {
            var t = i / (double)SampleRate;
            var tone = (Math.Sin(2d * Math.PI * 880d * t) * Math.Exp(-6d * t) * 0.35d)
                + (Math.Sin(2d * Math.PI * 1320d * t) * Math.Exp(-9d * t) * 0.2d);
            buffer[i] = (float)tone;
        }

        return ToPcm16(buffer);
    }

    /// <summary>Adds a decaying sine burst at a sample offset, with a one-millisecond attack.</summary>
    private static void AddTone(float[] buffer, int start, double hz, double gain, double seconds, double decay)
    {
        if (start < 0 || start >= buffer.Length)
        {
            return;
        }

        var count = Math.Min(buffer.Length - start, (int)Math.Round(seconds * SampleRate));
        var attack = SampleRate * 0.001d;

        for (var i = 0; i < count; i++)
        {
            var t = i / (double)SampleRate;
            var envelope = Math.Exp(-decay * t) * Math.Min(1d, i / attack);
            buffer[start + i] += (float)(Math.Sin(2d * Math.PI * hz * t) * envelope * gain);
        }
    }

    private static short[] ToPcm16(float[] buffer)
    {
        var samples = new short[buffer.Length];

        for (var i = 0; i < buffer.Length; i++)
        {
            var value = Math.Clamp(buffer[i], -1f, 1f);
            samples[i] = (short)Math.Round(value * short.MaxValue);
        }

        return samples;
    }

    /// <summary>Wraps mono 16-bit samples in a minimal RIFF/WAVE header (44 bytes).</summary>
    public static byte[] Encode(short[] samples, int sampleRate)
    {
        ArgumentNullException.ThrowIfNull(samples);
        if (sampleRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "Sample rate must be positive.");
        }

        var dataBytes = samples.Length * 2;
        var wav = new byte[44 + dataBytes];

        WriteAscii(wav, 0, "RIFF");
        WriteInt32(wav, 4, 36 + dataBytes);
        WriteAscii(wav, 8, "WAVE");
        WriteAscii(wav, 12, "fmt ");
        WriteInt32(wav, 16, 16);            // PCM chunk size
        WriteInt16(wav, 20, 1);             // format: PCM
        WriteInt16(wav, 22, 1);             // channels: mono
        WriteInt32(wav, 24, sampleRate);
        WriteInt32(wav, 28, sampleRate * 2); // byte rate
        WriteInt16(wav, 32, 2);             // block align
        WriteInt16(wav, 34, 16);            // bits per sample
        WriteAscii(wav, 36, "data");
        WriteInt32(wav, 40, dataBytes);

        for (var i = 0; i < samples.Length; i++)
        {
            wav[44 + (i * 2)] = (byte)(samples[i] & 0xFF);
            wav[45 + (i * 2)] = (byte)((samples[i] >> 8) & 0xFF);
        }

        return wav;
    }

    private static void WriteAscii(byte[] target, int offset, string value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            target[offset + i] = (byte)value[i];
        }
    }

    private static void WriteInt32(byte[] target, int offset, int value)
    {
        target[offset] = (byte)(value & 0xFF);
        target[offset + 1] = (byte)((value >> 8) & 0xFF);
        target[offset + 2] = (byte)((value >> 16) & 0xFF);
        target[offset + 3] = (byte)((value >> 24) & 0xFF);
    }

    private static void WriteInt16(byte[] target, int offset, int value)
    {
        target[offset] = (byte)(value & 0xFF);
        target[offset + 1] = (byte)((value >> 8) & 0xFF);
    }
}
