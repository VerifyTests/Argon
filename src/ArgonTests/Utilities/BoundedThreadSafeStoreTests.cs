public class BoundedThreadSafeStoreTests : TestFixtureBase
{
    [Fact]
    public void ValuesAreKept()
    {
        var created = new List<string>();
        var store = new BoundedThreadSafeStore<string, object>(
            key =>
            {
                created.Add(key);
                return new();
            },
            3);

        var a = store.Get("a");
        var b = store.Get("b");
        var c = store.Get("c");

        Assert.Same(a, store.Get("a"));
        Assert.Same(b, store.Get("b"));
        Assert.Same(c, store.Get("c"));
        Assert.Equal(["a", "b", "c"], created);
        Assert.Equal(3, store.Count);
    }

    [Fact]
    public void ClearedWhenFull()
    {
        var store = new BoundedThreadSafeStore<string, object>(_ => new(), 3);

        var a = store.Get("a");
        store.Get("b");
        store.Get("c");

        var d = store.Get("d");
        Assert.Equal(1, store.Count);
        Assert.Same(d, store.Get("d"));

        var newA = store.Get("a");
        Assert.NotSame(a, newA);
        Assert.Same(newA, store.Get("a"));
        Assert.Equal(2, store.Count);
    }

    [Fact]
    public void ClearedFromManyThreads()
    {
        const int limit = 100;
        const int threads = 8;
        var store = new BoundedThreadSafeStore<int, string>(_ => _.ToString(), limit);

        Parallel.For(
            0,
            2_000,
            new()
            {
                MaxDegreeOfParallelism = threads
            },
            index =>
            {
                Assert.Equal(index.ToString(), store.Get(index));
                Assert.Equal("-1", store.Get(-1));

                // each thread can add one after the others have made it full
                Assert.InRange(store.Count, 0, limit + threads);
            });
    }
}
