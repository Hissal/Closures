using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;
using Closures;
using Closures.Anonymous;

namespace ClosureBenchmarks;

/// <summary>
/// The case the library exists for: hand some state to code that calls
/// you back. Each benchmark builds the callback and passes it to a method
/// the JIT may not inline, as a real API would be, so nothing can be
/// folded away and a capturing lambda really escapes to the heap.
/// </summary>
/// <remarks>
/// "StaticLambdaWithState" is the plain .NET answer to the same problem
/// (a static lambda plus a state argument, as in
/// <c>ConcurrentDictionary.GetOrAdd(key, factory, arg)</c>); it needs no
/// library and is the fair baseline for <see cref="ClosureFunc{TContext,TResult}"/>.
/// </remarks>
[MemoryDiagnoser]
public class CallbackBenchmarks {
    int value = 100;
    readonly Receiver receiver = new();

    [Benchmark(Baseline = true)]
    public int CapturingLambda() {
        var local = value;
        return Call(() => local + 1);
    }

    [Benchmark]
    public int StaticLambdaWithState() => Call(static state => state + 1, value);

    [Benchmark]
    public int ClosureFunc() => Call(Closure.Func(value, static context => context + 1));

    /// <summary>The same closure, for a method that only takes a plain delegate.</summary>
    [Benchmark]
    public int ClosureFuncUseScoped() =>
        Closure.Func(value, static context => context + 1)
            .UseScoped(0, static (_, callback) => Call(callback));

    /// <summary>The same, through the overload the source generator adds.</summary>
    [Benchmark]
    public int ClosureFuncScoped() =>
        receiver.Call(Closure.Func(value, static context => context + 1).Scoped());

    /// <summary>The same, for a method that calls the delegate exactly once.</summary>
    [Benchmark]
    public int ClosureFuncOnce() =>
        Call(Closure.Func(value, static context => context + 1).Once());

// Closures.Anonymous is obsolete, and covered until it is removed in 2.0.
#pragma warning disable CS0618
    [Benchmark]
    public int AnonymousClosureFunc() =>
        Call(AnonymousClosure.Func(value, static (int context) => context + 1));
#pragma warning restore CS0618

    [Benchmark]
    public int AnyClosureFunc() => Call(AnyClosure.Func(value, static context => context + 1));

    /// <summary>An instance method, as the generator cannot add an overload to a static one.</summary>
    internal sealed class Receiver {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public int Call(Func<int> callback) => callback();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Call(Func<int> callback) => callback();

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Call<TState>(Func<TState, int> callback, TState state) => callback(state);

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Call<TContext>(ClosureFunc<TContext, int> closure) => closure.Invoke();

#pragma warning disable CS0618
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Call(AnonymousClosureFunc<int> closure) => closure.Invoke();
#pragma warning restore CS0618

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Call(AnyClosureFunc<int> closure) => closure.Invoke();
}
