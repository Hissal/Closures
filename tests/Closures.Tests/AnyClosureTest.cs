using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Closures;

namespace ClosureTests;

[TestFixture]
[TestOf(typeof(AnyClosure))]
public class AnyClosureTest {
    // Contexts, one of each kind the storage treats differently.

    sealed class Holder {
        public string Text = "";
    }

    enum Color : byte { Red, Green, Blue }

    /// <summary>Exactly 16 bytes, no references: stored inline.</summary>
    readonly record struct Sixteen(long A, long B);

    /// <summary>17 bytes, no references: one byte too many, so boxed.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    readonly record struct Seventeen(long A, long B, byte C);

    /// <summary>16 bytes with 7 bytes of padding after <see cref="A"/>.</summary>
    struct Padded {
        public byte A;
        public long B;
    }

    /// <summary>The same padding, but 24 bytes, so boxed.</summary>
    struct PaddedLarge {
        public byte A;
        public long B;
        public long C;
    }

    static class Noop<T> {
        public static readonly Action<T> Action = static _ => { };
        public static readonly Action<T, int> ActionWithArg = static (_, _) => { };
        public static readonly Func<T, T> Func = static context => context;
        public static readonly Func<T, int, T> FuncWithArg = static (context, _) => context;
    }

    // Each closure type: context, argument and result arrive.

    [Test]
    public void Action_ReceivesContext() {
        var holder = new Holder();
        var closure = AnyClosure.Action((holder, text: "hello"), static ((Holder holder, string text) c) => c.holder.Text = c.text);

        closure.Invoke();

        Assert.That(holder.Text, Is.EqualTo("hello"));
    }

    [Test]
    public void ActionWithArg_ReceivesContextAndArg() {
        var holder = new Holder();
        var closure = AnyClosure.Action(holder, static (Holder h, string arg) => h.Text = arg);

        closure.Invoke("arg");

        Assert.That(holder.Text, Is.EqualTo("arg"));
    }

    [Test]
    public void Func_ReturnsExpectedValue() {
        var closure = AnyClosure.Func(21, static (int c) => c * 2);

        Assert.That(closure.Invoke(), Is.EqualTo(42));
    }

    [Test]
    public void FuncWithArg_ReturnsExpectedValue() {
        var closure = AnyClosure.Func(10, static (int c, int arg) => c - arg);

        Assert.That(closure.Invoke(3), Is.EqualTo(7));
    }

    [Test]
    public void ClosuresWithDifferentContextTypes_StoredTogether_EachGetsItsOwnContext() {
        var closures = new List<AnyClosureFunc<string>> {
            AnyClosure.Func(new Holder { Text = "object" }, static h => h.Text),
            AnyClosure.Func(7, static i => $"int {i}"),
            AnyClosure.Func(Color.Blue, static c => c.ToString()),
            AnyClosure.Func(new Sixteen(1, 2), static s => $"{s.A},{s.B}"),
            AnyClosure.Func(new Seventeen(3, 4, 5), static s => $"{s.A},{s.B},{s.C}"),
            AnyClosure.Func(("tuple", 9), static t => $"{t.Item1} {t.Item2}"),
        };

        Assert.That(closures.Select(c => c.Invoke()),
            Is.EqualTo(new[] { "object", "int 7", "Blue", "1,2", "3,4,5", "tuple 9" }));
    }

    // Every kind of context comes back unchanged, through every closure type.

    static void AssertRoundTrips<T>(T value) {
        T? fromAction = default, fromActionWithArg = default;
        int arg = 0;
        AnyClosure.Action(value, c => fromAction = c).Invoke();
        AnyClosure.Action(value, (T c, int a) => (fromActionWithArg, arg) = (c, a)).Invoke(5);

        string name = typeof(T).Name;
        Assert.That(fromAction, Is.EqualTo(value), $"Action, {name} context");
        Assert.That((fromActionWithArg, arg), Is.EqualTo((value, 5)), $"Action with arg, {name} context");
        Assert.That(AnyClosure.Func(value, Noop<T>.Func).Invoke(), Is.EqualTo(value), $"Func, {name} context");
        Assert.That(AnyClosure.Func(value, static (T c, int a) => (c, a)).Invoke(5), Is.EqualTo((value, 5)), $"Func with arg, {name} context");
    }

