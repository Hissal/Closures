using System.Runtime.CompilerServices;
using Closures;

namespace ClosureTests;

[TestFixture]
[NonParallelizable] // DetectLateCalls is process-wide.
[TestOf(typeof(ClosureExtensions))]
public class UseScopedTest {
    [TearDown]
    public void TurnOffDetection() => ClosureManager.DetectLateCalls = false;

    sealed class Counter {
        public int Value;
    }

    // Each closure type: context, argument, state and results arrive.

    [Test]
    public void ClosureAction_InvokesClosure_AndReturnsResultOfUse() {
        var counter = new Counter();
        var closure = Closure.Action((counter, step: 3), static ((Counter counter, int step) c) => c.counter.Value += c.step);

        closure.UseScoped(2, static (times, action) => { for (int i = 0; i < times; i++) action(); });
        int result = closure.UseScoped(7, static (state, action) => { action(); return state; });

        Assert.That(counter.Value, Is.EqualTo(9));
        Assert.That(result, Is.EqualTo(7));
    }

    [Test]
    public void ClosureActionWithArg_InvokesClosure_AndReturnsResultOfUse() {
        var counter = new Counter();
        var closure = Closure.Action(counter, static (Counter c, int arg) => c.Value += arg);
        int[] items = [1, 2, 3];

        closure.UseScoped(items, static (array, action) => Array.ForEach(array, action));
        int result = closure.UseScoped(items, static (array, action) => { action(10); return array.Length; });

        Assert.That(counter.Value, Is.EqualTo(16));
        Assert.That(result, Is.EqualTo(3));
    }

    [Test]
    public void ClosureFunc_InvokesClosure_AndReturnsResultOfUse() {
        var closure = Closure.Func(21, static (int c) => c * 2);
        var seen = new Counter();

        closure.UseScoped(seen, static (counter, func) => { counter.Value = func(); });
        int result = closure.UseScoped(1, static (state, func) => state + func());

        Assert.That(seen.Value, Is.EqualTo(42));
        Assert.That(result, Is.EqualTo(43));
    }

    [Test]
    public void ClosureFuncWithArg_InvokesClosure_AndReturnsResultOfUse() {
        var closure = Closure.Func(10, static (int c, int arg) => c + arg);
        var seen = new Counter();

        closure.UseScoped(seen, static (counter, func) => { counter.Value = func(5); });
        int result = closure.UseScoped(1, static (state, func) => func(state));

        Assert.That(seen.Value, Is.EqualTo(15));
        Assert.That(result, Is.EqualTo(11));
    }

    // Allocation: a new context on every call, as in real use.

    const int Calls = 1000;

    static void AssertNoAllocation(Func<int, long> call) {
        long expected = 0, actual = 0;
        for (int i = 0; i < Calls; i++) call(i); // Warm up.

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = Calls; i < 2 * Calls; i++) { // Contexts no warm-up call used.
            actual += call(i);
            expected += i;
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(actual, Is.EqualTo(expected), "The closures returned wrong results.");
        Assert.That(allocated, Is.Zero, $"{Calls} calls should not allocate.");
    }

    static readonly Counter s_seen = new();

    [Test]
    public void ClosureAction_DoesNotAllocate() => AssertNoAllocation(static i => {
        Closure.Action(i, static (int c) => { s_seen.Value = c; }).UseScoped(0, static (_, action) => action());
        return s_seen.Value;
    });

    [Test]
    public void ClosureActionWithArg_DoesNotAllocate() => AssertNoAllocation(static i => {
        Closure.Action((s_seen, i), static ((Counter seen, int i) c, int arg) => { c.seen.Value = c.i + arg; })
            .UseScoped(0, static (arg, action) => action(arg));
        return s_seen.Value;
    });

    [Test]
    public void ClosureFunc_DoesNotAllocate() => AssertNoAllocation(static i =>
        Closure.Func(i, static (int c) => c).UseScoped(0, static (_, func) => func()));

    [Test]
    public void ClosureFuncWithArg_DoesNotAllocate() => AssertNoAllocation(static i =>
        Closure.Func(i, static (int c, int arg) => c + arg).UseScoped(0, static (arg, func) => func(arg)));

    // Nested, throwing and concurrent use.

    /// <summary>Sums depth..1, with one scope of the same closure type open per level.</summary>
    static int SumNested(int depth) => depth == 0
        ? 0
        : Closure.Func(depth, static (int c) => c)
            .UseScoped(depth, static (d, func) => SumNested(d - 1) + func());

