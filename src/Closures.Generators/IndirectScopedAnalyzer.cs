using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Closures.Generators;

/// <summary>
/// Explains the error for a call that passes a <c>Scoped</c> value through a variable or a
/// conditional expression.
/// </summary>
/// <remarks>
/// An analyzer, because the generator judges a call before its own overloads exist: when a
/// direct call elsewhere adds the overload, such a call compiles. A call with both kinds of
/// argument is reported here, and the generator stays silent.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class IndirectScopedAnalyzer : DiagnosticAnalyzer {
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(ScopedOverloadGenerator.UnsupportedCall);

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        // Invalid operations only: code that compiles costs nothing.
        context.RegisterOperationAction(static operation => Analyze(operation), OperationKind.Invalid);
    }

    static void Analyze(OperationAnalysisContext context) {
        var node = context.Operation.Syntax;
        if (ScopedCallAnalyzer.ArgumentsOf(node) is not { } arguments || context.Operation.SemanticModel is not { } model) return;

        // The generator reports this call, and the variable is worth mentioning only after that is fixed.
        if (ScopedCallAnalyzer.HasUninferredClosure(arguments.Arguments, model, context.CancellationToken)) return;

        var methods = ScopedCallAnalyzer.MethodsOf(node, model, context.CancellationToken);
        if (!ScopedCallAnalyzer.HasMisplacedScoped(arguments.Arguments, methods, model, context.CancellationToken)) return;

        string reason = node.IsKind(SyntaxKind.InvocationExpression)
            ? "write closure.Scoped() directly as the argument, not through a variable or a conditional expression"
            : ScopedCallAnalyzer.ConstructorReason;
        context.ReportDiagnostic(Diagnostic.Create(ScopedOverloadGenerator.UnsupportedCall, node.GetLocation(), reason));
    }
}