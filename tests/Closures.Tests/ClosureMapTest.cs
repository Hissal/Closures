using System.Runtime.CompilerServices;
using Closures;

namespace ClosureTests;

[TestFixture]
[TestOf(typeof(ClosureActionMap<,>))]
public class ClosureMapTest {
    /// <summary>A key whose instances are equal when their names are, unlike their references.</summary>
    public sealed record Key(string Name);

    static readonly Key KeyA = new("a"), KeyB = new("b");

    // Each map type: the callback gets the context, the key and the argument of its own delegate.

    [Test]
    public void ActionMap_InvokesCallback_WithContextAndKey() {
        var log = new List<string>();
        var map = new ClosureActionMap<List<string>, Key>(log, static (log, key) => log.Add(key.Name));

        map[KeyA]();
        map[KeyB]();
        map[KeyA]();

        Assert.That(log, Is.EqualTo(new[] { "a", "b", "a" }));
    }

    [Test]
    public void ActionMapWithArg_InvokesCallback_WithContextKeyAndArg() {
        var log = new List<string>();
        var map = new ClosureActionMap<List<string>, Key, int>(log, static (log, key, arg) => log.Add(key.Name + arg));

        map[KeyA](1);
        map[KeyB](2);
        map[KeyA](3);

        Assert.That(log, Is.EqualTo(new[] { "a1", "b2", "a3" }));
    }

    [Test]
    public void FuncMap_ReturnsResult_FromContextAndKey() {
        var map = new ClosureFuncMap<string, Key, string>("context ", static (context, key) => context + key.Name);

        Assert.That((map[KeyA](), map[KeyB]()), Is.EqualTo(("context a", "context b")));
    }

    [Test]
    public void FuncMapWithArg_ReturnsResult_FromContextKeyAndArg() {
        var map = new ClosureFuncMap<string, Key, int, string>("context ", static (context, key, arg) => context + key.Name + arg);

        Assert.That((map[KeyA](1), map[KeyB](2)), Is.EqualTo(("context a1", "context b2")));
    }

    // Each map type: the delegate that -= looks up is the one that += added.

    sealed class Publisher {
        public event Action? Raised;
        public event Action<int>? RaisedWithArg;
        public event Func<int>? Asked;
        public event Func<int, int>? AskedWithArg;

        public bool HasSubscribers => Raised is not null || RaisedWithArg is not null || Asked is not null || AskedWithArg is not null;
        public void Raise() => Raised?.Invoke();
        public void RaiseWithArg(int arg) => RaisedWithArg?.Invoke(arg);
        public int? Ask() => Asked?.Invoke();
        public int? AskWithArg(int arg) => AskedWithArg?.Invoke(arg);

        /// <summary>Adds the handler to the event of its type.</summary>
        public void Add(Delegate handler) {
            switch (handler) {
                case Action action: Raised += action; break;
                case Action<int> action: RaisedWithArg += action; break;
                case Func<int> func: Asked += func; break;
                case Func<int, int> func: AskedWithArg += func; break;
                default: throw new ArgumentException("No event has this type.", nameof(handler));
            }
        }

        /// <summary>Removes the handler from the event of its type.</summary>
        public void Remove(Delegate handler) {
            switch (handler) {
                case Action action: Raised -= action; break;
                case Action<int> action: RaisedWithArg -= action; break;
                case Func<int> func: Asked -= func; break;
                case Func<int, int> func: AskedWithArg -= func; break;
                default: throw new ArgumentException("No event has this type.", nameof(handler));
            }
        }
    }

    [Test]
    public void ActionMap_EventHandler_CanBeRemoved() {
        var publisher = new Publisher();
        var log = new List<string>();
        var map = new ClosureActionMap<List<string>, Key>(log, static (log, key) => log.Add(key.Name));

        publisher.Raised += map[KeyA];
        publisher.Raise();
        publisher.Raised -= map[KeyA];
        publisher.Raise();

        Assert.That(publisher.HasSubscribers, Is.False);
        Assert.That(log, Is.EqualTo(new[] { "a" }));
    }

