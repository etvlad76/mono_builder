using Engine.Core.Animation;
using Engine.Core.Maths;

namespace Engine.Core.Actors;

/// <summary>
/// Anything addressable that lives in the world: player, enemy, NPC, crate, door, trigger.
/// <para>
/// Deliberately plain data. Behaviour lives in systems that read and mutate these fields,
/// so a new character type is a new <see cref="TypeId"/> and <see cref="SkinId"/>, not a new class
/// and never a new sprite sheet.
/// </para>
/// </summary>
public sealed class Actor
{
    private Vec2 _position;
    private Interpolated2 _renderPosition;

    internal Actor(ActorId id, ActorSpawn spawn)
    {
        Id = id;
        Name = spawn.Name ?? string.Empty;
        TypeId = spawn.TypeId;
        SkinId = spawn.SkinId ?? string.Empty;
        State = spawn.State;
        Facing = spawn.Facing;
        Layer = spawn.Layer;
        DialogueId = spawn.DialogueId ?? string.Empty;
        Trigger = spawn.Trigger;
        _position = spawn.Position;
        _renderPosition = new Interpolated2(spawn.Position);
        Animation = new ActorAnimator(spawn.Position);
    }

    public ActorId Id { get; }

    /// <summary>
    /// Authored handle such as "door_01", unique per level and saved in JSON. Gameplay addresses
    /// actors by this name; <see cref="Id"/> is the runtime handle and changes every session.
    /// </summary>
    public string Name { get; set; }

    /// <summary>Logical kind: "player", "slime", "chest". Gameplay identity.</summary>
    public string TypeId { get; }

    /// <summary>
    /// Path/key of the standard 2D template skin this actor is drawn with.
    /// Swapping appearance means pointing this at another PNG, nothing else.
    /// </summary>
    public string SkinId { get; set; }

    /// <summary>
    /// World position in pixels (Y down). Setting it advances the render interpolation pair,
    /// so write it once per fixed step and the renderer can lerp between steps.
    /// </summary>
    public Vec2 Position
    {
        get => _position;
        set
        {
            _position = value;
            _renderPosition.Set(value);
        }
    }

    /// <summary>
    /// Position at the previous step and this step, sampled with the clock's alpha when drawing.
    /// Backed by a field: a struct returned from a get-only property is a copy, so mutating it there would be lost.
    /// </summary>
    public Interpolated2 RenderPosition => _renderPosition;

    public Facing Facing { get; set; }

    /// <summary>Free-form state name for animation/logic: "idle", "walk", "hurt", "open".</summary>
    public string State { get; set; }

    /// <summary>
    /// Playback state for this actor's skin. Frames advance from simulation ticks and distance
    /// travelled, so the pose matches gameplay rather than render rate.
    /// </summary>
    public ActorAnimator Animation { get; }

    /// <summary>
    /// Authored dialogue file id (without the <c>.json</c>), assigned in the F1 editor.
    /// Interacting with this actor opens that conversation; empty means it says nothing.
    /// </summary>
    public string DialogueId { get; set; }

    /// <summary>
    /// Authored cutscene zone for this actor, or null when it is not a trigger. Walking the player
    /// into the zone starts <see cref="TriggerZone.CutsceneId"/>; the zone is drawn as an outline in
    /// the editor so an invisible trigger is still visible while authoring it.
    /// </summary>
    public TriggerZone? Trigger { get; set; }

    /// <summary>Draw/sort layer. Higher draws later.</summary>
    public int Layer { get; set; }

    /// <summary>Inactive actors stay in the registry but are skipped by queries and drawing.</summary>
    public bool Active { get; set; } = true;

    /// <summary>Moves without interpolation (spawn, respawn, teleport).</summary>
    public void Teleport(Vec2 position)
    {
        _position = position;
        _renderPosition.Snap(position);
        Animation.Reset(position);
    }

    public override string ToString() => $"{Id} {TypeId} '{State}' at {Position} facing {Facing}";
}
