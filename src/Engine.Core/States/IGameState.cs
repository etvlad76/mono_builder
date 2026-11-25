using Engine.Core.Time;

namespace Engine.Core.States;

/// <summary>
/// A layer of game state (gameplay, pause menu, dialogue box, editor).
/// <para>
/// Each layer declares how far down the stack it blocks. The three flags are read as
/// "this layer blocks the layers beneath it":
/// </para>
/// <list type="bullet">
/// <item><see cref="BlocksUpdateBelow"/>: lower layers do not simulate.</item>
/// <item><see cref="BlocksInputBelow"/>: lower layers do not receive input.</item>
/// <item><see cref="BlocksDrawBelow"/>: lower layers are not drawn (not dimmed, skipped).</item>
/// </list>
/// A pause menu blocks all three; a dialogue box blocks input only, so gameplay keeps running underneath.
/// </summary>
public interface IGameState
{
    bool BlocksUpdateBelow { get; }

    bool BlocksInputBelow { get; }

    bool BlocksDrawBelow { get; }

    void Enter(in FrameTime time);

    void Exit();

    void Update(in FrameTime time);
}

/// <summary>Convenience base class: updates only, blocks nothing.</summary>
public abstract class GameState : IGameState
{
    public virtual bool BlocksUpdateBelow => false;

    public virtual bool BlocksInputBelow => false;

    public virtual bool BlocksDrawBelow => false;

    public virtual void Enter(in FrameTime time)
    {
    }

    public virtual void Exit()
    {
    }

    public virtual void Update(in FrameTime time)
    {
    }
}
