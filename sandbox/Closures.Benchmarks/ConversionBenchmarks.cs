using BenchmarkDotNet.Attributes;
using Closures;
using Closures.Anonymous;

namespace ClosureBenchmarks;

/// <summary>
/// Cost of turning a closure into something else: a plain delegate or a
/// type-erased anonymous closure. The closure is the same on every call,
/// so <see cref="ClosureExtensions.AsFunc{TContext,TResult}(ClosureFunc{TContext,TResult})"/>
/// always hits its cache; this is its best case.
/// </summary>
[MemoryDiagnoser]
public class ConversionBenchmarks {
    ClosureFunc<int, int> closure = Closure.Func(100, static context => context + 1);

    [Benchmark(Baseline = true)]
    public Func<int> WrapInLambda() {
        var local = closure;
        return () => local.Invoke();
    }

    [Benchmark]
    public Func<int> AsFunc() => closure.AsFunc();

    [Benchmark]
    public AnonymousClosure AsAnonymous() => closure.AsAnonymous();

    [Benchmark]
    public AnonymousClosureFunc<int> AsAnonymousFunc() => closure.AsAnonymousFunc();
}
