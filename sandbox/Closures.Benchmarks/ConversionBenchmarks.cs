using BenchmarkDotNet.Attributes;
using Closures;
using Closures.Anonymous;

namespace ClosureBenchmarks;

/// <summary>
/// Cost of turning a closure into something else: a plain delegate or a
/// type-erased anonymous closure.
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
    public Func<int> ToFunc() => closure.ToFunc();

    [Benchmark]
    public AnonymousClosure AsAnonymous() => closure.AsAnonymous();

    [Benchmark]
    public AnonymousClosureFunc<int> AsAnonymousFunc() => closure.AsAnonymousFunc();
}
