using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Closures.Generators;

/// <summary>A closure an argument passes, and the delegate signature it can stand in for.</summary>
internal sealed record ScopedArgument(INamedTypeSymbol Closure, ITypeSymbol? Arg, ITypeSymbol? Result);

/// <summary>A parameter of the method that the overload declares and passes on.</summary>
/// <param name="Scoped">The closure it receives, if it does.</param>
/// <param name="Attributes">Attributes to declare it with.</param>
/// <param name="Default">Its default value as C#, or null when the overload requires it.</param>
internal sealed record PassedParameter(IParameterSymbol Parameter, ScopedArgument? Scoped, string Attributes = "", string? Default = null);

/// <summary>Finds the methods a call with a <c>Scoped()</c> argument could mean.</summary>
internal static class ScopedCallAnalyzer {
    /// <summary>
    /// True for a call with <c>Scoped()</c> in an argument, and for a variable that holds one:
    /// looking at every call with a variable as its argument would be too slow.
    /// </summary>
    public static bool IsCandidate(SyntaxNode node) => node is VariableDeclaratorSyntax variable
        ? variable.Initializer is { } initializer && FindScopedCall(initializer.Value) is not null
        : ArgumentsOf(node) is { } arguments && arguments.Arguments.Any(static argument => FindScopedCall(argument.Expression) is not null);

    static ArgumentListSyntax? ArgumentsOf(SyntaxNode node) => node switch {
        InvocationExpressionSyntax invocation => invocation.ArgumentList,
        BaseObjectCreationExpressionSyntax creation => creation.ArgumentList,
        _ => null,
    };

    static ExpressionSyntax? FindScopedCall(ExpressionSyntax expression) => Find(expression, static found => IsScopedCall(found));

    /// <summary>Looks through parentheses and conditionals for an expression that gives the value.</summary>
    static ExpressionSyntax? Find(ExpressionSyntax expression, Func<ExpressionSyntax, bool> matches) => expression switch {
        ParenthesizedExpressionSyntax parenthesized => Find(parenthesized.Expression, matches),
        ConditionalExpressionSyntax conditional => Find(conditional.WhenTrue, matches) ?? Find(conditional.WhenFalse, matches),
        SwitchExpressionSyntax choice => choice.Arms.Select(arm => Find(arm.Expression, matches)).FirstOrDefault(static found => found is not null),
        _ => matches(expression) ? expression : null,
    };

    static bool IsScopedCall(ExpressionSyntax expression) => expression is InvocationExpressionSyntax {
        ArgumentList.Arguments.Count: 0,
        Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Scoped" },
    };

    static ExpressionSyntax WithoutParentheses(ExpressionSyntax expression) =>
        expression is ParenthesizedExpressionSyntax parenthesized ? WithoutParentheses(parenthesized.Expression) : expression;

    public static ScopedCall? Analyze(SyntaxNode node, SemanticModel model, CancellationToken cancellation) =>
        node is VariableDeclaratorSyntax variable ? AnalyzeVariable(variable, model, cancellation) : AnalyzeCall(node, model, cancellation);

    /// <summary>Finds the calls that cannot take the variable. The ones that are candidates report themselves.</summary>
    static ScopedCall? AnalyzeVariable(VariableDeclaratorSyntax variable, SemanticModel model, CancellationToken cancellation) {
        if (model.GetDeclaredSymbol(variable, cancellation) is not ILocalSymbol local || ReadScoped(local.Type) is null) return null;

        var statement = variable.FirstAncestorOrSelf<StatementSyntax>()!;
        var scope = statement.Parent is GlobalStatementSyntax global ? global.Parent! : statement.Parent!;
        var problems = scope.DescendantNodes()
            .Where(node => ArgumentsOf(node) is { } arguments && arguments.Arguments.Any(PassesVariable) && !IsCandidate(node))
            .SelectMany(call => AnalyzeCall(call, model, cancellation)?.Problems.Items ?? ImmutableArray<Problem>.Empty)
            .ToImmutableArray();
        return problems.IsEmpty ? null : new ScopedCall(default, new EquatableArray<Problem>(problems));

        bool PassesVariable(ArgumentSyntax argument) =>
            Find(argument.Expression, found => found is IdentifierNameSyntax name && name.Identifier.ValueText == local.Name) is not null;
    }

