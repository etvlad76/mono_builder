namespace Engine.Core.Audio;

/// <summary>
/// A fixed bank of one-shot voices with the policy that keeps rapid sounds from clipping or
/// hitching: a per-sound retrigger cooldown, a per-sound concurrency cap, and reuse of the
/// oldest voice when the bank is full.
/// <para>
/// The backend owns the samples; this class owns the decisions. A voice freed by the device is
/// reclaimed in <see cref="Update"/>, so the pool follows reality instead of counting plays.
/// </para>
/// <para>
/// A dropped trigger is not an error: footsteps on every animation frame, or ten hits in one
/// step, are exactly what the cooldown and cap exist to absorb. <see cref="Dropped"/> and
/// <see cref="Stolen"/> make that visible without logging from the hot path.
/// </para>
/// </summary>
public sealed class SfxPool
{
    public const double DefaultCooldownSeconds = 0.04d;
    public const int DefaultMaxVoicesPerSound = 4;

    private readonly IAudioBackend _backend;
    private readonly Voice[] _voices;
    private readonly Dictionary<string, Rule> _rules = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _lastPlayedAt = new(StringComparer.Ordinal);

    private double _elapsed;

    public SfxPool(IAudioBackend backend)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));

        _voices = new Voice[Math.Max(0, backend.SfxVoiceCount)];
        for (var i = 0; i < _voices.Length; i++)
        {
            _voices[i] = new Voice { Slot = i };
        }
    }

    /// <summary>Default retrigger gap for sounds that have no explicit rule.</summary>
    public double CooldownSeconds { get; set; } = DefaultCooldownSeconds;

    /// <summary>Default concurrency ceiling per sound, before stealing starts.</summary>
    public int MaxVoicesPerSound { get; set; } = DefaultMaxVoicesPerSound;

    public int ActiveVoices
    {
        get
        {
            var count = 0;
            for (var i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].Active)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Triggers that reached a voice.</summary>
    public long Played { get; private set; }

    /// <summary>Triggers rejected by a cooldown, a cap, or an empty bank.</summary>
    public long Dropped { get; private set; }

    /// <summary>Triggers that took a voice away from a sound still playing.</summary>
    public long Stolen { get; private set; }

    /// <summary>Per-sound overrides, e.g. a footstep needs a longer gap than a menu click.</summary>
    public void Configure(string id, double cooldownSeconds, int maxVoices)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        _rules[id] = new Rule
        {
            CooldownSeconds = Math.Max(0d, cooldownSeconds),
            MaxVoices = Math.Max(1, maxVoices),
        };
    }

    /// <summary>Starts a clip, or reports false when the policy says it should not sound.</summary>
    public bool Play(AudioClip clip, float gain)
    {
        if (string.IsNullOrWhiteSpace(clip.Id) || _voices.Length == 0)
        {
            Dropped++;
            return false;
        }

        var rule = _rules.TryGetValue(clip.Id, out var configured) ? configured : DefaultRule;
        if (_lastPlayedAt.TryGetValue(clip.Id, out var last) && _elapsed - last < rule.CooldownSeconds)
        {
            Dropped++;
            return false;
        }

        if (_backend.TryLoad(clip.Id) is not { } asset)
        {
            Dropped++;
            return false;
        }

        var slot = ChooseVoice(clip.Id, rule.MaxVoices);
        if (slot < 0)
        {
            Dropped++;
            return false;
        }

        _backend.StartVoice(
            _voices[slot].Slot,
            asset,
            Math.Clamp(clip.Volume * gain, 0f, 1f),
            clip.Pitch,
            clip.Pan);

        _voices[slot] = new Voice { Slot = _voices[slot].Slot, Id = clip.Id, StartedAt = _elapsed, Active = true };
        _lastPlayedAt[clip.Id] = _elapsed;
        Played++;
        return true;
    }

    /// <summary>Reclaims voices the device has finished and advances the cooldown wall clock.</summary>
    public void Update(double deltaSeconds)
    {
        if (deltaSeconds > 0d && !double.IsNaN(deltaSeconds))
        {
            _elapsed += deltaSeconds;
        }

        for (var i = 0; i < _voices.Length; i++)
        {
            if (_voices[i].Active && !_backend.IsVoiceActive(_voices[i].Slot))
            {
                _voices[i] = new Voice { Slot = _voices[i].Slot };
            }
        }
    }

    /// <summary>Silences everything in flight (a pause menu, a level change). Keeps the counters.</summary>
    public void StopAll()
    {
        for (var i = 0; i < _voices.Length; i++)
        {
            if (!_voices[i].Active)
            {
                continue;
            }

            _backend.StopVoice(_voices[i].Slot);
            _voices[i] = new Voice { Slot = _voices[i].Slot };
        }
    }

    private Rule DefaultRule => new()
    {
        CooldownSeconds = Math.Max(0d, CooldownSeconds),
        MaxVoices = Math.Max(1, MaxVoicesPerSound),
    };

    /// <summary>
    /// Free voice, else steal this sound's oldest, else steal the oldest overall. A per-sound cap
    /// is respected first so one machine-gun effect cannot evict every other sound.
    /// </summary>
    private int ChooseVoice(string id, int maxVoices)
    {
        var free = -1;
        var oldestSame = -1;
        var sameCount = 0;
        var oldestAny = -1;

        for (var i = 0; i < _voices.Length; i++)
        {
            ref var voice = ref _voices[i];

            if (!voice.Active)
            {
                if (free < 0)
                {
                    free = i;
                }

                continue;
            }

            if (string.Equals(voice.Id, id, StringComparison.Ordinal))
            {
                sameCount++;

                if (oldestSame < 0 || voice.StartedAt < _voices[oldestSame].StartedAt)
                {
                    oldestSame = i;
                }
            }

            if (oldestAny < 0 || voice.StartedAt < _voices[oldestAny].StartedAt)
            {
                oldestAny = i;
            }
        }

        if (sameCount >= maxVoices)
        {
            if (oldestSame >= 0)
            {
                Stolen++;
                return oldestSame;
            }

            return -1;
        }

        if (free >= 0)
        {
            return free;
        }

        if (oldestAny >= 0)
        {
            Stolen++;
            return oldestAny;
        }

        return -1;
    }

    private struct Rule
    {
        public double CooldownSeconds;
        public int MaxVoices;
    }

    private struct Voice
    {
        public int Slot;
        public string? Id;
        public double StartedAt;
        public bool Active;
    }
}
