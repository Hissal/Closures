using System.Runtime.CompilerServices;
using Closures;

namespace ClosureTests;

/// <summary>
/// Runs overloads the generator added to this project. That the file compiles is part of
/// the test: without the generator, no call with a <c>Scoped()</c> argument does.
/// </summary>
[TestFixture]
[NonParallelizable] // DetectLateCalls is process-wide.
[TestOf(typeof(Scoped<>))]
public class ScopedTest {
    [TearDown]
    public void TurnOffDetection() => ClosureManager.DetectLateCalls = false;

    internal sealed class Counter {
        public int Value;
    }

    internal delegate bool Check(int value);

    /// <summary>Stands in for an API that only takes plain delegates.</summary>
    internal class Api {
        public Delegate? Kept;

        public void Run(Action action) => action();
        public void Run(Action<int> action, int times = 1) { for (int i = 1; i <= times; i++) action(i); }
        public int Get(Func<int> func) => func();
        public int Get(Func<int, int> func, int arg) => func(arg);
        public bool Test(int value, Check check) => check(value);
        public string? Find(Func<int, bool> match, params string[] names) => names.Where((_, i) => match(i)).FirstOrDefault();
        public void Both(Action<int> first, Func<int> second) => first(second());
        public bool TryGet(ref int total, out int result, Func<int, int> func) { result = func(total); total++; return true; }
        public void Keep(Func<int> func) => Kept = func;
        public (string, string, int) Trace(Action action, [CallerMemberName] string member = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) => (member, file, line);
        public string? Describe(Func<int, bool> check, int value, [CallerArgumentExpression(nameof(value))] string? text = null) => check(value) ? text : null;
    }

    static readonly Api s_api = new();

    [Test]
    public void EachClosureType_InvokesClosure() {
        var counter = new Counter();

        s_api.Run(Closure.Action((counter, 5), static ((Counter counter, int n) c) => { c.counter.Value += c.n; }).Scoped());
        s_api.Run(Closure.Action(counter, static (Counter c, int arg) => { c.Value += arg; }).Scoped(), 3);
        int plain = s_api.Get(Closure.Func(21, static (int c) => c * 2).Scoped());
        int withArg = s_api.Get(Closure.Func(10, static (int c, int arg) => c + arg).Scoped(), 5);

        Assert.That((counter.Value, plain, withArg), Is.EqualTo((11, 42, 15)));
    }

    [Test]
    public void OtherDelegateTypes_InvokeClosure() {
        var numbers = new List<int> { 1, 5, 9 };

        int removed = numbers.RemoveAll(Closure.Func(4, static (int min, int n) => n < min).Scoped());
        bool checkedValue = s_api.Test(7, Closure.Func(7, static (int c, int value) => c == value).Scoped());

        Assert.That(removed, Is.EqualTo(1));
        Assert.That(numbers, Is.EqualTo(new[] { 5, 9 }));
        Assert.That(checkedValue, Is.True);
    }

    [Test]
    public void NamedOptionalAndParamsArguments_Work() {
        var counter = new Counter();

        s_api.Run(times: 4, action: Closure.Action(counter, static (Counter c, int arg) => { c.Value += arg; }).Scoped());
        s_api.Run(Closure.Action(counter, static (Counter c, int arg) => { c.Value += arg * 100; }).Scoped());
        string? found = s_api.Find(Closure.Func(1, static (int c, int i) => i == c).Scoped(), "a", "b", "c");

        Assert.That(counter.Value, Is.EqualTo(110));
        Assert.That(found, Is.EqualTo("b"));
    }

    [Test]
    public void CallerInfo_DescribesTheCallInUserCode() {
        var closure = Closure.Action(1, static (int _) => { });
        int one = 1;

        var expected = s_api.Trace(closure.ToAction()); var actual = s_api.Trace(closure.Scoped());
        var passed = s_api.Trace(closure.Scoped(), "passed", line: 7);
        string? text = s_api.Describe(Closure.Func(1, static (int c, int arg) => arg > c).Scoped(), one + 2);

        Assert.That(actual, Is.EqualTo(expected));
        Assert.That(actual.Item1, Is.EqualTo(nameof(CallerInfo_DescribesTheCallInUserCode)));
        Assert.That(passed, Is.EqualTo(("passed", expected.Item2, 7)));
        Assert.That(text, Is.EqualTo("one + 2"));
    }

