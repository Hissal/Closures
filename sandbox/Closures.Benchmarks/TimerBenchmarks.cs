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
    static int s_sum;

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
    public int Lambda_Int() {
        var local = value;
        actionTimer.Schedule(0f, () => s_sum += local);
        actionTimer.Advance(0f);
        return s_sum;
    }

    [Benchmark, BenchmarkCategory("int")]
    public int AnyClosure_Int() {
        closureTimer.Schedule(0f, value, static local => s_sum += local);
        closureTimer.Advance(0f);
        return s_sum;
    }
}