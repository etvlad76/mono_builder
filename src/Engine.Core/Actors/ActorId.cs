namespace Engine.Core.Actors;

/// <summary>
/// Stable, never-reused identifier for an actor in a registry. <see cref="None"/> (0) means "no actor".
/// </summary>
public readonly record struct ActorId(int Value)
{
    public static readonly ActorId None = new(0);

    public bool IsNone => Value == 0;

    public override string ToString() => IsNone ? "actor:none" : $"actor:{Value}";
}
