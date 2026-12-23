using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Closures;

namespace ClosureTests;

[TestFixture]
[TestOf(typeof(AnyClosure))]
public sealed class AnyClosureTest {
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

    static class Callbacks<T> {
        public static readonly Action<T> Ignore = static _ => { };
        public static readonly Action<T, int> IgnoreWithArg = static (_, _) => { };
        public static readonly Func<T, T> Identity = static context => context;
        public static readonly Func<T, int, T> IdentityWithArg = static (context, _) => context;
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
    public void EachClosureType_ReceivesTupleContext_AndModifiesTestContextValue() {
        var holder = new Holder();

        AnyClosure.Action((holder, text: "a"), static ((Holder holder, string text) c, string arg) => c.holder.Text += c.text + arg).Invoke("1");
        AnyClosure.Func((holder, text: "b"), static ((Holder holder, string text) c) => c.holder.Text += c.text).Invoke();
        AnyClosure.Func((holder, text: "c"), static ((Holder holder, string text) c, string arg) => c.holder.Text += c.text + arg).Invoke("2");

        Assert.That(holder.Text, Is.EqualTo("a1bc2"));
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

    [Test]
    public void VariantDelegate_ReceivesContextAndReturnsResult() {
        var received = new List<object>();
        Action<object> action = received.Add;
        Action<object, int> actionWithArg = (context, _) => received.Add(context);
        Func<object, string> func = static context => $"{context}!";
        Func<object, int, string> funcWithArg = static (context, arg) => $"{context}{arg}";

        AnyClosure.Action<string>("a", action).Invoke();
        AnyClosure.Action<string, int>("b", actionWithArg).Invoke(1);

        Assert.That(received, Is.EqualTo(new[] { "a", "b" }));
        Assert.That(AnyClosure.Func<string, object>("c", func).Invoke(), Is.EqualTo("c!"));
        Assert.That(AnyClosure.Func<string, int, object>("d", funcWithArg).Invoke(2), Is.EqualTo("d2"));
    }

    // Every kind of context comes back unchanged, through every closure type.

    /// <summary>Each closure type passes <paramref name="value"/> to its delegate exactly once.</summary>
    static void AssertRoundTrips<T>(T value) {
        var fromAction = new List<T>();
        var fromActionWithArg = new List<(T, int)>();
        AnyClosure.Action(value, fromAction.Add).Invoke();
        AnyClosure.Action(value, (T c, int arg) => fromActionWithArg.Add((c, arg))).Invoke(5);

        string name = typeof(T).Name;
        Assert.That(fromAction, Is.EqualTo(new[] { value }), $"Action, {name} context");
        Assert.That(fromActionWithArg, Is.EqualTo(new[] { (value, 5) }), $"Action with arg, {name} context");
        Assert.That(AnyClosure.Func(value, static c => (c, called: true)).Invoke(), Is.EqualTo((value, true)), $"Func, {name} context");
        Assert.That(AnyClosure.Func(value, static (T c, int arg) => (c, arg)).Invoke(5), Is.EqualTo((value, 5)), $"Func with arg, {name} context");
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

    /// <summary>
    /// Creates and calls each closure type over one context, through delegates
    /// built up front, so measuring allocates nothing itself.
    /// </summary>
    sealed class Measure<T> {
        public object? Boxed;
        public T? Result;
        AnyClosureAction action;
        AnyClosureAction<int> actionWithArg;
        AnyClosureFunc<T> func;
        AnyClosureFunc<int, T> funcWithArg;

        public readonly Action Box;
        public readonly Action[] Create;
        public readonly Action[] Call;

        public Measure(T context) {
            Box = () => Boxed = context;
            Create = [
                () => action = AnyClosure.Action(context, Callbacks<T>.Ignore),
                () => actionWithArg = AnyClosure.Action(context, Callbacks<T>.IgnoreWithArg),
                () => func = AnyClosure.Func(context, Callbacks<T>.Identity),
                () => funcWithArg = AnyClosure.Func(context, Callbacks<T>.IdentityWithArg),
            ];
            Call = [
                () => action.Invoke(),
                () => actionWithArg.Invoke(1),
                () => Result = func.Invoke(),
                () => Result = funcWithArg.Invoke(1),
            ];
        }
    }

    /// <summary>Total bytes <paramref name="work"/> allocates in <see cref="Iterations"/> runs, after as many to warm up.</summary>
    static long BytesFor(Action work) {
        for (int i = 0; i < Iterations; i++) work();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < Iterations; i++) work();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    /// <summary>Bytes allocated by creating each closure type, then by calling each, <see cref="Iterations"/> times.</summary>
    static (long[] creation, long[] call) Allocations<T>(Measure<T> measure) =>
        (measure.Create.Select(BytesFor).ToArray(), measure.Call.Select(BytesFor).ToArray());

    static void AssertAllocatesNothing<T>(T context) {
        var (creation, call) = Allocations(new Measure<T>(context));
        Assert.That(creation, Is.All.Zero, $"Bytes for {Iterations} creations with a {typeof(T).Name} context");
        Assert.That(call, Is.All.Zero, $"Bytes for {Iterations} calls with a {typeof(T).Name} context");
    }

    static void AssertBoxesOnceAtCreation<T>(T context) {
        var measure = new Measure<T>(context);
        long boxes = BytesFor(measure.Box);
        var (creation, call) = Allocations(measure);
        Assert.That(boxes, Is.Positive, $"A {typeof(T).Name} context should box");
        Assert.That(creation, Is.All.EqualTo(boxes), $"Bytes for {Iterations} creations with a {typeof(T).Name} context, against {Iterations} boxes");
        Assert.That(call, Is.All.Zero, $"Bytes for {Iterations} calls with a {typeof(T).Name} context");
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
        var sameDelegate = AnyClosure.Func(("xxx", 1), Callbacks<(string, int)>.Identity);
        var other = AnyClosure.Func((new string('x', 3), 1), Callbacks<(string, int)>.Identity);
        var different = AnyClosure.Func(("yyy", 1), Callbacks<(string, int)>.Identity);

        Assert.Multiple(() => {
            Assert.That(sameDelegate, Is.EqualTo(other));
            Assert.That(sameDelegate.GetHashCode(), Is.EqualTo(other.GetHashCode()));
            Assert.That(sameDelegate, Is.Not.EqualTo(different));
            Assert.That(AnyClosure.Func(new Seventeen(1, 2, 3), Callbacks<Seventeen>.Identity) == AnyClosure.Func(new Seventeen(1, 2, 3), Callbacks<Seventeen>.Identity), Is.True);
            Assert.That(AnyClosure.Func(new Seventeen(1, 2, 3), Callbacks<Seventeen>.Identity) == AnyClosure.Func(new Seventeen(1, 2, 4), Callbacks<Seventeen>.Identity), Is.False);
        });
    }

    [Test]
    public void ObjectContexts_EqualByTheirOwnEquality() {
        var holder = new Holder();
        var same = AnyClosure.Action(holder, Callbacks<Holder>.Ignore);
        var again = AnyClosure.Action(holder, Callbacks<Holder>.Ignore);
        var otherInstance = AnyClosure.Action(new Holder(), Callbacks<Holder>.Ignore);

        Assert.Multiple(() => {
            Assert.That(same, Is.EqualTo(again));
            Assert.That(same.GetHashCode(), Is.EqualTo(again.GetHashCode()));
            Assert.That(same, Is.Not.EqualTo(otherInstance));
        });
    }

    [Test]
    public void NullContexts_EqualEachOther_AndNotANonNullContext() {
        var a = AnyClosure.Action<Holder?>(null, Callbacks<Holder?>.Ignore);
        var b = AnyClosure.Action<Holder?>(null, Callbacks<Holder?>.Ignore);
        var nonNull = AnyClosure.Action<Holder?>(new Holder(), Callbacks<Holder?>.Ignore);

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
            Assert.That(default(AnyClosureAction) == AnyClosure.Action<Holder?>(null, Callbacks<Holder?>.Ignore), Is.False);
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

        var a = AnyClosure.Func(zeroPadding, Callbacks<T>.Identity);
        var b = AnyClosure.Func(onesPadding, Callbacks<T>.Identity);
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
}