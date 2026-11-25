namespace Engine.Core.Assets;

/// <summary>
/// An <see cref="AssetCache{TKey,TValue}"/> whose values own native resources:
/// evicted values are disposed, and disposing the cache disposes everything still cached.
/// </summary>
public class DisposableAssetCache<TKey, TValue> : AssetCache<TKey, TValue>, IDisposable
    where TKey : notnull
    where TValue : IDisposable
{
    public DisposableAssetCache(Func<TKey, TValue> loader)
        : base(loader)
    {
    }

    public void Dispose() => Clear();

    protected override void OnEvict(TKey key, TValue value) => value.Dispose();
}
