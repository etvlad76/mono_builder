using Engine.Core.Audio;
using Microsoft.Xna.Framework.Audio;

namespace Engine.Runtime.Audio;

/// <summary>
/// The MonoGame side of the audio seam: WAV files and <c>proc:</c> tones decoded to
/// <see cref="SoundEffect"/>s, two music voices for crossfades, and a fixed bank of one-shot
/// voices.
/// <para>
/// Everything is played through <see cref="SoundEffectInstance"/> rather than
/// <c>Song</c>/<c>MediaPlayer</c>: only instances give per-track volume (so a real crossfade) and
/// they need no content pipeline. The cost is that the platform cannot report a playback
/// position, which is exactly why the beat clock lives in the core and is advanced by simulation
/// time.
/// </para>
/// <para>
/// Instance reuse is what keeps rapid effects smooth: a voice slot keeps its instance while the
/// sound stays the same, and instances released by a slot are parked per sound id for the next
/// trigger instead of being allocated again.
/// </para>
/// </summary>
public sealed class MonoGameAudioBackend : IAudioBackend, IDisposable
{
    private const int MusicSlots = 2;
    private const int SfxSlots = 24;
    private const int SpareInstancesPerSound = 4;

    private readonly string _contentRoot;
    private readonly Dictionary<string, SoundEffect> _effects = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<SoundEffectInstance>> _spare = new(StringComparer.Ordinal);
    private readonly HashSet<string> _failed = new(StringComparer.Ordinal);
    private readonly SoundEffectInstance?[] _musicInstances = new SoundEffectInstance?[MusicSlots];
    private readonly string?[] _musicAsset = new string?[MusicSlots];
    private readonly SoundEffectInstance?[] _sfxInstances = new SoundEffectInstance?[SfxSlots];
    private readonly string?[] _sfxAsset = new string?[SfxSlots];

    private bool _deviceAvailable = true;
    private bool _disposed;

    public MonoGameAudioBackend(string contentRoot)
    {
        _contentRoot = contentRoot ?? throw new ArgumentNullException(nameof(contentRoot));
    }

    public int MusicVoiceCount => MusicSlots;

    public int SfxVoiceCount => SfxSlots;

    public AudioAsset? TryLoad(string id)
    {
        var effect = TryGetEffect(id);
        return effect is null ? null : new AudioAsset(id, effect.Duration.TotalSeconds);
    }

    public void StartMusic(int voice, AudioAsset asset, float volume, bool loop)
    {
        if (!InRange(voice, MusicSlots) || !_deviceAvailable)
        {
            return;
        }

        var effect = TryGetEffect(asset.Id);
        if (effect is null)
        {
            return;
        }

        try
        {
            if (_musicInstances[voice] is null
                || !string.Equals(_musicAsset[voice], asset.Id, StringComparison.Ordinal))
            {
                _musicInstances[voice]?.Dispose();
                _musicInstances[voice] = effect.CreateInstance();
                _musicAsset[voice] = asset.Id;
            }

            var instance = _musicInstances[voice]!;
            instance.Stop();
            instance.IsLooped = loop;
            instance.Volume = Math.Clamp(volume, 0f, 1f);
            instance.Play();
        }
        catch (Exception ex)
        {
            WarnDevice(ex);
        }
    }

    public void SetMusicVolume(int voice, float volume)
    {
        if (!InRange(voice, MusicSlots) || !_deviceAvailable)
        {
            return;
        }

        if (_musicInstances[voice] is { } instance)
        {
            instance.Volume = Math.Clamp(volume, 0f, 1f);
        }
    }

    public void SetMusicPaused(int voice, bool paused)
    {
        if (!InRange(voice, MusicSlots) || !_deviceAvailable)
        {
            return;
        }

        if (_musicInstances[voice] is not { } instance)
        {
            return;
        }

        try
        {
            if (paused && instance.State == SoundState.Playing)
            {
                instance.Pause();
            }
            else if (!paused && instance.State == SoundState.Paused)
            {
                instance.Resume();
            }
        }
        catch (Exception ex)
        {
            WarnDevice(ex);
        }
    }

    public void StopMusic(int voice)
    {
        if (!InRange(voice, MusicSlots))
        {
            return;
        }

        _musicInstances[voice]?.Stop();
    }