    [Test]
    public void ActionMapWithArg_EventHandler_CanBeRemoved() {
        var publisher = new Publisher();
        var log = new List<string>();
        var map = new ClosureActionMap<List<string>, Key, int>(log, static (log, key, arg) => log.Add(key.Name + arg));

        publisher.RaisedWithArg += map[KeyA];
        publisher.RaiseWithArg(1);
        publisher.RaisedWithArg -= map[KeyA];
        publisher.RaiseWithArg(2);

        Assert.That(publisher.HasSubscribers, Is.False);
        Assert.That(log, Is.EqualTo(new[] { "a1" }));
    }

    [Test]
    public void FuncMap_EventHandler_CanBeRemoved() {
        var publisher = new Publisher();
        var map = new ClosureFuncMap<int, Key, int>(10, static (context, key) => context + key.Name.Length);

        publisher.Asked += map[KeyA];
        int? subscribed = publisher.Ask();
        publisher.Asked -= map[KeyA];

        Assert.That((subscribed, publisher.Ask()), Is.EqualTo(((int?)11, (int?)null)));
    }

    [Test]
    public void FuncMapWithArg_EventHandler_CanBeRemoved() {
        var publisher = new Publisher();
        var map = new ClosureFuncMap<int, Key, int, int>(10, static (context, key, arg) => context + key.Name.Length + arg);

        publisher.AskedWithArg += map[KeyA];
        int? subscribed = publisher.AskWithArg(100);
        publisher.AskedWithArg -= map[KeyA];

        Assert.That((subscribed, publisher.AskWithArg(100)), Is.EqualTo(((int?)111, (int?)null)));
    }

    // Rules every map type follows. Each case creates a map for a context and returns its indexer.

