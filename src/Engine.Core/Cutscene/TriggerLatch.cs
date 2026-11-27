namespace Engine.Core.Cutscene;

/// <summary>
/// Edge detector for trigger zones: reports the step a zone becomes occupied, ignores the steps it
/// stays occupied, and re-arms when it is left.
/// <para>
/// This is the whole difference between "every time" meaning <em>per entry</em> and meaning
/// "on every frame the player stands still inside it". It is a plain class with no scene, level or
/// MonoGame dependency, so the rule is covered by the headless self test rather than only by
/// walking around in the game.
/// </para>
/// </summary>
public sealed class TriggerLatch
{
    private readonly bool[] _armed;

    public TriggerLatch(int count)
    {
        _armed = new bool[Math.Max(0, count)];
        Array.Fill(_armed, true);
    }

    /// <summary>How many zones this latch tracks.</summary>
    public int Count => _armed.Length;

    /// <summary>
    /// True only on the first call that reports <paramref name="inside"/> as true after either
    /// construction or a call that reported it false. Out-of-range indices are ignored.
    /// </summary>
    public bool Entered(int index, bool inside)
    {
        if (index < 0 || index >= _armed.Length)
        {
            return false;
        }

        if (!inside)
        {
            _armed[index] = true;
            return false;
        }

        if (!_armed[index])
        {
            return false;
        }

        _armed[index] = false;
        return true;
    }

    /// <summary>Forces one zone back to armed, for a caller that wants to retry without leaving.</summary>
    public void Rearm(int index)
    {
        if (index >= 0 && index < _armed.Length)
        {
            _armed[index] = true;
        }
    }
}