    [TestCase(2)]
    [TestCase(100)] // More than the pool keeps.
    public void NestedScopes_EachInvokeTheirOwnClosure(int depth) {
        int expected = depth * (depth + 1) / 2;

        Assert.That(SumNested(depth), Is.EqualTo(expected));
        Assert.That(SumNested(depth), Is.EqualTo(expected), "Wrong result with a filled pool.");
    }

    [Test]
    public void ThrowingClosure_PropagatesException_AndEndsScope() {
        Func<int>? escaped = null;
        var closure = Closure.Func(1, static int (int _) => throw new InvalidOperationException("from closure"));

        Assert.That(
            () => closure.UseScoped(0, (_, func) => { escaped = func; return func(); }),
            Throws.InvalidOperationException.With.Message.EqualTo("from closure"));
        Assert.That(() => escaped!(), Throws.TypeOf<ObjectDisposedException>());
    }

    [Test]
    public void ConcurrentScopes_EachInvokeTheirOwnClosure() {
        int wrong = 0;

        Parallel.For(0, 20_000, i => {
            int result = Closure.Func(i, static (int c) => c).UseScoped(0, static (_, func) => { Thread.SpinWait(20); return func(); });
            if (result != i) Interlocked.Increment(ref wrong);
        });

        Assert.That(wrong, Is.Zero);
    }

    [Test]
    public void DelegateInvokedFromOtherThreads_WithinScope_InvokesClosure() {
        int[] output = new int[1000];
        var closure = Closure.Action((output, offset: 5), static ((int[] output, int offset) c, int i) => c.output[i] = i + c.offset);

        closure.UseScoped(output.Length, static (count, body) => { Parallel.For(0, count, body); });

        Assert.That(output, Is.EqualTo(Enumerable.Range(5, 1000)));
    }

    // Garbage collection.

    static void CompactHeap() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);

    static void AssertSurvivesCompaction<TContext>(TContext context, Func<TContext, int> read, int expected) {
        int result = Closure.Func(context, read).UseScoped(0, static (_, func) => {
            int before = func();
            CompactHeap();
            return before == func() ? before : -1;
        });

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void CompactingGC_InsideScope_KeepsValueContext() =>
        AssertSurvivesCompaction(11, static c => c, 11);

    [Test]
    public void CompactingGC_InsideScope_KeepsReferenceContext() =>
        AssertSurvivesCompaction(new Counter { Value = 12 }, static c => c.Value, 12);

    [Test]
    public void CompactingGC_InsideScope_KeepsStructContextHoldingReferences() =>
        AssertSurvivesCompaction((new Counter { Value = 6 }, 7), static ((Counter counter, int n) c) => c.counter.Value + c.n, 13);

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference UseWithNewContext() {
        var context = new Counter();
        Closure.Action(context, static (Counter c) => { c.Value++; }).UseScoped(0, static (_, action) => action());
        return new WeakReference(context);
    }

    [Test]
    public void EndedScope_DoesNotKeepContextAlive() {
        var context = UseWithNewContext();
        CompactHeap();

        Assert.That(context.IsAlive, Is.False, "The pool should not hold the context after the scope.");
    }

    // Late calls.

    static Func<int> Escape(int context) =>
        Closure.Func(context, static (int c) => c).UseScoped(0, static (_, func) => func);

    [Test]
    public void LateCall_Throws() {
        var escaped = Escape(1);

        Assert.That(() => escaped(), Throws.TypeOf<ObjectDisposedException>());
    }

    [Test]
    public void DetectLateCalls_LateCallThrows_WhileSameClosureTypeIsInUse() {
        ClosureManager.DetectLateCalls = true;
        var escaped = Escape(1);

        // Without detection this scope reuses the escaped delegate, which would return 2.
        Closure.Func(2, static (int c) => c).UseScoped(escaped, static (late, _) =>
            Assert.That(() => late(), Throws.TypeOf<ObjectDisposedException>()));
    }

    [Test]
    public void DetectLateCalls_TurnedOn_DoesNotReuseDelegatePooledBefore() {
        var escaped = Escape(1);
        ClosureManager.DetectLateCalls = true;

        Closure.Func(2, static (int c) => c).UseScoped(escaped, static (late, _) =>
            Assert.That(() => late(), Throws.TypeOf<ObjectDisposedException>()));
    }

    [Test]
    public void ClosureWithoutDelegate_Throws() =>
        Assert.That(
            () => default(ClosureAction<int>).UseScoped(0, static (_, action) => action()),
            Throws.ArgumentException.With.Property("ParamName").EqualTo("closure"));
}