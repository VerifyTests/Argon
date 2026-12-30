namespace Argon;

/// <summary>
/// A <see cref="ThreadSafeStore{TKey,TValue}" /> for keys that are user data, so there is no end to how many
/// there can be. It is cleared once it is full, and the values that are still in use are then created again.
/// </summary>
class BoundedThreadSafeStore<TKey, TValue>(Func<TKey, TValue> creator, int limit)
    where TKey : notnull
{
    readonly ConcurrentDictionary<TKey, TValue> concurrentStore = new();

    public int Count => concurrentStore.Count;

    public TValue Get(TKey key)
    {
        if (concurrentStore.TryGetValue(key, out var value))
        {
            return value;
        }

        // reading the count takes every lock in the dictionary, so it is only read when a value has to be created
        if (concurrentStore.Count >= limit)
        {
            concurrentStore.Clear();
        }

        return concurrentStore.GetOrAdd(key, creator);
    }
}
