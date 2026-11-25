namespace Engine.Core.Time;

/// <summary>Timing information for one simulation step. DeltaSeconds is always the fixed step size.</summary>
public readonly struct FrameTime
{
    public static readonly FrameTime Zero = new(0d, 0L, 0d, 0f);

    public FrameTime(double deltaSeconds, long tick, double totalSeconds, float alpha = 0f)
    {
        DeltaSeconds = deltaSeconds;
        Tick = tick;
        TotalSeconds = totalSeconds;
        Alpha = alpha;
    }

    /// <summary>Fixed step length in seconds (never the real frame time).</summary>
    public double DeltaSeconds { get; }

    public float Delta => (float)DeltaSeconds;

    /// <summary>Monotonic simulation step index, starting at 1 after the first step.</summary>
    public long Tick { get; }

    /// <summary>Simulated seconds elapsed since the clock was created or reset.</summary>
    public double TotalSeconds { get; }

    /// <summary>Interpolation factor at the time this step ran, in [0, 1).</summary>
    public float Alpha { get; }
}