    [Test]
    public void RefAndOutArguments_Work() {
        int total = 5;

        bool ok = s_api.TryGet(ref total, out int result, Closure.Func(10, static (int c, int arg) => c * arg).Scoped());

        Assert.That((ok, total, result), Is.EqualTo((true, 6, 50)));
    }

    [Test]
    public void TwoClosuresInOneCall_EachInvokeTheirOwn() {
        var counter = new Counter();

        s_api.Both(
            Closure.Action(counter, static (Counter c, int arg) => { c.Value = arg; }).Scoped(),
            Closure.Func("four", static (string c) => c.Length).Scoped());

        Assert.That(counter.Value, Is.EqualTo(4));
    }

    [Test]
    public void ConditionalAccess_CallsOnlyWhenNotNull() {
        Api? none = null, some = s_api;

        int? skipped = none?.Get(Closure.Func(1, static (int c) => c).Scoped());
        int? called = some?.Get(Closure.Func(1, static (int c) => c).Scoped());

        Assert.That((skipped, called), Is.EqualTo(((int?)null, (int?)1)));
    }

    // A new context on every call, as in real use.
    [Test]
    public void DoesNotAllocate() {
        var numbers = new List<int> { 1, 2, 3 };
        var counter = new Counter();

        long Measure(int from) {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = from; i < from + 1000; i++) {
                numbers.ForEach(Closure.Action((counter, i), static ((Counter counter, int i) c, int n) => { c.counter.Value += c.i * n; }).Scoped());
                numbers.RemoveAll(Closure.Func(i, static (int c, int n) => n > 3 + c).Scoped());
                counter.Value += s_api.Get(Closure.Func(i, static (int c) => c).Scoped());
            }
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        Measure(0); // Warm up.
        counter.Value = 0;
        long allocated = Measure(1000);

        Assert.That(counter.Value, Is.EqualTo(7 * 1_499_500));
        Assert.That(allocated, Is.Zero);
    }

    static int SumNested(int depth) {
        if (depth == 0) return 0;
        Func<int, int> sum = static d => SumNested(d - 1) + d;
        return s_api.Get(Closure.Func((sum, depth), static ((Func<int, int> sum, int depth) c) => c.sum(c.depth)).Scoped());
    }

    [Test]
    public void NestedCalls_EachInvokeTheirOwnClosure() =>
        Assert.That(SumNested(50), Is.EqualTo(1275));

    [Test]
    public void ConcurrentCalls_EachInvokeTheirOwnClosure() {
        int wrong = 0;

        Parallel.For(0, 20_000, i => {
            if (s_api.Get(Closure.Func(i, static (int c) => c).Scoped()) != i) Interlocked.Increment(ref wrong);
        });

        Assert.That(wrong, Is.Zero);
    }

    [Test]
    public void CompactingGC_InsideCall_KeepsContext() {
        var closure = Closure.Func((new Counter { Value = 6 }, 7), static ((Counter counter, int n) c) => {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            return c.counter.Value + c.n;
        });

        Assert.That(s_api.Get(closure.Scoped()), Is.EqualTo(13));
    }

    [Test]
    public void ThrowingClosure_PropagatesException_AndLateCallThrows() {
        var api = new Api();
        var closure = Closure.Func(1, static int (int _) => throw new InvalidOperationException("from closure"));

        Assert.That(() => api.Get(closure.Scoped()), Throws.InvalidOperationException.With.Message.EqualTo("from closure"));

        api.Keep(closure.Scoped());
        Assert.That(() => ((Func<int>)api.Kept!)(), Throws.TypeOf<ObjectDisposedException>());
    }

    [Test]
    public void DetectLateCalls_LateCallThrows_WhileSameClosureTypeIsInUse() {
        ClosureManager.DetectLateCalls = true;
        var api = new Api();
        api.Keep(Closure.Func(1, static (int c) => c).Scoped());

        int result = api.Get(Closure.Func((Func<int>)api.Kept!, static (Func<int> late) => {
            Assert.That(() => late(), Throws.TypeOf<ObjectDisposedException>());
            return 2;
        }).Scoped());

        Assert.That(result, Is.EqualTo(2));
    }
}