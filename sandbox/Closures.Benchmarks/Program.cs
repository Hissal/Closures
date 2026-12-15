using BenchmarkDotNet.Running;

namespace ClosureBenchmarks;

/// <summary>
/// Pick benchmarks on the command line, e.g.
/// <c>dotnet run -c Release -- --filter '*Invocation*'</c>.
/// With no arguments BenchmarkDotNet asks which ones to run.
/// </summary>
public static class Program {
    public static void Main(string[] args) =>
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
}
