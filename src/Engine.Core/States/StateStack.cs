using Engine.Core.Time;

namespace Engine.Core.States;

/// <summary>
/// Deferred state stack.
/// <para>
/// Push/Pop/Replace/Clear never mutate the stack immediately; they are queued and applied
/// in FIFO order at the start of <see cref="Update"/>, so a state can safely push or pop
/// itself from inside its own update (or from a draw/input handler) without disturbing
/// the chain currently being iterated.
/// </para>
/// <para>
/// Not thread-safe; drive it from the single simulation thread.
/// </para>
/// </summary>
public sealed class StateStack
{
    private enum OpKind
    {
        Push,
        Pop,
        Replace,
        Clear,
    }

    private readonly record struct PendingOp(OpKind Kind, IGameState? State);

    private readonly List<IGameState> _states = new();
    private readonly Queue<PendingOp> _pending = new();
    private readonly List<IGameState> _updateChain = new();
    private readonly List<IGameState> _inputChain = new();
    private readonly List<IGameState> _drawChain = new();

    public int Count => _states.Count;

    /// <summary>Queued operations not applied yet.</summary>
    public int PendingCount => _pending.Count;

    public bool IsEmpty => _states.Count == 0;

    public IGameState? Top => _states.Count == 0 ? null : _states[^1];

    /// <summary>Bottom-to-top view of the applied states.</summary>
    public IReadOnlyList<IGameState> States => _states;

    /// <summary>Queues a state to be pushed on top at the next flush.</summary>
    public void Push(IGameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _pending.Enqueue(new PendingOp(OpKind.Push, state));
    }

    /// <summary>Queues removal of the top state at the next flush. A no-op if the stack is empty then.</summary>
    public void Pop() => _pending.Enqueue(new PendingOp(OpKind.Pop, null));

    /// <summary>Queues replacing the top state at the next flush (exit old, enter new).</summary>
    public void Replace(IGameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _pending.Enqueue(new PendingOp(OpKind.Replace, state));
    }

    /// <summary>Queues removal of every state at the next flush.</summary>
    public void Clear() => _pending.Enqueue(new PendingOp(OpKind.Clear, null));

    public int ApplyPending() => ApplyPending(FrameTime.Zero);

    /// <summary>Applies every queued operation now. Returns how many were applied.</summary>
    public int ApplyPending(in FrameTime time)
    {
        var applied = 0;
        while (_pending.Count > 0)
        {
            Apply(_pending.Dequeue(), time);
            applied++;
        }

        return applied;
    }

    /// <summary>
    /// Flushes pending operations, then updates from the top down, stopping after the first
    /// state that blocks updates. Returns the number of states updated.
    /// </summary>
    public int Update(in FrameTime time)
    {
        ApplyPending(time);
        var chain = BuildUpdateChain();
        for (var i = 0; i < chain.Count; i++)
        {
            chain[i].Update(time);
        }

        return chain.Count;
    }

    /// <summary>Top-down list of states that receive updates, stopping after the first blocker.</summary>
    public IReadOnlyList<IGameState> BuildUpdateChain()
    {
        _updateChain.Clear();
        for (var i = _states.Count - 1; i >= 0; i--)
        {
            var state = _states[i];
            _updateChain.Add(state);
            if (state.BlocksUpdateBelow)
            {
                break;
            }
        }

        return _updateChain;
    }

    /// <summary>Top-down list of states that receive input, stopping after the first blocker.</summary>
    public IReadOnlyList<IGameState> BuildInputChain()
    {
        _inputChain.Clear();
        for (var i = _states.Count - 1; i >= 0; i--)
        {
            var state = _states[i];
            _inputChain.Add(state);
            if (state.BlocksInputBelow)
            {
                break;
            }
        }

        return _inputChain;
    }

    /// <summary>
    /// Bottom-up draw order. Everything below the topmost state that sets
    /// <see cref="IGameState.BlocksDrawBelow"/> is omitted; that blocking state itself still draws.
    /// </summary>
    public IReadOnlyList<IGameState> BuildDrawChain()
    {
        _drawChain.Clear();

        var lowestDrawn = 0;
        for (var i = _states.Count - 1; i >= 0; i--)
        {
            if (_states[i].BlocksDrawBelow)
            {
                lowestDrawn = i;
                break;
            }
        }

        for (var i = lowestDrawn; i < _states.Count; i++)
        {
            _drawChain.Add(_states[i]);
        }

        return _drawChain;
    }

    private void Apply(PendingOp op, in FrameTime time)
    {
        switch (op.Kind)
        {
            case OpKind.Push:
                op.State!.Enter(time);
                _states.Add(op.State);
                break;

            case OpKind.Pop:
                if (_states.Count > 0)
                {
                    var top = _states[^1];
                    _states.RemoveAt(_states.Count - 1);
                    top.Exit();
                }

                break;

            case OpKind.Replace:
                if (_states.Count > 0)
                {
                    var previous = _states[^1];
                    _states.RemoveAt(_states.Count - 1);
                    previous.Exit();
                }

                if (op.State is not null)
                {
                    op.State.Enter(time);
                    _states.Add(op.State);
                }

                break;

            case OpKind.Clear:
                for (var i = _states.Count - 1; i >= 0; i--)
                {
                    _states[i].Exit();
                }

                _states.Clear();
                break;
        }
    }
}
