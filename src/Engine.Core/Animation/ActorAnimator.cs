using Engine.Core.Maths;
using Engine.Core.Skin;
using Engine.Core.Time;

namespace Engine.Core.Animation;

/// <summary>
/// Per-actor animation playback. Frames advance from simulation state only - movement distance or
/// simulation ticks - never from render frames, so a 165 Hz display and a 60 Hz display show the
/// same pose at the same simulated moment, and pausing the simulation freezes the pose.
/// <para>
/// One-shot clips stop on their last frame and report <see cref="IsComplete"/>; the owner decides
/// what plays next, so gameplay never counts frames by hand.
/// </para>
/// </summary>
public sealed class ActorAnimator
{
    private AnimationClip _clip = AnimationClips.Idle;
    private int _frame;
    private double _progress;
    private Vec2 _lastPosition;
    private long _lastTick;
    private bool _hasPosition;

    public ActorAnimator(Vec2 initialPosition)
    {
        _lastPosition = initialPosition;
        _hasPosition = true;
    }

    public SkinClip Clip => _clip.Clip;

    public int Frame => _frame;

    /// <summary>True once a non-looping clip has reached its last frame and is holding it.</summary>
    public bool IsComplete { get; private set; }

    /// <summary>Starts a clip from its first frame.</summary>
    public void Play(SkinClip clip)
    {
        _clip = AnimationClips.Get(clip);
        _frame = 0;
        _progress = 0d;
        IsComplete = false;
    }

    /// <summary>
    /// Advances playback by one simulation step. Call exactly once per fixed step, after the actor
    /// has moved, so distance-driven clips see this step's travel.
    /// </summary>
    public void Tick(in FrameTime time, Vec2 position)
    {
        var tickDelta = _lastTick == 0L ? 1L : time.Tick - _lastTick;
        if (tickDelta < 0L)
        {
            tickDelta = 0L;
        }
        else if (tickDelta > 8L)
        {
            tickDelta = 8L;
        }

        _lastTick = time.Tick;

        var distance = 0f;
        if (_hasPosition)
        {
            distance = (position - _lastPosition).Length;
        }

        _lastPosition = position;
        _hasPosition = true;

        if (IsComplete || _clip.UnitsPerFrame <= 0f)
        {
            return;
        }

        _progress += _clip.Driver == AnimationDriver.Ticks ? tickDelta : distance;

        while (_progress >= _clip.UnitsPerFrame)
        {
            _progress -= _clip.UnitsPerFrame;
            _frame++;

            if (_frame < _clip.FrameCount)
            {
                continue;
            }

            if (_clip.Loop)
            {
                _frame = 0;
                continue;
            }

            _frame = _clip.FrameCount - 1;
            IsComplete = true;
            break;
        }
    }

    /// <summary>Forgets the previous position so a teleport is not counted as movement.</summary>
    public void Reset(Vec2 position)
    {
        _lastPosition = position;
        _hasPosition = true;
        _lastTick = 0L;
    }
}
