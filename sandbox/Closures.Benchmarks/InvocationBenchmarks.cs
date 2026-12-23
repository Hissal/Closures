using BenchmarkDotNet.Attributes;
using Closures;
using Closures.Anonymous;

namespace ClosureBenchmarks;

/// <summary>
/// Cost of calling a callback that was built once, up front. The
/// callbacks live in fields, are built in <see cref="Setup"/>, and every
/// benchmark returns the callback's result so it cannot be dropped.
/// </summary>
/// <remarks>
/// The fields are not readonly on purpose: mutating closures are structs,
/// and invoking one through a readonly field would mutate a copy.
/// <para>
/// There is no baseline. With dynamic PGO the JIT inlines a delegate whose
/// target it has seen, so a lambda and a closure both come out well under
/// a nanosecond and a ratio between them means nothing. The anonymous
/// closures and AnyClosure, which call through an invoker, are the ones
/// worth reading here.
/// </para>
/// </remarks>
[MemoryDiagnoser]
public class InvocationBenchmarks {
    Func<int> capturingLambda = null!;
    ClosureFunc<int, int> closureFunc;
    Func<int> closureFuncToFunc = null!;
    MutatingClosureFunc<int, int> mutatingClosureFunc;
// Closures.Anonymous is obsolete, and covered until it is removed in 2.0.
#pragma warning disable CS0618
    AnonymousClosureFunc<int> anonymousClosureFunc;
    AnonymousClosureFunc<int> anonymousMutatingClosureFunc;
    AnonymousClosureFunc<int> anonymousMutatingClosureFuncStructContext;
#pragma warning restore CS0618
    AnyClosureFunc<int> anyClosureFunc;
    AnyClosureFunc<int> anyClosureFuncStructContext;
    AnyClosureFunc<int> anyClosureFuncBoxedContext;

    [GlobalSetup]
    public void Setup() {
        var local = 100;
        capturingLambda = () => local + 1;
        closureFunc = Closure.Func(100, static context => context + 1);
        closureFuncToFunc = closureFunc.ToFunc();
        mutatingClosureFunc = MutatingClosure.Func(0, static (ref int context) => ++context);
#pragma warning disable CS0618
        anonymousClosureFunc = AnonymousClosure.Func(100, static (int context) => context + 1);
        anonymousMutatingClosureFunc = AnonymousClosure.Func(0, static (ref int context) => ++context);
        anonymousMutatingClosureFuncStructContext = AnonymousClosure.Func(new Point(0, 0),
            static (ref Point context) => {
                context = context with { X = context.X + 1 };
                return context.X;
            });
#pragma warning restore CS0618
        anyClosureFunc = AnyClosure.Func(100, static context => context + 1);
        anyClosureFuncStructContext = AnyClosure.Func(new Point(100, 0), static context => context.X + 1);
        anyClosureFuncBoxedContext = AnyClosure.Func((name: "boxed", value: 100), static context => context.value + 1);
    }

    [Benchmark]
    public int CapturingLambda() => capturingLambda();

    [Benchmark]
    public int ClosureFunc() => closureFunc.Invoke();

    [Benchmark]
    public int ClosureFunc_ToFunc() => closureFuncToFunc();

    [Benchmark]
    public int MutatingClosureFunc() => mutatingClosureFunc.Invoke();

    [Benchmark]
    public int AnonymousClosureFunc() => anonymousClosureFunc.Invoke();

    [Benchmark]
    public int AnonymousClosureFunc_Mutating() => anonymousMutatingClosureFunc.Invoke();

    [Benchmark]
    public int AnonymousClosureFunc_Mutating_StructContext() => anonymousMutatingClosureFuncStructContext.Invoke();

    [Benchmark]
    public int AnyClosureFunc() => anyClosureFunc.Invoke();

    [Benchmark]
    public int AnyClosureFunc_StructContext() => anyClosureFuncStructContext.Invoke();

    /// <summary>A context with a reference, which AnyClosure boxes when it is created.</summary>
    [Benchmark]
    public int AnyClosureFunc_BoxedContext() => anyClosureFuncBoxedContext.Invoke();
}
