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
/// closures are the ones worth reading here.
/// </para>
/// </remarks>
[MemoryDiagnoser]
public class InvocationBenchmarks {
    Func<int> capturingLambda = null!;
    ClosureFunc<int, int> closureFunc;
    Func<int> closureFuncAsFunc = null!;
    MutatingClosureFunc<int, int> mutatingClosureFunc;
    AnonymousClosureFunc<int> anonymousClosureFunc;
    AnonymousClosureFunc<int> anonymousMutatingClosureFunc;
    AnonymousClosureFunc<int> anonymousMutatingClosureFuncStructContext;

    [GlobalSetup]
    public void Setup() {
        var local = 100;
        capturingLambda = () => local + 1;
        closureFunc = Closure.Func(100, static context => context + 1);
        closureFuncAsFunc = closureFunc.AsFunc();
        mutatingClosureFunc = MutatingClosure.Func(0, static (ref int context) => ++context);
        anonymousClosureFunc = AnonymousClosure.Func(100, static (int context) => context + 1);
        anonymousMutatingClosureFunc = AnonymousClosure.Func(0, static (ref int context) => ++context);
        anonymousMutatingClosureFuncStructContext = AnonymousClosure.Func(new Point(0, 0),
            static (ref Point context) => {
                context = context with { X = context.X + 1 };
                return context.X;
            });
    }

    [Benchmark]
    public int CapturingLambda() => capturingLambda();

    [Benchmark]
    public int ClosureFunc() => closureFunc.Invoke();

    [Benchmark]
    public int ClosureFunc_AsFunc() => closureFuncAsFunc();

    [Benchmark]
    public int MutatingClosureFunc() => mutatingClosureFunc.Invoke();

    [Benchmark]
    public int AnonymousClosureFunc() => anonymousClosureFunc.Invoke();

    [Benchmark]
    public int AnonymousClosureFunc_Mutating() => anonymousMutatingClosureFunc.Invoke();

    [Benchmark]
    public int AnonymousClosureFunc_Mutating_StructContext() => anonymousMutatingClosureFuncStructContext.Invoke();
}
