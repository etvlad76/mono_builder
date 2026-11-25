namespace Engine.Core.Assets;

/// <summary>
/// Load-once cache for assets addressed by key (a path, an id, a composite key).
/// <para>
/// The loader is supplied by the caller, so the core stays free of any graphics type;
/// the runtime supplies one that turns a path into a GPU texture. A loader that throws
/// does not poison the cache: nothing is stored and the next call retries.
/// </para>
/// <para>Not thread-safe; single-threaded game loop only.</para>
/// </summary>
public class AssetCache<TKey, TValue>
    where TKey : notnull
{
    private readonly Func<TKey, TValue> _loader;
    private readonly Dictionary<TKey, TValue> _items = new();

    public AssetCache(Func<TKey, TValue> loader)
    {
        _loader = loader ?? throw new ArgumentNullException(nameof(loader));
    }

    public int Count => _items.Count;

    public IEnumerable<TKey> Keys => _items.Keys;

    /// <summary>Returns the cached value, loading it once on first request.</summary>
    public TValue Get(TKey key)
    {
        if (_items.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var loaded = _loader(key);
        _items[key] = loaded;
        return loaded;
    }

    /// <summary>Reads without loading.</summary>
    public bool TryGet(TKey key, out TValue value) => _items.TryGetValue(key, out value!);

    public bool Contains(TKey key) => _items.ContainsKey(key);

    /// <summary>Loads every key that is not cached yet.</summary>
    public void Preload(IEnumerable<TKey> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        foreach (var key in keys)
        {
            Get(key);
        }
    }

    /// <summary>Drops one entry and lets <see cref="OnEvict"/> release it. Returns false if it was not cached.</summary>
    public bool Unload(TKey key)
    {
        if (!_items.TryGetValue(key, out var value))
        {
            return false;
        }

        _items.Remove(key);
        OnEvict(key, value);
        return true;
    }

    /// <summary>Drops every entry, releasing each through <see cref="OnEvict"/>.</summary>
    public void Clear()
    {
        foreach (var pair in _items)
        {
            OnEvict(pair.Key, pair.Value);
        }

        _items.Clear();
    }

    /// <summary>Called when an entry leaves the cache. Override to dispose GPU handles, close files, etc.</summary>
    protected virtual void OnEvict(TKey key, TValue value)
    {
    }
}