    static ScopedCall? AnalyzeCall(SyntaxNode node, SemanticModel model, CancellationToken cancellation) {
        var arguments = ArgumentsOf(node)!.Arguments;
        var scoped = new Dictionary<int, ScopedArgument>();
        bool isIndirect = false;

        for (int i = 0; i < arguments.Count; i++) {
            var expression = WithoutParentheses(arguments[i].Expression);
            var type = model.GetTypeInfo(expression, cancellation).Type;

            if (!IsScopedCall(expression)) {
                // Branches of different types have no common type, so look at one of them.
                var branch = FindScopedCall(expression);
                if (branch is not null) type = model.GetTypeInfo(branch, cancellation).Type;
                isIndirect |= type is null or IErrorTypeSymbol
                    ? branch is not null && IsClosure(branch, model, cancellation)
                    : ReadScoped(type) is not null;
                continue;
            }
            if (type is null or IErrorTypeSymbol) {
                // Not necessarily ours: any library can have a method named Scoped.
                if (!IsClosure(expression, model, cancellation)) continue;
                return Fail(node, "the closure's type cannot be inferred; write the types out, for example Closure.Func<int, Enemy, bool>(...)");
            }
            if (ReadScoped(type) is { } argument) scoped.Add(i, argument);
        }
        if (scoped.Count == 0 && !isIndirect) return null;

        var symbol = model.GetSymbolInfo(node, cancellation);
        if (symbol.Symbol is not null || model.GetConstantValue(node, cancellation).HasValue)
            return null; // Already compiles: someone wrote the overload by hand, or it is nameof.

        var invocation = node as InvocationExpressionSyntax;
        var methods = invocation is null ? symbol.CandidateSymbols : model.GetMemberGroup(invocation.Expression, cancellation);
        // Where a method takes Scoped itself, another argument is what is wrong.
        if (isIndirect && methods.OfType<IMethodSymbol>().Any(static method => method.Parameters.Any(static parameter => IsScoped(parameter.Type)))) {
            if (scoped.Count == 0) return null;
            isIndirect = false;
        }
        if (invocation is null) return Fail(node, "an overload cannot be added to a constructor");
        if (isIndirect) return Fail(node, "write closure.Scoped() directly as the argument, not through a variable or a conditional expression");

        string? reason = null;
        var overloads = ImmutableArray.CreateBuilder<Overload>();
        foreach (var method in methods.OfType<IMethodSymbol>()) {
            if (MapParameters(method, arguments, scoped) is not { } parameters) continue;

            if (FindProblem(method, invocation, parameters, model, cancellation) is { } problem) {
                reason ??= problem;
                continue;
            }
            parameters = CallerInfo.AddTo(parameters, method, model.Compilation, cancellation);
            overloads.Add(SourceWriter.Write(method, parameters, NamespaceOf(invocation, model, cancellation)));
        }

        return overloads.Count > 0
            ? new ScopedCall(new EquatableArray<Overload>(overloads.ToImmutable()), default)
            : Fail(node, reason ?? "no method with this name takes a delegate with the closure's argument and result types");
    }

    static ScopedCall Fail(SyntaxNode node, string reason) =>
        new(default, new EquatableArray<Problem>(ImmutableArray.Create(Problem.At(node, reason))));

    /// <summary>True when an unresolved <c>x.Scoped()</c> starts from this library's factory methods.</summary>
    static bool IsClosure(ExpressionSyntax scopedCall, SemanticModel model, CancellationToken cancellation) {
        var closure = ((MemberAccessExpressionSyntax)((InvocationExpressionSyntax)scopedCall).Expression).Expression;
        return closure is InvocationExpressionSyntax { Expression: var factory }
            && model.GetMemberGroup(factory, cancellation).Any(static method => IsInClosures(method.ContainingType));
    }

    public static bool IsInClosures(ITypeSymbol? type) =>
        type?.ContainingNamespace is { Name: "Closures", ContainingNamespace.IsGlobalNamespace: true };

    static bool IsScoped(ITypeSymbol type) => type is INamedTypeSymbol { Name: "Scoped", Arity: 1 } && IsInClosures(type);

    static ScopedArgument? ReadScoped(ITypeSymbol type) {
        if (!IsScoped(type) || type is not INamedTypeSymbol { TypeArguments: [INamedTypeSymbol closure] }) return null;

        var types = closure.TypeArguments;
        return (closure.Name, types.Length) switch {
            ("ClosureAction", 1) => new ScopedArgument(closure, null, null),
            ("ClosureAction", 2) => new ScopedArgument(closure, types[1], null),
            ("ClosureFunc", 2) => new ScopedArgument(closure, null, types[1]),
            ("ClosureFunc", 3) => new ScopedArgument(closure, types[1], types[2]),
            _ => null,
        };
    }

    /// <summary>
    /// The parameters the call passes, in declaration order, with the closure for each that
    /// receives one. Null when the arguments cannot belong to <paramref name="method"/>.
    /// </summary>
    static ImmutableArray<PassedParameter>? MapParameters(
        IMethodSymbol method, SeparatedSyntaxList<ArgumentSyntax> arguments, Dictionary<int, ScopedArgument> scoped) {
        var passed = new SortedDictionary<int, ScopedArgument?>();

        for (int i = 0; i < arguments.Count; i++) {
            var parameter = arguments[i].NameColon is { Name.Identifier.ValueText: var name }
                ? method.Parameters.FirstOrDefault(candidate => candidate.Name == name)
                : i < method.Parameters.Length
                    ? method.Parameters[i]
                    : method.Parameters.LastOrDefault(static last => last.IsParams);
            if (parameter is null) return null;

            scoped.TryGetValue(i, out var closure);
            if (closure is not null && !Accepts(parameter.Type, closure)) return null;
            passed[parameter.Ordinal] = closure;
        }

        return method.Parameters.All(parameter => parameter.IsOptional || parameter.IsParams || passed.ContainsKey(parameter.Ordinal))
            ? passed.Select(entry => new PassedParameter(method.Parameters[entry.Key], entry.Value)).ToImmutableArray()
            : null;
    }

