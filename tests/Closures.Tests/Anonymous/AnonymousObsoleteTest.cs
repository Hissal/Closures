using System.Reflection;
using Closures;
using Closures.Anonymous;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

// Names the obsolete types to check how they are marked.
#pragma warning disable CS0618

namespace ClosureTests.Anonymous;

/// <summary>
/// Closures.Anonymous is removed in 2.0, so until then everything in it must
/// warn. The types and conversions are found by reflection, so one added
/// later is checked too.
/// </summary>
[TestFixture]
public class AnonymousObsoleteTest {
    static readonly MetadataReference[] s_references = [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    // IsVisible, not IsPublic, to include nested types.
    static IEnumerable<Type> PublicTypes => typeof(AnonymousClosure).Assembly.GetTypes()
        .Where(type => type.IsVisible && type.Namespace == typeof(AnonymousClosure).Namespace);

    static IEnumerable<MethodInfo> Conversions => typeof(AnonymousClosureConversionExtensions)
        .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);

    [TestCaseSource(nameof(PublicTypes))]
    public void PublicType_IsObsoleteAsWarning(Type type) {
        var obsolete = type.GetCustomAttribute<ObsoleteAttribute>(inherit: false);

        Assert.That(obsolete, Is.Not.Null, $"{type} is not marked [Obsolete].");
        Assert.Multiple(() => {
            Assert.That(obsolete!.IsError, Is.False);
            Assert.That(obsolete.Message, Does.EndWith("Will be removed in 2.0."));
        });
    }

    // The replacement table in https://github.com/Hissal/Closures/issues/39.
    [TestCase(typeof(AnonymousClosureAction), "AnyClosureAction")]
    [TestCase(typeof(AnonymousClosureAction<>), "AnyClosureAction<TArg>")]
    [TestCase(typeof(AnonymousClosureFunc<>), "AnyClosureFunc<TResult>")]
    [TestCase(typeof(AnonymousClosureFunc<,>), "AnyClosureFunc<TArg, TResult>")]
    [TestCase(typeof(AnonymousClosure), "AnyClosure")]
    [TestCase(typeof(IAnonymousClosure), "AnyClosure")]
    [TestCase(typeof(MutatingBehaviour), "MutatingClosure")]
    [TestCase(typeof(Result), "try/catch")]
    [TestCase(typeof(Result<>), "try/catch")]
    [TestCase(typeof(ExceptionHandlingPolicy), "try/catch")]
    [TestCase(typeof(AnonymousClosureConversionExtensions), "AnyClosure.Action")]
    public void Message_NamesReplacement(Type type, string replacement) {
        Assert.That(type.GetCustomAttribute<ObsoleteAttribute>(inherit: false)?.Message, Does.Contain(replacement));
    }

    /// <summary>
    /// An obsolete static class does not warn where its methods are called as
    /// extensions, so this compiles a call to each conversion.
    /// </summary>
    [TestCaseSource(nameof(Conversions))]
    public void ConversionCall_GivesObsoleteWarning(MethodInfo conversion) {
        const string call = "/*call*/";
        var typeArguments = $"<{string.Join(", ", conversion.GetGenericArguments().Select(CSharpName))}>";
        if (typeArguments == "<>")
            typeArguments = "";

        // The parameter's type may be obsolete itself, so the call has its own line.
        var source = $$"""
            using Closures;
            using Closures.Anonymous;
            static class Consumer {
                static void Convert{{typeArguments}}({{CSharpName(conversion.GetParameters()[0].ParameterType)}} closure) {{(conversion.GetGenericArguments().Any(type => type.Name == "TContext") ? "where TContext : notnull" : "")}} {
                    {{call}} closure.{{conversion.Name}}{{typeArguments}}();
                }
            }
            """;

        var diagnostics = Compile(source);
        var onCall = diagnostics.Where(diagnostic => LineOf(diagnostic).Contains(call)).ToList();

        Assert.That(diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error), Is.Empty);
        Assert.That(onCall.Select(diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CS0618" }));
        Assert.That(onCall[0].GetMessage(), Does.Match(@"AnyClosure\.(Action|Func)|Keep the typed closure"));
        Assert.That(onCall[0].GetMessage(), Does.EndWith("Will be removed in 2.0.'"));
    }

    static IReadOnlyList<Diagnostic> Compile(string source) => CSharpCompilation.Create(
            "Consumer",
            [CSharpSyntaxTree.ParseText(source)],
            s_references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
        .GetDiagnostics();

    static string LineOf(Diagnostic diagnostic) {
        var position = diagnostic.Location.GetLineSpan().StartLinePosition;
        return diagnostic.Location.SourceTree?.GetText().Lines[position.Line].ToString() ?? "";
    }

    static string CSharpName(Type type) => type.IsGenericType
        ? $"{type.Name.Split('`')[0]}<{string.Join(", ", type.GetGenericArguments().Select(CSharpName))}>"
        : type.Name;
}