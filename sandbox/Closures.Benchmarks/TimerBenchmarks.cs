using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using ClosureSandbox;

namespace ClosureBenchmarks;

/// <summary>
/// The ship gate for <c>AnyClosure</c> (issue #38): schedule one callback on the
/// sandbox timer and fire it, once with <see cref="ClosureTimer"/> storing an
/// <c>AnyClosureAction</c>, once with <see cref="ActionTimer"/> storing a capturing
/// lambda. The timers' lists keep their capacity, so after the first run nothing
/// in them grows.
/// </summary>
[MemoryDiagnoser]
[CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class TimerBenchmarks {
    readonly ClosureTimer closureTimer = new();
    readonly ActionTimer actionTimer = new();
    int value = 100;
    int fired;

    [Benchmark(Baseline = true), BenchmarkCategory("this")]
    public int Lambda_This() {
        actionTimer.Schedule(0f, () => fired++);
        actionTimer.Advance(0f);
        return fired;
    }

    [Benchmark, BenchmarkCategory("this")]
    public int AnyClosure_This() {
        closureTimer.Schedule(0f, this, static self => self.fired++);
        closureTimer.Advance(0f);
        return fired;
    }

    [Benchmark(Baseline = true), BenchmarkCategory("int")]
    public void Lambda_Int() {
        var local = value;
        actionTimer.Schedule(0f, () => Use(local));
        actionTimer.Advance(0f);
    }

    [Benchmark, BenchmarkCategory("int")]
    public void AnyClosure_Int() {
        closureTimer.Schedule(0f, value, static local => Use(local));
        closureTimer.Advance(0f);
    }

    /// <summary>Takes the context, so the callback captures only an <c>int</c>.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Use(int value) { }
}