using System.Collections.Immutable;
using Closures.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ClosureTests;

/// <summary>Runs the generator and then the analyzer on small programs, as a compiler does.</summary>
[TestFixture]
[TestOf(typeof(LateCallAnalyzer))]
public class LateCallAnalyzerTest {
    const string IntFunc = "Closure.Func(1, static (int c, int arg) => arg > c)";

    /// <summary>Everything the user would see: compiler and analyzer warnings, without suppressed ones.</summary>
    static async Task<ImmutableArray<Diagnostic>> Analyze(string source) {
        var (output, fromGenerator) = ScopedOverloadGeneratorTest.Run(ScopedOverloadGeneratorTest.Compile(
            "using System.Linq; using System.Collections; using System.Threading.Tasks;\n" + source));
        Assert.That(fromGenerator, Is.Empty);

        var diagnostics = await output.WithAnalyzers([new LateCallAnalyzer()]).GetAllDiagnosticsAsync();
        return [.. diagnostics.Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)];
    }

    static string ScopedCall(string returnType) =>
        "class A { public " + returnType + " M(Func<int, bool> f) => throw new Exception(); } class C { void Use(A a) { a.M(" + IntFunc + ".Scoped()); } }";

    static string UseScopedCall(string returnType) =>
        "class A { public " + returnType + " M(Func<int, bool> f) => throw new Exception(); } class C { void Use(A a) { " + IntFunc + ".UseScoped(a, static (a, f) => a.M(f)); } }";

    [TestCase("Task")]
    [TestCase("Task<int>")]
    [TestCase("ValueTask")]
    [TestCase("ValueTask<int>")]
    [TestCase("IAsyncEnumerable<int>")]
    [TestCase("IAsyncEnumerator<int>")]
    [TestCase("IEnumerable")]
    [TestCase("IEnumerable<int>")]
    [TestCase("IEnumerable<int>?")]
    [TestCase("IEnumerator")]
    [TestCase("IEnumerator<int>")]
    [TestCase("IQueryable")]
    [TestCase("IQueryable<int>")]
    [TestCase("IOrderedEnumerable<int>")]
    public async Task DeferredResult_Warns(string returnType) {
        var scoped = await Analyze(ScopedCall(returnType));
        var useScoped = await Analyze(UseScopedCall(returnType));

        Assert.That(scoped.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CLOSURES002" }));
        Assert.That(useScoped.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CLOSURES002" }));
    }

    // Lists, arrays and strings implement IEnumerable, but they are complete when returned.
    [TestCase("void")]
    [TestCase("int")]
    [TestCase("string")]
    [TestCase("object")]
    [TestCase("List<int>")]
    [TestCase("int[]")]
    [TestCase("IReadOnlyList<int>")]
    [TestCase("Dictionary<int, Task>")]
    public async Task FinishedResult_DoesNotWarn(string returnType) {
        var scoped = await Analyze(ScopedCall(returnType));
        var useScoped = await Analyze(UseScopedCall(returnType));

        Assert.That(scoped, Is.Empty);
        Assert.That(useScoped, Is.Empty);
    }

    const string Callback = "async (int s, Func<int, bool> f) => { await Task.Yield(); f(s); }";

    static string UseScopedWith(string callback) =>
        "class C { async void OnUse(int s, Func<int, bool> f) { await Task.Yield(); f(s); } void Use() { " + IntFunc + ".UseScoped(1, " + callback + "); } }";

    [TestCase(Callback, "'Task'", TestName = "Async lambda")]
    [TestCase("(Action<int, Func<int, bool>>)(" + Callback + ")", "async void", TestName = "Async void lambda, cast")]
    [TestCase("new Action<int, Func<int, bool>>(" + Callback + ")", "async void", TestName = "Async void lambda, delegate creation")]
    [TestCase("use: (Action<int, Func<int, bool>>)async delegate (int s, Func<int, bool> f) { await Task.Yield(); f(s); }", "async void", TestName = "Async void anonymous method")]
    [TestCase("OnUse", "async void", TestName = "Async void method")]
    public async Task AsyncCallback_Warns(string callback, string reason) {
        var diagnostics = await Analyze(UseScopedWith(callback));

        Assert.That(diagnostics.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CLOSURES002" }));
        Assert.That(diagnostics[0].GetMessage(), Does.Contain(reason));
    }

    [TestCase("(s, f) => { f(s); }", TestName = "Action callback")]
    [TestCase("(s, f) => { Action other = async () => await Task.Yield(); other(); f(s); }", TestName = "Async void lambda inside the callback")]
    public async Task SynchronousCallback_DoesNotWarn(string callback) =>
        Assert.That(await Analyze(UseScopedWith(callback)), Is.Empty);

    [Test]
    public async Task LazyLinq_Warns_AndConsumedInsideCallback_DoesNot() {
        const string use = "class C { object Use(int[] a) => " + IntFunc + ".UseScoped(a, static (a, f) => ";

        var lazy = await Analyze(use + "a.Where(f)).ToList(); }");
        var consumed = await Analyze(use + "a.Where(f).ToList()); }");

        Assert.That(lazy.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CLOSURES002" }));
        Assert.That(consumed, Is.Empty);
    }

    [Test]
    public async Task Warning_IsOnMethodName_AndSaysWhatToUse() {
        var diagnostic = (await Analyze(ScopedCall("Task<int>"))).Single();

        var span = diagnostic.Location.SourceSpan;
        Assert.That(diagnostic.Location.SourceTree!.ToString().Substring(span.Start, span.Length), Is.EqualTo("M"));
        Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Warning));
        Assert.That(diagnostic.GetMessage(), Does.StartWith("'M' returns 'Task<int>'")
            .And.Contain("ObjectDisposedException").And.Contain("different closure")
            .And.Contain("inside the UseScoped callback").And.Contain("Once()").And.Contain("ToAction()").And.Contain("ToFunc()"));
    }

    [Test]
    public async Task Pragma_SuppressesWarning() {
        const string start = "class A { public Task M(Func<int, bool> f) => Task.FromResult(f(1)); } class C { void Use(A a) {\n";
        const string calls = "a.M(" + IntFunc + ".Scoped());\n" + IntFunc + ".UseScoped(a, static (a, f) => a.M(f));\n";

        var suppressed = await Analyze(start + "#pragma warning disable CLOSURES002\n" + calls + "#pragma warning restore CLOSURES002\n} }");
        var restored = await Analyze(start + "#pragma warning disable CLOSURES002\n#pragma warning restore CLOSURES002\n" + calls + "} }");

        Assert.That(suppressed, Is.Empty);
        Assert.That(restored, Has.Length.EqualTo(2));
    }

    // Methods the warning does not apply to.

    [TestCase("class X { public Task Scoped() => Task.CompletedTask; public Task UseScoped(int s, Func<int, Task> f) => f(s); } class C { Task M(Task t) => t; void Use(X x) { M(x.Scoped()); x.UseScoped(1, s => Task.CompletedTask); } }",
        TestName = "Scoped and UseScoped of another library")]
    [TestCase("class C { Task M(Action<int> a) => Task.CompletedTask; Task M(Scoped<ClosureAction<int, int>> s) => M(s.Closure.ToAction()); void Use() { M(Closure.Action(1, static (int c, int arg) => { }).Scoped()); } }",
        TestName = "Overload written by hand converts the closure")]
    [TestCase("class A { public Task M(Func<int, bool> f) => throw new Exception(); } class C { void Use(A a) { a.M(" + IntFunc + ".ToFunc()); a.M(" + IntFunc + ".Once()); } }",
        TestName = "Safe conversions")]
    [TestCase("class C { void Use() { " + IntFunc + ".UseScoped((Action)(async () => await Task.Yield()), static (state, f) => { state(); f(1); }); } }",
        TestName = "Async void delegate as the state")]
    [TestCase("static class ClosuresScopedOverloads { public static Task M(int i) => Task.CompletedTask; } class C { void Use() { ClosuresScopedOverloads.M(1); } }",
        TestName = "Class that happens to be named like the generated one")]
    public async Task OtherCalls_DoNotWarn(string source) => Assert.That(await Analyze(source), Is.Empty);
}