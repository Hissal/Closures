using BenchmarkDotNet.Attributes;
using Closures;
using Closures.Anonymous;

namespace ClosureBenchmarks;

/// <summary>
/// Cost of building a callback, without calling it. Every benchmark
/// returns what it built, so the result escapes and the JIT can neither
/// drop the work nor stack-allocate the lambda.
/// </summary>
[MemoryDiagnoser]
public class CreationBenchmarks {
    int value = 100;

    [Benchmark(Baseline = true)]
    public Func<int> CapturingLambda() {
        var local = value;
        return () => local + 1;
    }

    [Benchmark]
    public ClosureFunc<int, int> ClosureFunc() => Closure.Func(value, static context => context + 1);

// Closures.Anonymous is obsolete, and covered until it is removed in 2.0.
#pragma warning disable CS0618
    [Benchmark]
    public AnonymousClosureFunc<int> AnonymousClosureFunc() =>
        AnonymousClosure.Func(value, static (int context) => context + 1);

    [Benchmark]
    public AnonymousClosureFunc<int> AnonymousClosureFunc_StructContext() =>
        AnonymousClosure.Func(new Point(value, value), static (Point context) => context.X + 1);
#pragma warning restore CS0618
}

/// <summary>A small user struct, which AnonymousValue cannot store unboxed.</summary>
public readonly record struct Point(int X, int Y);
