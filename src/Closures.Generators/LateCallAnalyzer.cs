using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Closures.Generators;

/// <summary>
/// Warns when the result of a call shows that a lent delegate will probably be called after
/// it was taken back: a task or a lazy sequence usually still needs it.
/// </summary>
/// <remarks>
/// An analyzer rather than a part of the generator, so that <c>#pragma warning disable</c>
/// works where the method does call the delegate before it returns.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LateCallAnalyzer : DiagnosticAnalyzer {
    static readonly DiagnosticDescriptor s_lateCall = new(
        id: "CLOSURES002",
        title: "The delegate will probably be called too late",
        messageFormat: "{0}, so the delegate will probably be called after it was taken back. That throws ObjectDisposedException or runs a different closure. "
            + "Consume the result inside the UseScoped callback, or pass closure.Once() if the delegate is called exactly once, or closure.ToAction() or closure.ToFunc().",
        category: "Closures",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(s_lateCall);

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(static operation => Analyze(operation), OperationKind.Invocation);
    }

    static void Analyze(OperationAnalysisContext context) {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;

        string? reason = null;
        if (method is { Name: "UseScoped", ContainingType.Name: "ClosureExtensions" } && ScopedCallAnalyzer.IsInClosures(method.ContainingType)) {
            if (IsDeferred(method.ReturnType)) reason = $"The UseScoped callback returns '{Display(method.ReturnType)}'";
            else if (invocation.Arguments.Any(static argument => argument.Parameter?.Name == "use" && IsAsyncVoid(argument.Value))) reason = "The UseScoped callback is async void";
        }
        // Only the generated overloads lend a delegate. One written by hand receives the closure
        // itself and may well convert it to a delegate that is safe to keep.
        else if (method.ContainingType?.Name == ScopedOverloadGenerator.OverloadsClass
                 && method.Parameters.Any(static parameter => ScopedCallAnalyzer.IsScoped(parameter.Type))
                 && IsDeferred(method.ReturnType)) {
            reason = $"'{method.Name}' returns '{Display(method.ReturnType)}'";
        }

        if (reason is not null)
            context.ReportDiagnostic(Diagnostic.Create(s_lateCall, NameOf(invocation).GetLocation(), reason));
    }

    static bool IsAsyncVoid(IOperation callback) => callback switch {
        IConversionOperation conversion => IsAsyncVoid(conversion.Operand),
        IDelegateCreationOperation creation => IsAsyncVoid(creation.Target),
        IAnonymousFunctionOperation lambda => lambda.Symbol is { IsAsync: true, ReturnsVoid: true },
        IMethodReferenceOperation reference => reference.Method is { IsAsync: true, ReturnsVoid: true },
        _ => false,
    };

    static string Display(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

    /// <summary>The method name in the call, so that the warning is on its line in a chain of calls.</summary>
    static SyntaxNode NameOf(IInvocationOperation invocation) => invocation.Syntax switch {
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } => access.Name,
        InvocationExpressionSyntax { Expression: MemberBindingExpressionSyntax binding } => binding.Name,
        var other => other,
    };

    /// <summary>
    /// True for types whose value usually still has work to do. Only these types themselves:
    /// a type that implements one, such as a list or an array, is normally complete.
    /// Compared by name, because some come from different packages on older frameworks.
    /// </summary>
    static bool IsDeferred(ITypeSymbol type) =>
        type is INamedTypeSymbol { ContainingType: null } named
        && (named.ContainingNamespace.ToDisplayString(), named.MetadataName) is
            ("System.Threading.Tasks", "Task" or "Task`1" or "ValueTask" or "ValueTask`1")
            or ("System.Collections", "IEnumerable" or "IEnumerator")
            or ("System.Collections.Generic", "IEnumerable`1" or "IEnumerator`1" or "IAsyncEnumerable`1" or "IAsyncEnumerator`1")
            or ("System.Linq", "IQueryable" or "IQueryable`1" or "IOrderedEnumerable`1");
}