    public void StartVoice(int voice, AudioAsset asset, float volume, float pitch, float pan)
    {
        if (!InRange(voice, SfxSlots) || !_deviceAvailable)
        {
            return;
        }

        var effect = TryGetEffect(asset.Id);
        if (effect is null)
        {
            return;
        }

        try
        {
            var instance = _sfxInstances[voice];
            if (instance is not null && !string.Equals(_sfxAsset[voice], asset.Id, StringComparison.Ordinal))
            {
                instance.Stop();
                Park(instance, _sfxAsset[voice]);
                instance = null;
                _sfxInstances[voice] = null;
            }

            instance ??= Rent(effect, asset.Id);
            if (instance is null)
            {
                return;
            }

            instance.Stop();
            instance.IsLooped = false;
            instance.Volume = Math.Clamp(volume, 0f, 1f);
            instance.Pitch = Math.Clamp(pitch, -1f, 1f);
            instance.Pan = Math.Clamp(pan, -1f, 1f);
            instance.Play();

            _sfxInstances[voice] = instance;
            _sfxAsset[voice] = asset.Id;
        }
        catch (Exception ex)
        {
            WarnDevice(ex);
        }
    }

    public void StopVoice(int voice)
    {
        if (!InRange(voice, SfxSlots))
        {
            return;
        }

        _sfxInstances[voice]?.Stop();
    }

    public bool IsVoiceActive(int voice) =>
        InRange(voice, SfxSlots) && _sfxInstances[voice] is { State: SoundState.Playing };

    public void SetMasterVolume(float volume)
    {
        try
        {
            SoundEffect.MasterVolume = Math.Clamp(volume, 0f, 1f);
        }
        catch (Exception ex)
        {
            WarnDevice(ex);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        foreach (var instance in _musicInstances)
        {
            instance?.Dispose();
        }

        foreach (var instance in _sfxInstances)
        {
            instance?.Dispose();
        }

        foreach (var list in _spare.Values)
        {
            foreach (var instance in list)
            {
                instance.Dispose();
            }
        }

        foreach (var effect in _effects.Values)
        {
            effect.Dispose();
        }

        _spare.Clear();
        _effects.Clear();
        _failed.Clear();

        try
        {
            SoundEffect.MasterVolume = 1f;
        }
        catch (Exception)
        {
            // No device to reset; nothing to do on the way out.
        }
    }

    private SoundEffectInstance? Rent(SoundEffect effect, string id)
    {
        if (_spare.TryGetValue(id, out var list) && list.Count > 0)
        {
            var index = list.Count - 1;
            var instance = list[index];
            list.RemoveAt(index);
            return instance;
        }

        return effect.CreateInstance();
    }

    private void Park(SoundEffectInstance instance, string? id)
    {
        if (id is null)
        {
            instance.Dispose();
            return;
        }

        if (!_spare.TryGetValue(id, out var list))
        {
            list = new List<SoundEffectInstance>();
            _spare[id] = list;
        }

        if (list.Count >= SpareInstancesPerSound)
        {
            instance.Dispose();
            return;
        }

        list.Add(instance);
    }

    private SoundEffect? TryGetEffect(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !_deviceAvailable)
        {
            return null;
        }

        if (_effects.TryGetValue(id, out var cached))
        {
            return cached;
        }

        // A missing id is reported once, not on every trigger that keeps asking for it.
        if (_failed.Contains(id))
        {
            return null;
        }

        try
        {
            byte[] bytes;

            if (ProceduralAudio.IsProcedural(id))
            {
                if (!ProceduralAudio.TryCreate(id, out bytes, out _))
                {
                    _failed.Add(id);
                    Console.WriteLine($"audio: unknown procedural sound '{id}'");
                    return null;
                }
            }
            else
            {
                var path = PathOf(id);
                if (!File.Exists(path))
                {
                    _failed.Add(id);
                    Console.WriteLine($"audio: '{id}' was not found at '{path}'");
                    return null;
                }

                bytes = File.ReadAllBytes(path);
            }

            using var stream = new MemoryStream(bytes);
            var effect = SoundEffect.FromStream(stream);
            _effects[id] = effect;
            return effect;
        }
        catch (Exception ex) when (ex is IOException
            or UnauthorizedAccessException
            or InvalidOperationException
            or ArgumentException
            or FormatException
            or NotSupportedException
            or NoAudioHardwareException
            or InstancePlayLimitException)
        {
            _failed.Add(id);
            Console.WriteLine($"audio: '{id}' could not be decoded: {ex.Message}");
            return null;
        }
    }

    private string PathOf(string id)
    {
        var relative = id.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        return Path.Combine(_contentRoot, relative);
    }

    private static bool InRange(int voice, int count) => voice >= 0 && voice < count;

    private void WarnDevice(Exception ex)
    {
        if (!_deviceAvailable)
        {
            return;
        }

        _deviceAvailable = false;
        Console.WriteLine($"audio: device unavailable, continuing silently: {ex.Message}");
    }
}
