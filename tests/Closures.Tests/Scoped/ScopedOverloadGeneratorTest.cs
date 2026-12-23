using System.Collections.Immutable;
using Closures;
using Closures.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ClosureTests;

/// <summary>Runs the generator on small programs, as C# 9, the version Unity uses.</summary>
[TestFixture]
[TestOf(typeof(ScopedOverloadGenerator))]
public class ScopedOverloadGeneratorTest {
    static readonly CSharpParseOptions s_parseOptions = new(LanguageVersion.CSharp9);

    static readonly ImmutableArray<MetadataReference> s_references = [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path).StartsWith("System.") || Path.GetFileName(path) is "netstandard.dll" or "mscorlib.dll")
            .Append(typeof(Closure).Assembly.Location)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    internal static CSharpCompilation Compile(string source, string name = "App", params MetadataReference[] more) => CSharpCompilation.Create(
        name,
        [CSharpSyntaxTree.ParseText("using System; using System.Collections.Generic; using Closures;\n" + source, s_parseOptions, path: "App.cs")],
        s_references.AddRange(more),
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    static GeneratorDriver CreateDriver() => CSharpGeneratorDriver.Create(
        [new ScopedOverloadGenerator().AsSourceGenerator()],
        parseOptions: s_parseOptions,
        driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    internal static (Compilation Output, ImmutableArray<Diagnostic> FromGenerator) Run(CSharpCompilation compilation) {
        CreateDriver().RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        return (output, diagnostics);
    }

    static void AssertCompiles(string source) {
        var (output, fromGenerator) = Run(Compile(source));

        Assert.That(fromGenerator, Is.Empty);
        Assert.That(output.GetDiagnostics().Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning), Is.Empty,
            string.Join("\n", output.SyntaxTrees.Skip(1)));
    }

    const string IntAction = "Closure.Action(1, static (int c, int arg) => { }).Scoped()";

    // Calls that should work and are hard to write as code in ScopedTest.

    [TestCase("class C { internal void M(Action<int> a) { } void Use() => this.M(" + IntAction + "); }", TestName = "Receiver is this")]
    [TestCase("namespace N { class B { public void M(Action<int> a) { } } } namespace Other { class D : N.B { } class C { void Use(D d) => d.M(" + IntAction + "); } }", TestName = "Inherited method")]
    [TestCase("interface I { void M(Action<int> a); } class C { void Use(I i) => i.M(" + IntAction + "); }", TestName = "Interface")]
    [TestCase("readonly struct S { public void M(Action<int> a) { } } class C { void Use(S s) => s.M(" + IntAction + "); }", TestName = "Readonly struct")]
    [TestCase("namespace Ext { static class E { public static void M(this string s, Action<int> a) { } } } namespace N { using Ext; class C { void Use() => \"\".M(" + IntAction + "); } }", TestName = "Extension method")]
    [TestCase("class A { public void M(string s, Action<int> a) { } public void M(int i, Action<int> a) { } } class C { void Use(A a) { a.M(1, " + IntAction + "); a.M(\"\", " + IntAction + "); } }", TestName = "Overloads differing in another parameter")]
    [TestCase("class A { public void M(Action<(int x, int y)> a) { } } class C { void Use(A a) => a.M(Closure.Action(1, static (int c, (int x, int y) p) => { }).Scoped()); }", TestName = "Tuple argument")]
    [TestCase("class C { void Use(List<(int a, int b)> l, List<(int x, int y)> r) { l.ForEach(Closure.Action(1, static (int c, (int, int) p) => { }).Scoped()); r.ForEach(Closure.Action(1, static (int c, (int, int) p) => { }).Scoped()); } }", TestName = "Receivers differing only in tuple names")]
    [TestCase("class A { public void M(Action<int> @event, int @class) { } } namespace @namespace { class C { void Use(A a) => a.M(" + IntAction + ", 1); } }", TestName = "Keywords as names")]
    [TestCase("class C { class Private { } void Use(List<int> l) => l.ForEach(Closure.Action(new Private(), static (Private c, int arg) => { }).Scoped()); }", TestName = "Private context type")]
    [TestCase("class A { public void M(Action<string?> a) { } } class C { void Use(A a) => a.M(Closure.Action(1, static (int c, string? s) => { }).Scoped()); }", TestName = "Nullable argument")]
    [TestCase("class C { void M(Scoped<ClosureAction<int, int>> a) { } void M(Action<int> a) { } void Use() => M(" + IntAction + "); }", TestName = "Overload written by hand")]
    public void SupportedCall_Compiles(string source) => AssertCompiles(source);

    [Test]
    public void NullableResult_KeepsItsWarning() {
        var (output, _) = Run(Compile("""
            class A { public string? M(Action<int> a) => null; }
            class C { int Use(A a) => a.M(Closure.Action(1, static (int c, int arg) => { }).Scoped()).Length; }
            """));

        Assert.That(output.GetDiagnostics().Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning).Select(diagnostic => diagnostic.Id),
            Is.EqualTo(new[] { "CS8602" }));
    }

    [Test]
    public void ProjectsThatSeeEachOthersInternals_DoNotClash() {
        const string use = " { class User { void Use(List<int> l) => l.ForEach(" + IntAction + "); } }";
        var (library, _) = Run(Compile("[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"Tests\")] namespace Library" + use, "Library"));
        var (tests, _) = Run(Compile("namespace Tests" + use, "Tests", library.ToMetadataReference()));

        Assert.That(tests.GetDiagnostics().Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning), Is.Empty);
    }

    // Calls that cannot work.

    [TestCase("class C { void Use(int[] a) => Array.ForEach(a, " + IntAction + "); }", "static", TestName = "Static method")]
    [TestCase("class A { public void M<T>(T t, Action<int> a) { } } class C { void Use(A a) => a.M(\"\", " + IntAction + "); }", "'M' is generic", TestName = "Generic method")]
    [TestCase("class A { public void M<T>(Action<T> a) { } } class C { void Use(A a) => a.M(" + IntAction + "); }", "'M' is generic", TestName = "Generic delegate parameter")]
    [TestCase("class C { internal void M(Action<int> a) { } void Use() => M(" + IntAction + "); }", "no receiver", TestName = "No receiver")]
    [TestCase("class B { internal void M(Action<int> a) { } } class C : B { void Use() => base.M(" + IntAction + "); }", "'base.M'", TestName = "Base call")]
    [TestCase("class C { void M(Action<int> a) { } void Use() => this.M(" + IntAction + "); }", "private or protected", TestName = "Private method")]
    [TestCase("class C { class P { public void M(Action<int> a) { } } void Use(P p) => p.M(" + IntAction + "); }", "private or protected", TestName = "Private receiver type")]
    [TestCase("struct S { public void M(Action<int> a) { } } class C { void Use(S s) => s.M(" + IntAction + "); }", "struct", TestName = "Mutable struct")]
    [TestCase("class C<T> { void Use(List<T> l) => l.ForEach(Closure.Action(1, static (int c, T arg) => { }).Scoped()); }", "type parameter 'T'", TestName = "Type parameter")]
    [TestCase("class A { public A(Action<int> a) { } } class C { A Use() => new A(" + IntAction + "); }", "constructor", TestName = "Constructor")]
    [TestCase("class A { public void M(Action<string> a) { } } class C { void Use(A a) => a.M(" + IntAction + "); }", "no method with this name", TestName = "Other delegate signature")]
    [TestCase("class C { void Use(List<int> l) => l.RemoveAll(Closure.Func(1, static (c, n) => n == c).Scoped()); }", "cannot be inferred", TestName = "Closure type not inferred")]
    public void UnsupportedCall_IsReported_AndNamesUseScoped(string source, string reason) {
        var (output, fromGenerator) = Run(Compile(source));

        Assert.That(fromGenerator.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CLOSURES001" }));
        Assert.That(fromGenerator[0].GetMessage(), Does.Contain(reason).And.Contain("UseScoped"));
        Assert.That(fromGenerator[0].Severity, Is.EqualTo(DiagnosticSeverity.Error));
        Assert.That(fromGenerator[0].Location.GetLineSpan().StartLinePosition.Line, Is.EqualTo(1));
        Assert.That(output.SyntaxTrees.Count(), Is.EqualTo(1), "Nothing should be generated.");
    }

    [Test]
    public void ScopedFromAnotherLibrary_IsIgnored() {
        var (output, fromGenerator) = Run(Compile(
            "class X { public int Scoped() => 1; } class A { public void M(int i) { } } class C { void Use(A a, X x) => a.M(x.Scoped()); }"));

        Assert.That(fromGenerator, Is.Empty);
        Assert.That(output.SyntaxTrees.Count(), Is.EqualTo(1));
    }

    // Caching: the generator runs on every key press in an editor.

    [TestCase("class Unrelated { }", true)]
    [TestCase("class More { void Use(List<string> l) => l.ForEach(Closure.Action(1, static (int c, string s) => { }).Scoped()); }", false)]
    public void Edit_RegeneratesOutput_OnlyWhenOverloadsChange(string added, bool cached) {
        var before = Compile("class C { void Use(List<int> l) => l.ForEach(" + IntAction + "); }");
        var after = before.ReplaceSyntaxTree(before.SyntaxTrees[0], CSharpSyntaxTree.ParseText(
            before.SyntaxTrees[0].ToString().Replace("\nclass C", "\n// moved\n" + added + "\nclass C"), s_parseOptions, path: "App.cs"));

        var result = CreateDriver().RunGenerators(before).RunGenerators(after).GetRunResult().Results.Single();

        var reasons = result.TrackedSteps[ScopedOverloadGenerator.OverloadsStep]
            .Concat(result.TrackedOutputSteps.SelectMany(step => step.Value))
            .SelectMany(step => step.Outputs).Select(output => output.Reason).ToArray();
        Assert.That(reasons, Is.Not.Empty);
        Assert.That(reasons.All(reason => reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged), Is.EqualTo(cached),
            string.Join(", ", reasons));
    }
}