using Closures.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ClosureTests;

/// <summary>
/// Runs the generator and then the analyzers on small programs, and reads everything the user
/// would see. Which of them reports a call does not matter, only that exactly one does.
/// </summary>
[TestFixture]
[TestOf(typeof(IndirectScopedAnalyzer))]
public class IndirectScopedAnalyzerTest {
    const string IntAction = "Closure.Action(1, static (int c, int arg) => { }).Scoped()";
    const string TextAction = "Closure.Action(\"\", static (string c, int arg) => { }).Scoped()";

    static async Task<Diagnostic[]> Report(string source) {
        var (output, fromGenerator) = ScopedOverloadGeneratorTest.Run(ScopedOverloadGeneratorTest.Compile(source));
        var others = await output.WithAnalyzers([new IndirectScopedAnalyzer(), new LateCallAnalyzer()]).GetAllDiagnosticsAsync();
        return [.. fromGenerator.Concat(others).Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)];
    }

    static Diagnostic[] Ours(IEnumerable<Diagnostic> diagnostics) =>
        [.. diagnostics.Where(diagnostic => !diagnostic.Id.StartsWith("CS"))];

    const string Api = "class A { public void M(Action<int> a, Action<int>? b = null) { } public static void S(Action<int> a, Action<int> b) { } } ";

    [TestCase("var s = " + IntAction + "; a.M(s);", TestName = "Variable")]
    [TestCase("var s = " + IntAction + "; a.M((s));", TestName = "Variable, parenthesised")]
    [TestCase("Scoped<ClosureAction<int, int>> s = b ? " + IntAction + " : " + IntAction + "; if (b) { a.M(s); }", TestName = "Variable with a declared type")]
    [TestCase("var s = " + IntAction + "; var t = s; a.M(t);", TestName = "Alias of a variable")]
    [TestCase("Scoped<ClosureAction<int, int>> s; if (b) s = " + IntAction + "; else s = " + IntAction + "; a.M(s);", TestName = "Variable assigned later")]
    [TestCase("a.M(b ? " + IntAction + " : " + IntAction + ");", TestName = "Conditional")]
    [TestCase("a.M(b ? " + IntAction + " : " + TextAction + ");", TestName = "Conditional with different context types")]
    [TestCase("a.M(b switch { true => " + IntAction + ", false => " + IntAction + " });", TestName = "Switch expression")]
    [TestCase("a.M(b switch { true => (" + IntAction + "), false => " + TextAction + " });", TestName = "Switch expression with different context types")]
    [TestCase("var s = " + IntAction + "; var t = " + IntAction + "; a.M(b ? s : t);", TestName = "Conditional between variables")]
    [TestCase("var s = " + IntAction + "; var t = " + TextAction + "; a.M(b ? s : t);", TestName = "Conditional between variables with different context types")]
    [TestCase("var s = " + IntAction + "; var t = " + IntAction + "; a.M(s, t);", TestName = "Two variables")]
    [TestCase("var s = " + IntAction + "; a.M(s, " + IntAction + ");", TestName = "Variable beside a direct closure")]
    [TestCase("var s = " + IntAction + "; A.S(s, " + IntAction + ");", TestName = "Variable beside a direct closure, static method")]
    [TestCase("a.M(ClosureExtensions.Scoped(Closure.Action(1, static (int c, int arg) => { })));", TestName = "Scoped called as a static method")]
    [TestCase("Action f = () => { var s = " + IntAction + "; a.M(s); };", TestName = "Inside a lambda")]
    [TestCase("A? n = a; var s = " + IntAction + "; n?.M(s);", TestName = "Conditional access")]
    [TestCase("var s = " + IntAction + "; new A().ToString().Equals(s);", TestName = "Method that takes no delegate")]
    public async Task IndirectScoped_IsReportedOnce(string use) {
        var reported = Ours(await Report(Api + "class C { void Use(A a, bool b) { " + use + " } }"));

        Assert.That(reported.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CLOSURES001" }));
        Assert.That(reported[0].GetMessage(), Does.Contain("write closure.Scoped() directly as the argument"));
        Assert.That(reported[0].Severity, Is.EqualTo(DiagnosticSeverity.Error));
    }

    [Test]
    public async Task VariableBesideClosureWhoseTypeIsNotInferred_IsReportedOnce() {
        var reported = Ours(await Report(
            "class A { public void M(Action<int> a, Func<int, bool> f) { } } class C { void Use(A a) { var s = " + IntAction + "; a.M(s, Closure.Func(1, static (c, n) => n == c).Scoped()); } }"));

        Assert.That(reported.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CLOSURES001" }));
        Assert.That(reported[0].GetMessage(), Does.Contain("cannot be inferred"));
    }

    [Test]
    public async Task ParameterOfTypeScoped_IsReported() {
        var reported = Ours(await Report(Api + "class C { void Use(A a, Scoped<ClosureAction<int, int>> s) => a.M(s); }"));

        Assert.That(reported.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CLOSURES001" }));
    }

    [TestCase("var s = " + IntAction + "; new A(s);", TestName = "Constructor given a variable")]
    [TestCase("var s = " + IntAction + "; A a = new(s);", TestName = "Target-typed constructor given a variable")]
    [TestCase("new A(" + IntAction + ");", TestName = "Constructor given a direct closure")]
    public async Task Constructor_IsReportedOnce(string use) {
        var reported = Ours(await Report("class A { public A(Action<int> a) { } } class C { void Use() { " + use + " } }"));

        Assert.That(reported.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CLOSURES001" }));
        Assert.That(reported[0].GetMessage(), Does.Contain("an overload cannot be added to a constructor"));
    }

    [Test]
    public async Task VariableGivenToSeveralCalls_IsReportedForEach() {
        var reported = Ours(await Report("class C { void Use(List<int> l) {\nvar s = " + IntAction + ";\nl.ForEach(s);\nl.ForEach(s); } }"));

        Assert.That(reported.Select(diagnostic => (diagnostic.Id, diagnostic.Location.GetLineSpan().StartLinePosition.Line)),
            Is.EquivalentTo(new[] { ("CLOSURES001", 3), ("CLOSURES001", 4) }));
    }

    [Test]
    public async Task UnrelatedOverloadThatTakesScoped_DoesNotHideTheReport() {
        var reported = Ours(await Report(
            "class A { public void M(Action<int> a) { } public void M(Scoped<ClosureAction<int, int>> s, int x, int y) { } } class C { void Use(A a) { var s = " + IntAction + "; a.M(s); } }"));

        Assert.That(reported.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CLOSURES001" }));
    }

    [Test]
    public async Task OverloadGeneratedForAnotherClosureType_DoesNotHideTheReport() {
        var reported = Ours(await Report(
            "class A { public void M(Action<int> a) { } public void M(Action<string> a) { } } class C { void Use(A a) { a.M(" + IntAction + "); var s = Closure.Action(1, static (int c, string arg) => { }).Scoped(); a.M(s); } }"));

        Assert.That(reported.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CLOSURES001" }));
    }

    // A variable works wherever an overload that takes it exists.

    [TestCase("class C { void Use(List<int> l) { var s = " + IntAction + "; l.ForEach(s); l.ForEach(" + IntAction + "); } }", TestName = "Variable, overload generated for a direct call")]
    [TestCase("class C { void Use(List<int> l, bool b) { l.ForEach(b ? " + IntAction + " : " + IntAction + "); l.ForEach(" + IntAction + "); } }", TestName = "Conditional, overload generated for a direct call")]
    [TestCase("class C { void M(Scoped<ClosureAction<int, int>> a) { } void M(Action<int> a) { } void Use(bool b) { var s = " + IntAction + "; M(s); M(b ? s : " + IntAction + "); _ = nameof(s); } }", TestName = "Variable, overload written by hand")]
    [TestCase("class A { public A(Scoped<ClosureAction<int, int>> a) { } } class C { void Use() { var s = " + IntAction + "; new A(s); } }", TestName = "Variable, constructor written by hand")]
    [TestCase("readonly ref struct SafeCallback { public static implicit operator SafeCallback(Scoped<ClosureAction<int, int>> s) => default; } class A { public void M(SafeCallback safe, Action<int> action) { } } class C { void Use(A a) { var s = " + IntAction + "; a.M(s, " + IntAction + "); } }", TestName = "Variable, parameter that converts from Scoped")]
    public async Task IndirectScopedThatBinds_IsNotReported(string source) => Assert.That(await Report(source), Is.Empty);

    [TestCase("class C { void M(Scoped<ClosureAction<int, int>> a, int i) { } void Use() { var s = " + IntAction + "; M(s, \"\"); } }", TestName = "Other argument wrong, overload written by hand")]
    [TestCase("class C { void M<T>(Scoped<ClosureAction<T, int>> a, int i) { } void Use() { var s = " + IntAction + "; M(s, \"\"); } }", TestName = "Other argument wrong, generic overload written by hand")]
    [TestCase("class X { public int Scoped() => 1; } class C { void M(string t) { } void Use(X x) { var s = x.Scoped(); M(s); } }", TestName = "Scoped of another library")]
    public async Task OtherErrors_AreLeftToTheCompiler(string source) =>
        Assert.That((await Report(source)).Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CS1503" }));
}