    static IEnumerable<TestCaseData> MapTypes() {
        yield return Case("ActionMap", static context => {
            var map = new ClosureActionMap<object?, Key>(context, static (_, _) => { });
            return key => map[key];
        });
        yield return Case("ActionMapWithArg", static context => {
            var map = new ClosureActionMap<object?, Key, int>(context, static (_, _, _) => { });
            return key => map[key];
        });
        yield return Case("FuncMap", static context => {
            var map = new ClosureFuncMap<object?, Key, int>(context, static (_, _) => 0);
            return key => map[key];
        });
        yield return Case("FuncMapWithArg", static context => {
            var map = new ClosureFuncMap<object?, Key, int, int>(context, static (_, _, _) => 0);
            return key => map[key];
        });

        static TestCaseData Case(string name, Func<object?, Func<Key, Delegate>> createMap) =>
            new TestCaseData(createMap).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(MapTypes))]
    public void SameKey_ReturnsSameDelegate(Func<object?, Func<Key, Delegate>> createMap) {
        var map = createMap(null);
        var first = map(KeyA);
        map(KeyB);

        Assert.That(map(KeyA), Is.SameAs(first));
        Assert.That(map(KeyA), Is.SameAs(first));
        GC.KeepAlive(first); // The map alone does not hold it.
    }

    [TestCaseSource(nameof(MapTypes))]
    public void EqualButDistinctKeys_GetDifferentDelegates(Func<object?, Func<Key, Delegate>> createMap) {
        var map = createMap(null);
        Key key = new("same"), equalKey = new("same");
        Assume.That(key, Is.EqualTo(equalKey));

        Assert.That(ReferenceEquals(map(key), map(equalKey)), Is.False);
    }

    [TestCaseSource(nameof(MapTypes))]
    public void TwoMaps_SharingAKey_GiveDifferentDelegates(Func<object?, Func<Key, Delegate>> createMap) {
        Func<Key, Delegate> first = createMap(null), second = createMap(null);

        Assert.That(ReferenceEquals(first(KeyA), second(KeyA)), Is.False);
    }

    [TestCaseSource(nameof(MapTypes))]
    public void NullKey_Throws(Func<object?, Func<Key, Delegate>> createMap) {
        var map = createMap(null);

        Assert.That(() => map(null!), Throws.ArgumentNullException.With.Property("ParamName").EqualTo("key"));
    }

    [TestCaseSource(nameof(MapTypes))]
    public void ConcurrentFirstLookups_ReturnSameDelegate(Func<object?, Func<Key, Delegate>> createMap) {
        const int threads = 4, rounds = 5_000;
        var map = createMap(null);
        var keys = Enumerable.Range(0, rounds).Select(static i => new Key(i.ToString())).ToArray();
        var found = new Delegate[threads][];
        using var barrier = new Barrier(threads);

        var workers = Enumerable.Range(0, threads).Select(t => Task.Factory.StartNew(() => {
            var mine = new Delegate[rounds];
            for (int i = 0; i < rounds; i++) {
                barrier.SignalAndWait(); // All threads ask for a new key at the same time.
                mine[i] = map(keys[i]);
            }
            found[t] = mine;
        }, TaskCreationOptions.LongRunning)).ToArray();
        Task.WaitAll(workers);

        int mismatches = Enumerable.Range(0, rounds).Count(i => found.Any(mine => !ReferenceEquals(mine[i], found[0][i])));
        Assert.That(mismatches, Is.Zero);
    }

    // Allocation and garbage collection.

    [TestCaseSource(nameof(MapTypes))]
    public void LookingUpKnownKeys_DoesNotAllocate(Func<object?, Func<Key, Delegate>> createMap) {
        var map = createMap(null);
        var keys = Enumerable.Range(0, 100).Select(static i => new Key(i.ToString())).ToArray();
        var held = keys.Select(map).ToArray(); // A collection drops delegates that nothing holds.

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int round = 0; round < 10; round++)
            foreach (var key in keys) map(key);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
        GC.KeepAlive(held);
    }

    /// <summary>Several rounds, because a dropped map frees its table in a finalizer.</summary>
    static void CollectGarbage() {
        for (int i = 0; i < 3; i++) {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
        }
    }

    [TestCaseSource(nameof(MapTypes))]
    public void HandlerAddedBeforeCollection_CanBeRemovedAfterIt(Func<object?, Func<Key, Delegate>> createMap) {
        var map = createMap(null);
        var publisher = new Publisher();

        publisher.Add(map(KeyA));
        CollectGarbage();
        publisher.Remove(map(KeyA));

        Assert.That(publisher.HasSubscribers, Is.False);
    }

    /// <summary>Keeps a map in a field, with itself as the context.</summary>
    sealed class Owner {
        readonly Func<Key, Delegate> map;

        public Owner(Func<object?, Func<Key, Delegate>> createMap) => map = createMap(this);
        public void Subscribe(Publisher publisher, Key key) => publisher.Add(map(key));
        public void Unsubscribe(Publisher publisher, Key key) => publisher.Remove(map(key));
    }

    /// <summary>Not inlined, so that no local of the test keeps an owner alive.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference[] UseAndDropOwners(Func<object?, Func<Key, Delegate>> createMap, Publisher publisher, Key key) =>
        Enumerable.Range(0, 100).Select(_ => {
            var owner = new Owner(createMap);
            owner.Subscribe(publisher, key);
            owner.Unsubscribe(publisher, key);
            return new WeakReference(owner);
        }).ToArray();

    [TestCaseSource(nameof(MapTypes))]
    public void DroppedOwners_AreCollected_WhileSharedKeyIsAlive(Func<object?, Func<Key, Delegate>> createMap) {
        var publisher = new Publisher();
        var key = new Key("shared");
        var owners = UseAndDropOwners(createMap, publisher, key);

        CollectGarbage();

        Assert.That(owners.Count(static owner => owner.IsAlive), Is.Zero);
        GC.KeepAlive(key);
        GC.KeepAlive(publisher);
    }

    /// <summary>Not inlined, so that no local of the test keeps the key alive.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static (WeakReference key, WeakReference handler) LookUpNewKey(Func<Key, Delegate> map) {
        var key = new Key("dropped");
        return (new WeakReference(key), new WeakReference(map(key)));
    }

    [TestCaseSource(nameof(MapTypes))]
    public void DroppedKey_IsCollected_WhileMapIsAlive(Func<object?, Func<Key, Delegate>> createMap) {
        var map = createMap(null);
        var (key, handler) = LookUpNewKey(map);

        CollectGarbage();

        Assert.That((key.IsAlive, handler.IsAlive), Is.EqualTo((false, false)));
        GC.KeepAlive(map);
    }

    /// <summary>Not inlined, so that only the returned delegate can keep the map and the key alive.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static Func<string> LookUpInDroppedMap() =>
        new ClosureFuncMap<string, Key, string>("context ", static (context, key) => context + key.Name)[new Key("kept")];

    [Test]
    public void Delegate_StaysValid_AfterMapAndKeyAreDropped() {
        var handler = LookUpInDroppedMap();

        CollectGarbage();

        Assert.That(handler(), Is.EqualTo("context kept"));
    }

    // Late calls.

    [Test]
    public void HandlerRemovedDuringRaise_StillRuns_WithItsOwnKey() {
        var publisher = new Publisher();
        var log = new List<string>();
        var map = new ClosureActionMap<List<string>, Key>(log, static (log, key) => log.Add(key.Name));
        publisher.Raised += () => {
            publisher.Raised -= map[KeyA];
            publisher.Raised += map[KeyB]; // Must not take over the delegate the raise still calls.
        };
        publisher.Raised += map[KeyA];

        publisher.Raise();

        Assert.That(log, Is.EqualTo(new[] { "a" }));
    }

    // Null values and failure.

    [Test]
    public void ActionMap_NullContext_IsPassedOn() {
        var received = new List<object?>();
        var map = new ClosureActionMap<string?, List<object?>>(null, static (context, key) => key.Add(context));

        map[received]();

        Assert.That(received, Is.EqualTo(new object?[] { null }));
    }

    [Test]
    public void ActionMapWithArg_NullArgument_IsPassedOn() {
        var received = new List<string?>();
        var map = new ClosureActionMap<List<string?>, Key, string?>(received, static (received, _, arg) => received.Add(arg));

        map[KeyA](null);

        Assert.That(received, Is.EqualTo(new string?[] { null }));
    }

    [Test]
    public void FuncMapWithArg_NullArgument_IsPassedOn() {
        var map = new ClosureFuncMap<int, Key, string?, bool>(0, static (_, _, arg) => arg is null);

        Assert.That(map[KeyA](null), Is.True);
    }

    static IEnumerable<TestCaseData> NullCallbacks() {
        yield return new TestCaseData((Action)(static () => _ = new ClosureActionMap<int, Key>(0, null!))).SetArgDisplayNames("ActionMap");
        yield return new TestCaseData((Action)(static () => _ = new ClosureActionMap<int, Key, int>(0, null!))).SetArgDisplayNames("ActionMapWithArg");
        yield return new TestCaseData((Action)(static () => _ = new ClosureFuncMap<int, Key, int>(0, null!))).SetArgDisplayNames("FuncMap");
        yield return new TestCaseData((Action)(static () => _ = new ClosureFuncMap<int, Key, int, int>(0, null!))).SetArgDisplayNames("FuncMapWithArg");
    }

    [TestCaseSource(nameof(NullCallbacks))]
    public void NullCallback_Throws(Action create) =>
        Assert.That(create, Throws.ArgumentNullException.With.Property("ParamName").EqualTo("callback"));

    [Test]
    public void ThrowingCallback_PropagatesException() {
        var map = new ClosureFuncMap<string, Key, int>("from callback", static (context, _) => throw new InvalidOperationException(context));

        Assert.That(() => map[KeyA](), Throws.InvalidOperationException.With.Message.EqualTo("from callback"));
    }
}