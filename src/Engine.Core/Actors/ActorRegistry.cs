using Engine.Core.Maths;

namespace Engine.Core.Actors;

/// <summary>
/// Addressable store of every actor in the world, keyed by <see cref="ActorId"/>.
/// <para>
/// Ids are assigned by the registry, are unique for the lifetime of the registry, and are
/// never reused after despawn, so a stale id can never resolve to a different actor.
/// Lookup is O(1); type/area queries scan linearly, which is fine for the thousands of
/// actors a 2D level holds.
/// </para>
/// </summary>
public sealed class ActorRegistry : IEnumerable<Actor>
{
    private readonly Dictionary<int, Actor> _byId = new();
    private int _nextId = 1;

    public int Count => _byId.Count;

    /// <summary>Actors currently spawned, active or not.</summary>
    public IReadOnlyCollection<Actor> All => _byId.Values;

    /// <summary>Actors that are active, i.e. that queries and drawing include.</summary>
    public IEnumerable<Actor> Active => _byId.Values.Where(actor => actor.Active);

    /// <summary>Next id that will be handed out.</summary>
    public int NextId => _nextId;

    public Actor Spawn(in ActorSpawn spawn)
    {
        if (string.IsNullOrWhiteSpace(spawn.TypeId))
        {
            throw new ArgumentException("Actors need a TypeId.", nameof(spawn));
        }

        var actor = new Actor(new ActorId(_nextId++), spawn);
        _byId.Add(actor.Id.Value, actor);
        return actor;
    }

    public Actor Spawn(string typeId, Vec2 position, Facing facing = Facing.Down, string state = "idle", string? skinId = null, int layer = 0) =>
        Spawn(new ActorSpawn(typeId, position, facing, state, skinId, layer));

    public bool Despawn(ActorId id) => _byId.Remove(id.Value);

    public bool TryGet(ActorId id, out Actor actor) => _byId.TryGetValue(id.Value, out actor!);

    /// <summary>Lookup returning null for a stale or unknown id.</summary>
    public Actor? Find(ActorId id) => _byId.TryGetValue(id.Value, out var actor) ? actor : null;

    /// <summary>Lookup that throws for a stale or unknown id.</summary>
    public Actor this[ActorId id] =>
        _byId.TryGetValue(id.Value, out var actor)
            ? actor
            : throw new KeyNotFoundException($"{id} is not present in the registry.");

    public IEnumerable<Actor> ByType(string typeId) =>
        _byId.Values.Where(actor => actor.Active && string.Equals(actor.TypeId, typeId, StringComparison.Ordinal));

    /// <summary>Active actors whose position lies inside the rectangle.</summary>
    public IEnumerable<Actor> InRect(Rect area) =>
        _byId.Values.Where(actor => actor.Active && area.Contains(actor.Position));

    /// <summary>Active actors within a radius of a point, compared on squared distance.</summary>
    public IEnumerable<Actor> InRadius(Vec2 center, float radius)
    {
        var squared = radius * radius;
        return _byId.Values.Where(actor => actor.Active && (actor.Position - center).LengthSquared <= squared);
    }

    /// <summary>Removes every actor and restarts id assignment.</summary>
    public void Clear()
    {
        _byId.Clear();
        _nextId = 1;
    }

    public IEnumerator<Actor> GetEnumerator() => _byId.Values.GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