    [Test]
    public void EveryKindOfContext_IsPassedUnchanged() {
        Assert.Multiple(() => {
            AssertRoundTrips(new Holder { Text = "object" });
            AssertRoundTrips<Holder?>(null);
            AssertRoundTrips<string?>(null);
            AssertRoundTrips(int.MinValue);
            AssertRoundTrips(long.MaxValue);
            AssertRoundTrips(Math.PI);
            AssertRoundTrips(true);
            AssertRoundTrips('x');
            AssertRoundTrips(Color.Green);
            AssertRoundTrips<int?>(42);
            AssertRoundTrips<int?>(null);
            AssertRoundTrips(new Sixteen(long.MinValue, long.MaxValue));
            AssertRoundTrips(new Seventeen(1, -1, 255));
            AssertRoundTrips(12.5m);
            AssertRoundTrips(("text", 3));
            AssertRoundTrips<(string, int)?>(null);
            AssertRoundTrips((new Holder(), 3));
        });
    }

    [Test]
    public void Action_PassesStructContextToDelegate() {
        var box = new StrongBox<Sixteen>();
        var closure = AnyClosure.Action((value: new Sixteen(5, 6), box), static ((Sixteen value, StrongBox<Sixteen> box) c) => c.box.Value = c.value);

        closure.Invoke();

        Assert.That(box.Value, Is.EqualTo(new Sixteen(5, 6)));
    }

    // References in a stored context stay visible to the GC.

    [MethodImpl(MethodImplOptions.NoInlining)]
    static AnyClosureFunc<string>[] CreateClosuresHoldingTheOnlyReferences(int count) {
        var closures = new AnyClosureFunc<string>[count];
        var garbage = new List<object>();
        for (int i = 0; i < count; i++) {
            string text = "item-" + i;
            closures[i] = (i % 3) switch {
                0 => AnyClosure.Func(new Holder { Text = text }, static h => h.Text),
                1 => AnyClosure.Func((text, i), static c => c.text),
                _ => AnyClosure.Func((holder: new Holder { Text = text }, i), static c => c.holder.Text),
            };
            if (i % 2 == 0) garbage.Add(new byte[128]); // Gaps the compaction closes, moving what survives.
        }
        GC.KeepAlive(garbage);
        return closures;
    }

    [Test]
    public void ContextsWithReferences_SurviveACompactingCollection() {
        const int count = 3000;
        var closures = CreateClosuresHoldingTheOnlyReferences(count);

        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);

        Assert.That(closures.Select(c => c.Invoke()), Is.EqualTo(Enumerable.Range(0, count).Select(i => "item-" + i)));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static (AnyClosureAction closure, WeakReference context) CreateClosureHolding(bool boxed) {
        var holder = new Holder();
        var closure = boxed
            ? AnyClosure.Action((holder, 1), static _ => { })
            : AnyClosure.Action(holder, static _ => { });
        return (closure, new WeakReference(holder));
    }

    [TestCase(false, TestName = "StoredClosure_KeepsObjectContextAlive")]
    [TestCase(true, TestName = "StoredClosure_KeepsReferenceInBoxedContextAlive")]
    public void StoredClosure_KeepsContextAlive(bool boxed) {
        var (closure, context) = CreateClosureHolding(boxed);

        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);