    static bool Accepts(ITypeSymbol parameterType, ScopedArgument closure) {
        if (parameterType is not INamedTypeSymbol { DelegateInvokeMethod: { } invoke }) return false;

        bool sameArgs = closure.Arg is null
            ? invoke.Parameters.IsEmpty
            : invoke.Parameters is [{ RefKind: RefKind.None } arg] && Matches(arg.Type, closure.Arg);
        bool sameResult = closure.Result is null
            ? invoke.ReturnsVoid
            : !invoke.ReturnsVoid && invoke.RefKind == RefKind.None && Matches(invoke.ReturnType, closure.Result);
        return sameArgs && sameResult;

        // A generic method's own type parameters match anything here, so that the call is
        // reported as generic rather than as having no matching method.
        bool Matches(ITypeSymbol declared, ITypeSymbol actual) =>
            declared is ITypeParameterSymbol { TypeParameterKind: TypeParameterKind.Method } || SourceWriter.Id(declared) == SourceWriter.Id(actual);
    }

    static string? FindProblem(
        IMethodSymbol method, InvocationExpressionSyntax call,
        ImmutableArray<PassedParameter> parameters,
        SemanticModel model, CancellationToken cancellation) {
        string name = method.Name;

        if (method.IsStatic) return $"'{name}' is static, and an overload cannot be added to a static method";
        if (method.IsGenericMethod) return $"'{name}' is generic";
        if (method.ReturnsByRef || method.ReturnsByRefReadonly) return $"'{name}' returns by reference";

        var receiver = call.Expression switch {
            MemberAccessExpressionSyntax access => access.Expression,
            MemberBindingExpressionSyntax => call.FirstAncestorOrSelf<ConditionalAccessExpressionSyntax>()!.Expression,
            _ => null,
        };
        if (receiver is null) return $"the call has no receiver; 'this.{name}(...)' works if '{name}' is not private or protected";
        if (receiver is BaseExpressionSyntax) return $"'base.{name}' can only be called from the class itself";

        if (method.ReducedFrom is { } extension) {
            if (extension.Parameters[0].RefKind != RefKind.None) return $"'{name}' takes its receiver by reference";
        }
        else if (method.ContainingType.IsValueType
                     ? !method.ContainingType.IsReadOnly
                     : model.GetTypeInfo(receiver, cancellation).Type is { IsReferenceType: false })
            return $"'{name}' is called on a struct, which the overload would copy";

        var within = model.Compilation.Assembly;
        if (!model.Compilation.IsSymbolAccessibleWithin(method, within))
            return $"'{name}' is private or protected; make it internal or public";

        var types = parameters.Select(static passed => passed.Parameter.Type)
            .Append(method.ReturnType)
            .Append(SourceWriter.ReceiverType(method));
        foreach (var type in types) {
            if (FindUnusable(type) is { } unusable) return $"its signature uses {unusable}";
            if (!model.Compilation.IsSymbolAccessibleWithin(type, within))
                return $"its signature uses '{type.ToDisplayString()}', which is private or protected; make it internal or public";
        }
        return null;
    }

    /// <summary>True when generated code can use the type.</summary>
    public static bool CanName(ITypeSymbol type, Compilation compilation) =>
        FindUnusable(type) is null && compilation.IsSymbolAccessibleWithin(type, compilation.Assembly);

    /// <summary>Describes a part of the type that generated code cannot name, if there is one.</summary>
    static string? FindUnusable(ITypeSymbol type) => type switch {
        ITypeParameterSymbol => $"the type parameter '{type.Name}'",
        IPointerTypeSymbol or IFunctionPointerTypeSymbol => "a pointer",
        IArrayTypeSymbol array => FindUnusable(array.ElementType),
        INamedTypeSymbol { IsAnonymousType: true } => "an anonymous type",
        INamedTypeSymbol named when IsFileLocal(named) => $"the file-local type '{named.Name}'",
        INamedTypeSymbol named => named.TypeArguments.Select(FindUnusable).FirstOrDefault(static found => found is not null)
            ?? (named.ContainingType is { } outer ? FindUnusable(outer) : null),
        _ => null,
    };

    /// <summary>
    /// Looks for the modifier in the source, as Roslyn 4.3 has no API for it. That is enough:
    /// only code in the same file can use the type.
    /// </summary>
    static bool IsFileLocal(INamedTypeSymbol type) => type.DeclaringSyntaxReferences.Any(static declaration =>
        declaration.GetSyntax() is MemberDeclarationSyntax { Modifiers: var modifiers } && modifiers.Any(static modifier => modifier.ValueText == "file"));

    static string NamespaceOf(SyntaxNode call, SemanticModel model, CancellationToken cancellation) =>
        model.GetEnclosingSymbol(call.SpanStart, cancellation)?.ContainingNamespace is { IsGlobalNamespace: false } containing
            ? containing.ToDisplayString(SourceWriter.NamespaceFormat)
            : "";
}