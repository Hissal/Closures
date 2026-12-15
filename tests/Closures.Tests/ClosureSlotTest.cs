using System.Runtime.CompilerServices;
using Closures;

namespace ClosureTests;

[TestFixture]
[TestOf(typeof(ClosureActionSlot<>))]
public class ClosureSlotTest {
    sealed class Counter {
        public int Value;
    }

    // Each slot type: the closure runs with the first context, then with a new one.

    [Test]
    public void ActionSlot_InvokesClosure_WithCurrentContext() {
        Counter first = new(), second = new();
        var slot = new ClosureActionSlot<Counter>(Closure.Action(first, static (Counter c) => { c.Value++; }));

        slot.Action();
        slot.Context = second;
        slot.Action();
        slot.Action();

        Assert.That((first.Value, second.Value), Is.EqualTo((1, 2)));
    }

    [Test]
    public void ActionSlotWithArg_InvokesClosure_WithCurrentContext() {
        Counter first = new(), second = new();
        var slot = new ClosureActionSlot<Counter, int>(Closure.Action(first, static (Counter c, int arg) => { c.Value += arg; }));

        slot.Action(3);
        slot.Context = second;
        slot.Action(4);

        Assert.That((first.Value, second.Value), Is.EqualTo((3, 4)));
    }

    [Test]
    public void FuncSlot_InvokesClosure_WithCurrentContext() {
        var slot = new ClosureFuncSlot<int, int>(Closure.Func(10, static (int c) => c * 2));

        int before = slot.Func();
        slot.Context = 50;

        Assert.That((before, slot.Func()), Is.EqualTo((20, 100)));
    }

    [Test]
    public void FuncSlotWithArg_InvokesClosure_WithCurrentContext() {
        var slot = new ClosureFuncSlot<int, int, int>(Closure.Func(10, static (int c, int arg) => c + arg));

        int before = slot.Func(1);
        slot.Context = 50;

        Assert.That((before, slot.Func(2)), Is.EqualTo((11, 52)));
    }

    // Events.

    sealed class Publisher {
        public event Action<int>? Changed;
        public bool HasSubscribers => Changed is not null;
        public void Raise(int value) => Changed?.Invoke(value);
    }

    [Test]
    public void EventHandler_CanBeRemoved_AfterContextChanged() {
        var publisher = new Publisher();
        var counter = new Counter();
        var slot = new ClosureActionSlot<(Counter counter, int factor), int>(
            Closure.Action((counter, 1), static ((Counter counter, int factor) c, int arg) => { c.counter.Value += c.factor * arg; }));

        publisher.Changed += slot.Action;
        publisher.Raise(5);
        slot.Context = (counter, 10);
        publisher.Raise(5);
        publisher.Changed -= slot.Action;

        Assert.That(publisher.HasSubscribers, Is.False);
        Assert.That(counter.Value, Is.EqualTo(55));
    }

    // Allocation and garbage collection.

    [Test]
    public void ChangingContextAndCalling_DoesNotAllocate() {
        var slot = new ClosureFuncSlot<int, int, int>(Closure.Func(0, static (int c, int arg) => c + arg));
        long sum = 0;
        slot.Func(0); // Warm up.

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) {
            slot.Context = i;
            sum += slot.Func(1);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(sum, Is.EqualTo(500_500));
        Assert.That(allocated, Is.Zero);
    }

    static void CompactHeap() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);

    [Test]
    public void CompactingGC_InsideCallback_KeepsContext() {
        var slot = new ClosureFuncSlot<(Counter counter, int n), int>(Closure.Func(
            (new Counter { Value = 6 }, 7),
            static ((Counter counter, int n) c) => { CompactHeap(); return c.counter.Value + c.n; }));

        Assert.That(slot.Func(), Is.EqualTo(13));
        Assert.That(slot.Func(), Is.EqualTo(13));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static (ClosureActionSlot<Counter?> slot, WeakReference first) CreateThenReplaceContext() {
        var first = new Counter();
        var slot = new ClosureActionSlot<Counter?>(Closure.Action<Counter?>(first, static c => { if (c is not null) c.Value++; }));
        slot.Action();
        slot.Context = null;
        return (slot, new WeakReference(first));
    }

    [Test]
    public void ReplacedContext_IsNotKeptAlive() {
        var (slot, first) = CreateThenReplaceContext();
        CompactHeap();

        Assert.That(first.IsAlive, Is.False);
        GC.KeepAlive(slot);
    }

    // Failure.

    [Test]
    public void ThrowingClosure_PropagatesException_AndSlotStaysUsable() {
        var slot = new ClosureFuncSlot<bool, int>(Closure.Func(true, static (bool fail) =>
            fail ? throw new InvalidOperationException("from closure") : 1));

        Assert.That(() => slot.Func(), Throws.InvalidOperationException.With.Message.EqualTo("from closure"));
        slot.Context = false;
        Assert.That(slot.Func(), Is.EqualTo(1));
    }

    [Test]
    public void ClosureWithoutDelegate_Throws() =>
        Assert.That(
            () => new ClosureActionSlot<int>(default),
            Throws.ArgumentException.With.Property("ParamName").EqualTo("closure"));
}