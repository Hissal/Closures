using System.Collections.Immutable;
using System.Reflection;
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
    static readonly CSharpParseOptions s_latest = new(LanguageVersion.Latest);

    static readonly ImmutableArray<MetadataReference> s_references = [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path).StartsWith("System.") || Path.GetFileName(path) is "netstandard.dll" or "mscorlib.dll" or "Microsoft.CSharp.dll")
            .Append(typeof(Closure).Assembly.Location)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    internal static CSharpCompilation Compile(string source, string name = "App", params MetadataReference[] more) => Compile(source, s_parseOptions, name, more);

    static CSharpCompilation Compile(string source, CSharpParseOptions parseOptions, string name = "App", params MetadataReference[] more) => CSharpCompilation.Create(
        name,
        [CSharpSyntaxTree.ParseText("using System; using System.Collections.Generic; using Closures;\n" + source, parseOptions, path: "App.cs")],
        s_references.AddRange(more),
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    static GeneratorDriver CreateDriver(CSharpParseOptions? parseOptions = null) => CSharpGeneratorDriver.Create(
        [new ScopedOverloadGenerator().AsSourceGenerator()],
        parseOptions: parseOptions ?? s_parseOptions,
        driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    internal static (Compilation Output, ImmutableArray<Diagnostic> FromGenerator) Run(CSharpCompilation compilation) {
        CreateDriver((CSharpParseOptions)compilation.SyntaxTrees[0].Options).RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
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
    [TestCase("class C { void Use(List<int> l) => l.ForEach(((" + IntAction + "))); }", TestName = "Parenthesised")]
    [TestCase("class C { void M(Scoped<ClosureAction<int, int>> a) { } void M(Action<int> a) { } void Use(bool b) { var s = " + IntAction + "; M(s); M(b ? s : " + IntAction + "); _ = nameof(s); } }", TestName = "Overload written by hand, given a variable or a conditional")]
    [TestCase("class A { public A(Scoped<ClosureAction<int, int>> a) { } } class C { void Use() { new A(" + IntAction + "); var s = " + IntAction + "; new A(s); } }", TestName = "Constructor written by hand")]
    [TestCase("class A { public void M(Scoped<ClosureAction<int, int>> s, Action<int> a) { } } class C { void Use(A a) { var s = " + IntAction + "; a.M(s, " + IntAction + "); } }", TestName = "Variable for a parameter that takes Scoped")]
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

    // Caller info: the called method must see the user's call, not the generated one.

    /// <summary>Checks that the generated code compiles without warnings, then runs <c>C.Use()</c>.</summary>
    static object? RunUse(Compilation output) {
        Assert.That(output.GetDiagnostics().Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning), Is.Empty,
            string.Join("\n", output.SyntaxTrees.Skip(1)));
        using var stream = new MemoryStream();
        Assert.That(output.Emit(stream).Success, Is.True);
        return Assembly.Load(stream.ToArray()).GetType("C")!.GetMethod("Use")!.Invoke(null, null);
    }

    const string CallerInfoUsings = "using System.Runtime.CompilerServices; using Closure = Closures.Closure; ";

    [TestCase("class A { public string M(Action<int> a, [CallerMemberName] string m = \"\") => m; } public class C { public static string Use() { var a = new A(); return a.M(" + IntAction + ") + a.M(" + IntAction + ", \"x\") + a.M(m: \"y\", a: " + IntAction + "); } }",
        "Usexy", TestName = "Argument passed in one call and not in another")]
    [TestCase("class A { public string M(Action<int> a, string tag = \"t\", [CallerMemberName] string m = \"\") => tag + m; } public class C { public static string Use() { var a = new A(); return a.M(" + IntAction + ") + a.M(" + IntAction + ", \"x\"); } }",
        "tUsexUse", TestName = "Other optional parameter of the same type")]
    [TestCase("class A { public string M(int i = 3, [CallerMemberName] string m = \"\", Action<int>? a = null, Action<int>? b = null) => i + m + (b is null); } public class C { public static string Use() { var a = new A(); return a.M(a: " + IntAction + ") + a.M(4, \"x\", b: " + IntAction + ") + a.M(5, \"y\", " + IntAction + ", " + IntAction + "); } }",
        "3UseTrue4xFalse5yFalse", TestName = "Closure after optional parameters")]
    [TestCase("class A { public string M(Action<int> a, [CallerMemberName] string m = \"\", params string[] names) => m + names.Length; } public class C { public static string Use() { var a = new A(); return a.M(" + IntAction + ") + a.M(" + IntAction + ", \"x\", \"y\", \"z\"); } }",
        "Use0x2", TestName = "Params after caller info")]
    [TestCase("static class E { public static string M(this string s, Action<int> a, [CallerMemberName] string m = \"\") => s + m; } public class C { public static string Use() => \"s\".M(" + IntAction + "); }",
        "sUse", TestName = "Caller info of an extension method")]
    public void CallerInfo_IsForwarded(string source, string expected) {
        var (output, fromGenerator) = Run(Compile(CallerInfoUsings + source));

        Assert.That(fromGenerator, Is.Empty);
        Assert.That(RunUse(output), Is.EqualTo(expected));
    }

    [TestCase("bool", "true")]
    [TestCase("char", "'\\''")]
    [TestCase("string?", "null")]
    [TestCase("string", "\"a\\\"\\n\\\\\"")]
    [TestCase("byte", "200")]
    [TestCase("int", "int.MinValue")]
    [TestCase("long", "long.MinValue")]
    [TestCase("ulong", "ulong.MaxValue")]
    [TestCase("float", "-1.5f")]
    [TestCase("float", "float.NaN")]
    [TestCase("double", "double.NegativeInfinity")]
    [TestCase("double", "1e300")]
    [TestCase("decimal", "-1.50m")]
    [TestCase("int?", "null")]
    [TestCase("int?", "5")]
    [TestCase("DayOfWeek", "DayOfWeek.Friday")]
    [TestCase("DayOfWeek?", "DayOfWeek.Friday")]
    [TestCase("DateTime", "default")]
    [TestCase("object?", "null")]
    [TestCase("Action<int>?", "null")]
    public void CallerInfo_KeepsOtherDefaults(string type, string value) {
        var (output, _) = Run(Compile(CallerInfoUsings
            + "class A { public object? M(Action<int> a, " + type + " x = " + value + ", [CallerMemberName] string m = \"\") => m == \"Use\" ? x : m; } "
            + "public class C { public static object? Use() { object? expected = (" + type + ")(" + value + "); return Equals(new A().M(" + IntAction + "), expected); } }"));

        Assert.That(RunUse(output), Is.True, output.SyntaxTrees.Last().ToString());
    }

    [Test]
    public void OmittedDynamicParameter_KeepsTheCallStatic() {
        var (output, _) = Run(Compile(CallerInfoUsings
            + "class A { public string M(Action<int> a, dynamic? x = null, [CallerMemberName] string m = \"\") => \"dynamic\"; public string M(Action<int> a, string? x, string m = \"\") => \"string\"; } "
            + "public class C { public static string Use() => new A().M(" + IntAction + ") + new A().M(_ => { }); }"));

        Assert.That(RunUse(output), Is.EqualTo("dynamicdynamic"));
    }

    // With all their optional parameters, overloads for two methods can get equal signatures.

    [TestCase("public string M(Action<int> a, int x = 1, [CallerMemberName] string caller = \"\") => \"x\" + x; public string M(D a, int y = 2, [CallerMemberName] string user = \"\") => user + y;", "a.M(" + IntAction + ", x: 3) + a.M(" + IntAction + ", user: \"b\")",
        "x3b2", TestName = "Equal signatures, other delegate type")]
    [TestCase("public string M(Action<int> a, int x = 1, [CallerMemberName] string caller = \"\", params object[] rest) => \"x\" + x; public string M(Action<int> a, int y = 2, string label = \"\", bool flag = false) => label + y;", "a.M(" + IntAction + ", x: 1) + a.M(" + IntAction + ", y: 3, label: \"B\")",
        "x1B3", TestName = "Equal signatures, one with params")]
    [TestCase("public string M(Action<int> a, int x = 1, [CallerMemberName] string c = \"\") => \"x\" + x; public string M(D a, int y = 2, string z = \"\", int w = 0) => z + y;", "a.M(" + IntAction + ", x: 3) + a.M(" + IntAction + ", y: 1, z: \"b\")",
        "x3b1", TestName = "Equal signatures, different lengths")]
    [TestCase("public string M(Action<int> a, int x = 1, [CallerMemberName] string c = \"\") => \"x\" + x + c; public string M(D a, int y = 2, string z = \"\", int w = 0) => z + y;", "a.M(" + IntAction + ", x: 3)",
        "x3Use", TestName = "Possible collision that no call causes")]
    [TestCase("public string M(Action<int> a, [CallerMemberName] string caller = \"\") => caller; public string M<T>(Action<T> a, [CallerMemberName] string caller = \"\") => \"generic\";", "a.M(" + IntAction + ")",
        "Use", TestName = "Generic overload beside it")]
    [TestCase("public string M(Action<int> a, int value = 0, [CallerMemberName] string caller = \"\") => caller; public string M(Action<int> a, ref int value, [CallerMemberName] string caller = \"\") => \"ref\" + caller;", "a.M(" + IntAction + ") + a.M(" + IntAction + ", ref i)",
        "UserefUse", TestName = "Overloads that differ in ref")]
    [TestCase("public string M(Action<int> a, int x, [CallerMemberName] string c = \"\") => \"x\" + x; public string M(D a, int y, string z) => z + y; public string M(Action<int> a, [CallerLineNumber] int l = 0) => \"l\";", "a.M(" + IntAction + ") + a.M(" + IntAction + ", x: 3) + a.M(" + IntAction + ", y: 1, z: \"b\")",
        "lx3b1", TestName = "Equal signatures again after the first are resolved")]
    public void OverloadsBesideEachOther_EachReachTheirMethod(string methods, string calls, string expected) {
        var (output, fromGenerator) = Run(Compile(CallerInfoUsings
            + "delegate void D(int i); class A { " + methods + " } public class C { public static string Use() { var a = new A(); int i = 0; _ = i; return " + calls + "; } }"));

        Assert.That(fromGenerator, Is.Empty);
        Assert.That(RunUse(output), Is.EqualTo(expected));
    }

    [Test]
    public void ReceiversDifferingOnlyInTupleNames_KeepCallerInfo() {
        var (output, fromGenerator) = Run(Compile(CallerInfoUsings
            + "class A<T> { public string M(Action<int> a, [CallerMemberName] string m = \"\") => m; } "
            + "public class C { public static string Use() => new A<(int a, int b)>().M(" + IntAction + ") + new A<(int x, int y)>().M(" + IntAction + "); }"));

        Assert.That(fromGenerator, Is.Empty);
        Assert.That(RunUse(output), Is.EqualTo("UseUse"));
    }

    [TestCase("class A { public string M(Action<int> a, int __self, string __box0, int TContext0) => __self + __box0 + TContext0; } public class C { public static string Use() => new A().M(" + IntAction + ", 1, \"x\", 2); }",
        "1x2", TestName = "Parameters named like generated names")]
    [TestCase("class A { public string M(int __self_, string __self, Action<int> __box1, Action<int> b) => __self_ + __self; } public class C { public static string Use() => new A().M(1, \"x\", " + IntAction + ", " + IntAction + "); }",
        "1x", TestName = "Several parameters named like generated names")]
    [TestCase("static class E { public static string M(this string __self, Action<int> a, int __box0 = 4, [CallerMemberName] string m = \"\") => __self + __box0 + m; } public class C { public static string Use() => \"s\".M(" + IntAction + "); }",
        "s4Use", TestName = "Omitted parameter named like a generated name")]
    public void ParameterNames_DoNotClashWithGeneratedOnes(string source, string expected) {
        var (output, fromGenerator) = Run(Compile(CallerInfoUsings + source));

        Assert.That(fromGenerator, Is.Empty);
        Assert.That(RunUse(output), Is.EqualTo(expected));
    }

    // CallerArgumentExpression does not exist before .NET Core 3.0. A library can bring its own
    // copy, and a project can get one from another generator, whose output this one never sees.

    /// <summary>Stands in for the netstandard2.0 build of the library, which this run may not have.</summary>
    const string ClosuresStub = """
        namespace Closures {
            public struct ClosureAction<TContext, TArg> { public Action<TContext, TArg> Delegate; public void Invoke(TArg arg) { } }
            public ref struct Scoped<TClosure> where TClosure : struct { public TClosure Closure; }
            public static class Closure {
                static void Nothing<TContext, TArg>(TContext c, TArg a) { }
                public static ClosureAction<TContext, TArg> Action<TContext, TArg>(TContext c, Action<TContext, TArg> a) => new() { Delegate = a };
                public static Scoped<ClosureAction<TContext, TArg>> Scoped<TContext, TArg>(this ClosureAction<TContext, TArg> c) => new() { Closure = c };
            }
        }
        namespace Closures.CompilerServices {
            public abstract class DelegateBox<TBox, TClosure> where TBox : class {
                protected TClosure closure = default!;
                protected static TBox? TakeIdle() => null;
                protected static void ThrowNoDelegate() { }
                protected static void ThrowLateCall() { }
                public void Return() { }
            }
        }
        """;

    const string PolyfilledAttribute =
        "namespace System.Runtime.CompilerServices { [AttributeUsage(AttributeTargets.Parameter)] internal sealed class CallerArgumentExpressionAttribute : Attribute { public CallerArgumentExpressionAttribute(string p) { } } }";

    const string DescribeMethod =
        "public class A { public string M(Action<int> a, int value, [CallerMemberName] string m = \"\", [CallerArgumentExpression(nameof(value))] string text = \"none\") => m + \":\" + text; } ";
    const string DescribeUse = "public class C { public static string Use() => new A().M(" + IntAction + ", 1 + 2); }";

    static CSharpCompilation CompileForNetStandard20(string source, string name, params MetadataReference[] more) {
        string netstandard = typeof(ScopedOverloadGeneratorTest).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "NetStandard20Reference").Value!;
        return CSharpCompilation.Create(name,
            [CSharpSyntaxTree.ParseText("using System; using Closures; using System.Runtime.CompilerServices; using Closure = Closures.Closure;\n" + source, s_latest, path: "App.cs")],
            [MetadataReference.CreateFromFile(netstandard), .. more],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    [TestCase(DescribeMethod + DescribeUse, "Use:1 + 2", TestName = "Attribute names a parameter")]
    [TestCase("static class E { public static string M(this int self, Action<int> a, [CallerArgumentExpression(\"self\")] string text = \"\") => text; } public class C { public static string Use() => DateTime.MinValue.Day.M(" + IntAction + "); }",
        "DateTime.MinValue.Day", TestName = "Attribute names the receiver of an extension method")]
    public void AttributeFromAnotherGenerator_IsForwarded(string source, string expected) {
        var (output, _) = Run(CompileForNetStandard20(source + ClosuresStub, "Polyfilled"));

        Assert.That(RunUse(output.AddSyntaxTrees(CSharpSyntaxTree.ParseText(PolyfilledAttribute, s_latest))), Is.EqualTo(expected));
    }

    // The overload cannot repeat these signatures, so it only takes what the call passes.
    [TestCase("[Optional] object x, [CallerMemberName] string m = \"\"", TestName = "Optional object without a value")]
    [TestCase("[Optional, DateTimeConstant(5)] DateTime x, [CallerMemberName] string m = \"\"", TestName = "DateTime default")]
    [TestCase("[Optional, DefaultParameterValue(\"text\")] object x, [CallerMemberName] string m = \"\"", TestName = "Object with a text default")]
    [TestCase("[Optional, DefaultParameterValue(5)] object x, [CallerMemberName] string m = \"\"", TestName = "Object with a number default")]
    public void OptionalParameterThatCannotBeRepeated_KeepsItsDefault(string parameters) {
        var (output, _) = Run(Compile(CallerInfoUsings + "using System.Runtime.InteropServices; "
            + "class A { public object M(Action<int> a, " + parameters + ") => x; } "
            + "public class C { public static bool Use() => Equals(new A().M(" + IntAction + "), new A().M(_ => { })); }"));

        Assert.That(RunUse(output), Is.True);
    }

    [Test]
    public void AttributeInternalToAnotherLibrary_GivesTheDefault_NotTheGeneratedCode() {
        var library = CompileForNetStandard20(DescribeMethod + ClosuresStub + PolyfilledAttribute, "Library");
        using var image = new MemoryStream();
        Assert.That(library.Emit(image).Success, Is.True, string.Join("\n", library.GetDiagnostics()));
        var (output, _) = Run(CompileForNetStandard20(DescribeUse, "User", MetadataReference.CreateFromImage(image.ToArray())));

        Assert.That(output.GetDiagnostics().Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning), Is.Empty);
        AppDomain.CurrentDomain.AssemblyResolve += (_, args) => args.Name.StartsWith("Library,") ? Assembly.Load(image.ToArray()) : null;
        Assert.That(RunUse(output), Is.EqualTo("Use:none"));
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

    // The generated code is in another file, where it cannot name these types.

    [TestCase("file class A { public void M(Action<int> a) { } } file class C { void Use(A a) => a.M(" + IntAction + "); }", "'A'", TestName = "File-local receiver")]
    [TestCase("file delegate void D(int i); file class A { public class B { public void M(D d) { } } } file class C { void Use(A.B a) => a.M(" + IntAction + "); }", "'D'", TestName = "File-local delegate")]
    [TestCase("file struct F { } file class C { void Use(List<F> l) => l.ForEach(Closure.Action(1, static (int c, F f) => { }).Scoped()); }", "'F'", TestName = "File-local type argument")]
    [TestCase("file class A { public class B { public void M(Action<int> a) { } } } file class C { void Use(A.B a) => a.M(" + IntAction + "); }", "'A'", TestName = "Type inside a file-local type")]
    public void FileLocalType_IsReported(string source, string type) {
        var (output, fromGenerator) = Run(Compile(source, s_latest));

        Assert.That(fromGenerator.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CLOSURES001" }));
        Assert.That(fromGenerator[0].GetMessage(), Does.Contain("its signature uses the file-local type " + type));
        Assert.That(output.SyntaxTrees.Count(), Is.EqualTo(1), "Nothing should be generated.");
    }

    [Test]
    public void ExtensionMethodInFileLocalClass_IsReported() {
        var (output, fromGenerator) = Run(Compile(
            "file static class E { public static void M(this string s, Action<int> a) { } } class C { void Use() => \"\".M(" + IntAction + "); }", s_latest));

        Assert.That(fromGenerator.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CLOSURES001" }));
        Assert.That(fromGenerator[0].GetMessage(), Does.Contain("the file-local type 'E'"));
        Assert.That(output.SyntaxTrees.Count(), Is.EqualTo(1), "Nothing should be generated.");
    }

    [Test]
    public void FileLocalContextType_Works() {
        var (output, fromGenerator) = Run(Compile(
            "file class F { } class C { void Use(List<int> l) => l.ForEach(Closure.Action(new F(), static (F f, int i) => { }).Scoped()); }", s_latest));

        Assert.That(fromGenerator, Is.Empty);
        Assert.That(output.GetDiagnostics().Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning), Is.Empty);
    }

    [TestCase("a.M(x.Scoped());")]
    [TestCase("a.M((x.Scoped()));")]
    [TestCase("a.M(x.Scoped() == 1 ? x.Scoped() : \"\");")]
    [TestCase("var s = x.Scoped(); a.M(s); a.M(\"\", s);")]
    public void ScopedFromAnotherLibrary_IsIgnored(string use) {
        var (output, fromGenerator) = Run(Compile(
            "class X { public int Scoped() => 1; } class A { public void M(int i) { } } class C { void Use(A a, X x) { " + use + " } }"));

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