        Assert.That(context.IsAlive, Is.True);
        GC.KeepAlive(closure);
    }

    // Allocation: the table in the README.

    const int Iterations = 1000;

    static AnyClosureAction s_action;
    static AnyClosureAction<int> s_actionWithArg;
    static object? s_sink;

    static long BytesPer(Action<int> work) {
        for (int i = 0; i < Iterations; i++) work(i); // Warm up.
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < Iterations; i++) work(i);
        return (GC.GetAllocatedBytesForCurrentThread() - before) / Iterations;
    }

    static class Measure<T> {
        // Static lambdas over static state, so measuring allocates nothing itself.
        public static T Context = default!;
        public static AnyClosureFunc<T> Func;
        public static AnyClosureFunc<int, T> FuncWithArg;

        public static readonly Action<int> Box = static _ => s_sink = Context;

        public static readonly Action<int> CreateAction = static _ => s_action = AnyClosure.Action(Context, Noop<T>.Action);
        public static readonly Action<int> CreateActionWithArg = static _ => s_actionWithArg = AnyClosure.Action(Context, Noop<T>.ActionWithArg);
        public static readonly Action<int> CreateFunc = static _ => Func = AnyClosure.Func(Context, Noop<T>.Func);
        public static readonly Action<int> CreateFuncWithArg = static _ => FuncWithArg = AnyClosure.Func(Context, Noop<T>.FuncWithArg);

        public static readonly Action<int> CallAction = static _ => s_action.Invoke();
        public static readonly Action<int> CallActionWithArg = static i => s_actionWithArg.Invoke(i);
        public static readonly Action<int> CallFunc = static _ => Context = Func.Invoke();
        public static readonly Action<int> CallFuncWithArg = static i => Context = FuncWithArg.Invoke(i);
    }

    /// <summary>Bytes allocated by creating each closure type, then by calling each.</summary>
    static (long[] creation, long[] call) Allocations<T>(T context) {
        Measure<T>.Context = context;
        long[] creation = [
            BytesPer(Measure<T>.CreateAction),
            BytesPer(Measure<T>.CreateActionWithArg),
            BytesPer(Measure<T>.CreateFunc),
            BytesPer(Measure<T>.CreateFuncWithArg),
        ];
        long[] call = [
            BytesPer(Measure<T>.CallAction),
            BytesPer(Measure<T>.CallActionWithArg),
            BytesPer(Measure<T>.CallFunc),
            BytesPer(Measure<T>.CallFuncWithArg),
        ];
        return (creation, call);
    }

    static void AssertAllocatesNothing<T>(T context) {
        var (creation, call) = Allocations(context);
        Assert.That(creation, Is.All.Zero, $"Bytes per creation with a {typeof(T).Name} context");
        Assert.That(call, Is.All.Zero, $"Bytes per call with a {typeof(T).Name} context");
    }

    static void AssertBoxesOnceAtCreation<T>(T context) {
        Measure<T>.Context = context;
        long box = BytesPer(Measure<T>.Box);
        var (creation, call) = Allocations(context);
        Assert.That(box, Is.Positive, $"A {typeof(T).Name} context should box");
        Assert.That(creation, Is.All.EqualTo(box), $"Bytes per creation with a {typeof(T).Name} context, against one box");
        Assert.That(call, Is.All.Zero, $"Bytes per call with a {typeof(T).Name} context");
    }

    [Test]
    public void ObjectAndNullContexts_AllocateNothing() {
        Assert.Multiple(() => {
            AssertAllocatesNothing(new Holder());
            AssertAllocatesNothing<Holder?>(null);
            AssertAllocatesNothing("text");
        });
    }

    [Test]
    public void SmallContextsWithoutReferences_AllocateNothing() {
        Assert.Multiple(() => {
            AssertAllocatesNothing(42);
            AssertAllocatesNothing(Math.E);
            AssertAllocatesNothing(Color.Blue);
            AssertAllocatesNothing<int?>(7);
            AssertAllocatesNothing(12.5m);
            AssertAllocatesNothing(new Sixteen(1, 2));
            AssertAllocatesNothing(new Padded { A = 1, B = 2 });
            AssertAllocatesNothing((1, 2, 3, 4));
        });
    }

    [Test]
    public void LargeContextsAndContextsWithReferences_BoxOnceAtCreation_AndCallWithoutAllocating() {
        Assert.Multiple(() => {
            AssertBoxesOnceAtCreation(new Seventeen(1, 2, 3));
            AssertBoxesOnceAtCreation(new PaddedLarge { A = 1, B = 2, C = 3 });
            AssertBoxesOnceAtCreation((new Holder(), 1));
            AssertBoxesOnceAtCreation(("text", 1));
            AssertBoxesOnceAtCreation<(Holder, int)?>((new Holder(), 1));
        });
    }

    // Equality and hashing.

    static readonly Func<int, int> s_identity = static c => c;

    [Test]
    public void InlineContexts_EqualByValue() {
        var a = AnyClosure.Func(5, s_identity);
        var b = AnyClosure.Func(5, s_identity);

        Assert.Multiple(() => {
            Assert.That(a.Equals(b), Is.True);
            Assert.That(a == b, Is.True);
            Assert.That(a != b, Is.False);
            Assert.That(a.Equals((object)b), Is.True);
            Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()));
        });
    }

    [Test]
    public void InlineContexts_DifferentValues_NotEqual() {
        var a = AnyClosure.Func(5, s_identity);
        var b = AnyClosure.Func(6, s_identity);

        Assert.That(a == b, Is.False);
        Assert.That(a != b, Is.True);
    }

    [Test]
    public void BoxedContexts_EqualByValue() {
        // Two different string instances with the same text.
        var sameDelegate = AnyClosure.Func(("xxx", 1), Noop<(string, int)>.Func);
        var other = AnyClosure.Func((new string('x', 3), 1), Noop<(string, int)>.Func);
        var different = AnyClosure.Func(("yyy", 1), Noop<(string, int)>.Func);

        Assert.Multiple(() => {
            Assert.That(sameDelegate, Is.EqualTo(other));
            Assert.That(sameDelegate.GetHashCode(), Is.EqualTo(other.GetHashCode()));
            Assert.That(sameDelegate, Is.Not.EqualTo(different));
            Assert.That(AnyClosure.Func(new Seventeen(1, 2, 3), Noop<Seventeen>.Func) == AnyClosure.Func(new Seventeen(1, 2, 3), Noop<Seventeen>.Func), Is.True);
            Assert.That(AnyClosure.Func(new Seventeen(1, 2, 3), Noop<Seventeen>.Func) == AnyClosure.Func(new Seventeen(1, 2, 4), Noop<Seventeen>.Func), Is.False);
        });
    }

    [Test]
    public void ObjectContexts_EqualByTheirOwnEquality() {
        var holder = new Holder();
        var same = AnyClosure.Action(holder, Noop<Holder>.Action);
        var again = AnyClosure.Action(holder, Noop<Holder>.Action);
        var otherInstance = AnyClosure.Action(new Holder(), Noop<Holder>.Action);

        Assert.Multiple(() => {
            Assert.That(same, Is.EqualTo(again));
            Assert.That(same.GetHashCode(), Is.EqualTo(again.GetHashCode()));
            Assert.That(same, Is.Not.EqualTo(otherInstance));
        });
    }

    [Test]
    public void NullContexts_EqualEachOther_AndNotANonNullContext() {
        var a = AnyClosure.Action<Holder?>(null, Noop<Holder?>.Action);
        var b = AnyClosure.Action<Holder?>(null, Noop<Holder?>.Action);
        var nonNull = AnyClosure.Action<Holder?>(new Holder(), Noop<Holder?>.Action);

        Assert.Multiple(() => {
            Assert.That(a, Is.EqualTo(b));
            Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()));
            Assert.That(a, Is.Not.EqualTo(nonNull));
            Assert.That(nonNull, Is.Not.EqualTo(a));
        });
    }

    [Test]
    public void DifferentDelegates_NotEqual() {
        var a = AnyClosure.Func(1, static (int c) => c);
        var b = AnyClosure.Func(1, static (int c) => c + 1);

        Assert.That(a, Is.Not.EqualTo(b));
    }

    [Test]
    public void SameDelegateAndEqualContext_OfDifferentContextTypes_NotEqual() {
        // One delegate, usable for both context types through contravariance.
        Action<object> action = static _ => { };
        var asString = AnyClosure.Action<string>("text", action);
        var asObject = AnyClosure.Action<object>("text", action);

        Assert.That(asString, Is.Not.EqualTo(asObject));
    }

    static void AssertDefaultsCompareAndHash<T>() where T : struct, IEquatable<T> {
        T left = default, right = default;
        Assert.That(left.Equals(right), Is.True, typeof(T).Name);
        Assert.That(left.Equals((object)right), Is.True, typeof(T).Name);
        Assert.That(() => left.GetHashCode(), Throws.Nothing, typeof(T).Name);
    }

    [Test]
    public void DefaultValues_CompareAndHashWithoutThrowing() {
        Assert.Multiple(() => {
            AssertDefaultsCompareAndHash<AnyClosureAction>();
            AssertDefaultsCompareAndHash<AnyClosureAction<int>>();
            AssertDefaultsCompareAndHash<AnyClosureFunc<int>>();
            AssertDefaultsCompareAndHash<AnyClosureFunc<int, int>>();
        });
    }

    [Test]
    public void DefaultValue_NotEqualToACreatedOne() {
        var created = AnyClosure.Func(0, s_identity);
        AnyClosureFunc<int> none = default;

        Assert.Multiple(() => {
            Assert.That(none == created, Is.False);
            Assert.That(created == none, Is.False);
            Assert.That(default(AnyClosureAction) == AnyClosure.Action<Holder?>(null, Noop<Holder?>.Action), Is.False);
        });
    }

    [Test]
    public void EqualStructsWithDifferentPadding_AreEqual() {
        Assert.Multiple(() => {
            AssertPaddingIgnored(static (b, l) => new Padded { A = b, B = l });
            AssertPaddingIgnored(static (b, l) => new PaddedLarge { A = b, B = l, C = l });
        });
    }

    /// <summary>
    /// Builds the same value twice, once over zeroed memory and once over
    /// memory filled with ones, so only the padding bytes differ.
    /// </summary>
    static void AssertPaddingIgnored<T>(Func<byte, long, T> create) where T : struct {
        T zeroPadding;
        T onesPadding = default;
        MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref onesPadding, 1)).Fill(0xFF);
        zeroPadding = create(1, 2);
        CopyFieldsOver(ref onesPadding, create(1, 2));

        Assert.That(MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref zeroPadding, 1)).SequenceEqual(MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref onesPadding, 1))),
            Is.False, $"The two {typeof(T).Name} values should differ in their padding");

        var a = AnyClosure.Func(zeroPadding, Noop<T>.Func);
        var b = AnyClosure.Func(onesPadding, Noop<T>.Func);
        Assert.That(a, Is.EqualTo(b), typeof(T).Name);
        Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()), typeof(T).Name);
    }

    /// <summary>Sets each field of <paramref name="target"/> and leaves its padding bytes as they are.</summary>
    static void CopyFieldsOver<T>(ref T target, T source) where T : struct {
        object boxed = target;
        foreach (var field in typeof(T).GetFields())
            field.SetValue(boxed, field.GetValue(source));
        target = (T)boxed;
    }

    // Edge cases.

    [Test]
    public void DefaultValue_Invoke_Throws() {
        Assert.Multiple(() => {
            Assert.Throws<InvalidOperationException>(() => default(AnyClosureAction).Invoke());
            Assert.Throws<InvalidOperationException>(() => default(AnyClosureAction<int>).Invoke(1));
            Assert.Throws<InvalidOperationException>(() => default(AnyClosureFunc<int>).Invoke());
            Assert.Throws<InvalidOperationException>(() => default(AnyClosureFunc<int, int>).Invoke(1));
        });
    }

    [Test]
    public void NullDelegate_Invoke_Throws() {
        var closure = AnyClosure.Action(1, (Action<int>)null!);

        Assert.Throws<NullReferenceException>(() => closure.Invoke());
    }

    [Test]
    public void ExceptionDuringInvocation_Throws() {
        var closure = AnyClosure.Action(1, static (int _) => throw new InvalidTimeZoneException("thrown"));

        Assert.Throws<InvalidTimeZoneException>(() => closure.Invoke());
    }
}