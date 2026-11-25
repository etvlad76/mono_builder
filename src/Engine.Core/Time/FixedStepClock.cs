namespace Engine.Core.Time;

/// <summary>
/// Drives simulation at a fixed step regardless of render rate.
/// <para>
/// Feed it the real elapsed frame time; it runs zero or more fixed steps and exposes
/// <see cref="Alpha"/> for the renderer to interpolate between the last two steps.
/// </para>
/// </summary>
public sealed class FixedStepClock
{
    public const double DefaultStepSeconds = 1d / 60d;
    public const int DefaultMaxStepsPerFrame = 5;
    public const double DefaultMaxFrameSeconds = 0.25d;

    private readonly int _maxStepsPerFrame;
    private readonly double _maxFrameSeconds;
    private double _accumulator;
    private long _tick;

    /// <param name="stepSeconds">Simulation step length; 1/60 s by default.</param>
    /// <param name="maxStepsPerFrame">Catch-up limit. Extra whole steps are dropped instead of spiralling.</param>
    /// <param name="maxFrameSeconds">A frame longer than this is treated as this long (stall protection).</param>
    public FixedStepClock(
        double stepSeconds = DefaultStepSeconds,
        int maxStepsPerFrame = DefaultMaxStepsPerFrame,
        double maxFrameSeconds = DefaultMaxFrameSeconds)
    {
        if (!(stepSeconds > 0d))
        {
            throw new ArgumentOutOfRangeException(nameof(stepSeconds), stepSeconds, "Step length must be positive.");
        }

        if (maxStepsPerFrame < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxStepsPerFrame), maxStepsPerFrame, "At least one step per frame is required.");
        }

        if (!(maxFrameSeconds >= stepSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(maxFrameSeconds), maxFrameSeconds, "Frame clamp must allow at least one step.");
        }

        StepSeconds = stepSeconds;
        _maxStepsPerFrame = maxStepsPerFrame;
        _maxFrameSeconds = maxFrameSeconds;
    }

    public double StepSeconds { get; }

    /// <summary>Steps run so far.</summary>
    public long Tick => _tick;

    /// <summary>Fraction of the next step already elapsed, in [0, 1). Render interpolation factor.</summary>
    public double Alpha { get; private set; }

    /// <summary>Time carried into the next call, always less than one step.</summary>
    public double Accumulator => _accumulator;

    public double TotalSimulatedSeconds => _tick * StepSeconds;

    public int MaxStepsPerFrame => _maxStepsPerFrame;

    /// <summary>
    /// Advances the clock by the real time that elapsed and invokes <paramref name="fixedUpdate"/>
    /// once per simulation step. Returns the number of steps run this frame.
    /// </summary>
    public int Advance(double realElapsedSeconds, Action<FrameTime> fixedUpdate)
    {
        ArgumentNullException.ThrowIfNull(fixedUpdate);

        if (double.IsNaN(realElapsedSeconds) || double.IsInfinity(realElapsedSeconds) || realElapsedSeconds < 0d)
        {
            realElapsedSeconds = 0d;
        }

        if (realElapsedSeconds > _maxFrameSeconds)
        {
            realElapsedSeconds = _maxFrameSeconds;
        }

        _accumulator += realElapsedSeconds;

        var steps = 0;
        while (_accumulator >= StepSeconds && steps < _maxStepsPerFrame)
        {
            _tick++;
            _accumulator -= StepSeconds;
            steps++;
            fixedUpdate(new FrameTime(StepSeconds, _tick, _tick * StepSeconds, 0f));
        }

        // Hit the catch-up limit: keep the sub-step phase, drop the whole steps we could not run.
        if (_accumulator >= StepSeconds)
        {
            _accumulator %= StepSeconds;
        }

        Alpha = _accumulator / StepSeconds;
        return steps;
    }

    public void Reset()
    {
        _accumulator = 0d;
        _tick = 0L;
        Alpha = 0d;
    }
}
