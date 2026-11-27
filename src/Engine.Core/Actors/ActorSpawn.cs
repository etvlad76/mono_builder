using Engine.Core.Maths;

namespace Engine.Core.Actors;

/// <summary>Everything needed to create an actor. What level JSON stores per actor.</summary>
public readonly record struct ActorSpawn(
    string TypeId,
    Vec2 Position,
    Facing Facing = Facing.Down,
    string State = "idle",
    string? SkinId = null,
    int Layer = 0,
    string Name = "",
    string DialogueId = "",
    TriggerZone? Trigger = null);
