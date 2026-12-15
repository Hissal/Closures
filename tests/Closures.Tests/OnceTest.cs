using System.Runtime.CompilerServices;
using Closures;

namespace ClosureTests;

[TestFixture]
[NonParallelizable] // DetectLateCalls is process-wide.
[TestOf(typeof(ClosureExtensions))]
public class OnceTest {
    [TearDown]
    public void TurnOffDetection() => ClosureManager.DetectLateCalls = false;

    sealed class Counter {
        public int Value;
    }

    // Each closure type: context, argument and result arrive.

    [Test]
    public void ClosureAction_InvokesClosure() {
        var counter = new Counter();
        Action action = Closure.Action((counter, step: 3), static ((Counter counter, int step) c) => c.counter.Value += c.step).Once();

        action();

        Assert.That(counter.Value, Is.EqualTo(3));
    }

    [Test]
    public void ClosureActionWithArg_InvokesClosure() {
        var counter = new Counter();
        Action<int> action = Closure.Action(counter, static (Counter c, int arg) => c.Value += arg).Once();

        action(5);

        Assert.That(counter.Value, Is.EqualTo(5));
    }

    [Test]
    public void ClosureFunc_InvokesClosure() {
        Func<int> func = Closure.Func(21, static (int c) => c * 2).Once();

        Assert.That(func(), Is.EqualTo(42));
    }

    [Test]
    public void ClosureFuncWithArg_InvokesClosure() {
        Func<int, int> func = Closure.Func(10, static (int c, int arg) => c + arg).Once();

        Assert.That(func(5), Is.EqualTo(15));
    }

    [Test]
    public void PendingDelegates_EachInvokeTheirOwnClosure() {
        var pending = Enumerable.Range(0, 5000).Select(i => Closure.Func(i, static (int c) => c).Once()).ToArray();
        int[] first = pending.Select(func => func()).ToArray();

        // The second round reuses what the first returned.
        pending = Enumerable.Range(0, 5000).Select(i => Closure.Func(i, static (int c) => c).Once()).ToArray();
        int[] second = pending.Select(func => func()).ToArray();

        Assert.That(first, Is.EqualTo(Enumerable.Range(0, 5000)));
        Assert.That(second, Is.EqualTo(Enumerable.Range(0, 5000)));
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
        Closure.Action(i, static (int c) => { s_seen.Value = c; }).Once()();
        return s_seen.Value;
    });

    [Test]
    public void ClosureActionWithArg_DoesNotAllocate() => AssertNoAllocation(static i => {
        Closure.Action((s_seen, i), static ((Counter seen, int i) c, int arg) => { c.seen.Value = c.i + arg; }).Once()(0);
        return s_seen.Value;
    });

    [Test]
    public void ClosureFunc_DoesNotAllocate() => AssertNoAllocation(static i =>
        Closure.Func(i, static (int c) => c).Once()());

    [Test]
    public void ClosureFuncWithArg_DoesNotAllocate() => AssertNoAllocation(static i =>
        Closure.Func(i, static (int c, int arg) => c + arg).Once()(0));

    [Test]
    public void InvokedOnAnotherThread_DoesNotAllocate() {
        const int warmUpRounds = 50, rounds = 100, perRound = 10;
        var handedOver = new Func<int>[perRound];
        using var barrier = new Barrier(2);
        long sum = 0;

        var invoker = new Thread(() => {
            for (int round = 0; round < rounds; round++) {
                barrier.SignalAndWait(); // Delegates are ready.
                foreach (var func in handedOver) sum += func();
                barrier.SignalAndWait(); // Delegates are done.
            }
        });
        invoker.Start();

        long allocated = 0;
        for (int round = 0; round < rounds; round++) {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < perRound; i++)
                handedOver[i] = Closure.Func(round * perRound + i, static (int c) => c).Once();
            if (round >= warmUpRounds) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            barrier.SignalAndWait();
            barrier.SignalAndWait();
        }
        invoker.Join();

        Assert.That(sum, Is.EqualTo(499_500), "Sum of 0..999: the closures returned wrong results.");
        Assert.That(allocated, Is.Zero, "Delegates invoked on another thread should still be reused.");
    }

    [Test]
    public void ManyPendingAtOnce_DoesNotAllocate_AfterFirstRound() {
        var pending = new Func<int>[500];
        long allocated = 0;

        for (int round = 0; round < 3; round++) {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < pending.Length; i++)
                pending[i] = Closure.Func((round, i), static ((int round, int i) c) => c.round + c.i).Once();
            foreach (var func in pending) func();
            if (round > 0) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.That(allocated, Is.Zero);
    }

    // Once means once.

    [Test]
    public void SecondCall_Throws() {
        var func = Closure.Func(1, static (int c) => c).Once();
        func();

        Assert.That(() => func(), Throws.TypeOf<ObjectDisposedException>());
    }

    [Test]
    public void RacingCalls_RunClosureExactlyOnce() {
        const int rounds = 20_000;
        var counter = new Counter();
        Action current = null!;
        int rejected = 0, unexpected = 0;
        // Runs between rounds, while both threads wait: a fresh delegate for each.
        void Prepare(Barrier _) =>
            current = Closure.Action(counter, static (Counter c) => { Interlocked.Increment(ref c.Value); }).Once();
        using var barrier = new Barrier(2, Prepare);

        void Race() {
            for (int round = 0; round < rounds; round++) {
                barrier.SignalAndWait();
                try { current(); }
                catch (ObjectDisposedException) { Interlocked.Increment(ref rejected); }
                catch { Interlocked.Increment(ref unexpected); } // Escaping would leave the other thread waiting.
            }
        }
        var other = new Thread(Race);
        other.Start();
        Race();
        other.Join();

        Assert.That(counter.Value, Is.EqualTo(rounds), "Each delegate should run its closure exactly once.");
        Assert.That(rejected, Is.EqualTo(rounds), "The losing call should throw ObjectDisposedException.");
        Assert.That(unexpected, Is.Zero);
    }

    [Test]
    public void ThrowingClosure_PropagatesException_AndCannotRunAgain() {
        int runs = 0;
        var func = Closure.Func(1, int (int _) => { runs++; throw new InvalidOperationException("from closure"); }).Once();

        Assert.That(() => func(), Throws.InvalidOperationException.With.Message.EqualTo("from closure"));
        Assert.That(() => func(), Throws.TypeOf<ObjectDisposedException>());
        Assert.That(runs, Is.EqualTo(1));
    }

    /// <summary>Sums depth..1; each closure creates and calls the next one while it runs.</summary>
    static int SumNested(int depth) => depth == 0
        ? 0
        : Closure.Func(depth, static (int c) => SumNested(c - 1) + c).Once()();

    [Test]
    public void ClosureUsingOnceItself_EachRunsWithItsOwnContext() =>
        Assert.That(SumNested(100), Is.EqualTo(5050));

    [Test]
    public void ConcurrentUse_EachInvokeTheirOwnClosure() {
        int wrong = 0;

        Parallel.For(0, 100_000, i => {
            if (Closure.Func(i, static (int c) => c).Once()() != i) Interlocked.Increment(ref wrong);
        });

        Assert.That(wrong, Is.Zero);
    }

    // Garbage collection.

    static void CompactHeap() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);

    static void AssertSurvivesCompaction<TContext>(TContext context, Func<TContext, int> read, int expected) {
        var func = Closure.Func(context, read).Once();
        CompactHeap();

        Assert.That(func(), Is.EqualTo(expected));
    }

    [Test]
    public void CompactingGC_WhilePending_KeepsValueContext() =>
        AssertSurvivesCompaction(11, static c => c, 11);

    [Test]
    public void CompactingGC_WhilePending_KeepsReferenceContext() =>
        AssertSurvivesCompaction(new Counter { Value = 12 }, static c => c.Value, 12);

    [Test]
    public void CompactingGC_WhilePending_KeepsStructContextHoldingReferences() =>
        AssertSurvivesCompaction((new Counter { Value = 6 }, 7), static ((Counter counter, int n) c) => c.counter.Value + c.n, 13);

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference CreateWithNewContext(bool invoke) {
        var context = new Counter();
        var action = Closure.Action(context, static (Counter c) => { c.Value++; }).Once();
        if (invoke) action();
        return new WeakReference(context);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void DroppedDelegate_DoesNotKeepContextAlive(bool invoked) {
        var context = CreateWithNewContext(invoked);
        CompactHeap();

        Assert.That(context.IsAlive, Is.False, "Nothing should hold the context.");
    }

    // Misuse.

    [Test]
    public void DetectLateCalls_SecondCallThrows_AfterSameClosureTypeWasUsed() {
        ClosureManager.DetectLateCalls = true;
        var func = Closure.Func(1, static (int c) => c).Once();
        func();

        // Without detection this reuses the delegate, so calling func would return 2.
        var other = Closure.Func(2, static (int c) => c).Once();

        Assert.That(() => func(), Throws.TypeOf<ObjectDisposedException>());
        Assert.That(other(), Is.EqualTo(2));
    }

    [Test]
    public void DetectLateCalls_TurnedOn_DoesNotReuseDelegatesPooledBefore() {
        // More than one thread keeps, so some are in the shared store.
        var used = Enumerable.Range(0, 100).Select(i => Closure.Func(i, static (int c) => c).Once()).ToArray();
        foreach (var func in used) func();

        ClosureManager.DetectLateCalls = true;
        var pending = Enumerable.Range(0, 100).Select(i => Closure.Func(i, static (int c) => c).Once()).ToArray();

        Assert.That(pending.Intersect(used), Is.Empty);
    }

    [Test]
    public void ClosureWithoutDelegate_Throws() =>
        Assert.That(
            () => default(ClosureAction<int>).Once(),
            Throws.ArgumentException.With.Property("ParamName").EqualTo("closure"));
}