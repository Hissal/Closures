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
    public const string ConstructorReason = "an overload cannot be added to a constructor";

    public static bool IsCandidate(SyntaxNode node) =>
        ArgumentsOf(node) is { } arguments && arguments.Arguments.Any(static argument => IsDirect(argument));

    public static ArgumentListSyntax? ArgumentsOf(SyntaxNode node) => node switch {
        InvocationExpressionSyntax invocation => invocation.ArgumentList,
        BaseObjectCreationExpressionSyntax creation => creation.ArgumentList,
        _ => null,
    };

    /// <summary>True for <c>closure.Scoped()</c> itself, possibly in parentheses.</summary>
    public static bool IsDirect(ArgumentSyntax argument) => IsScopedCall(WithoutParentheses(argument.Expression));

    static bool IsScopedCall(ExpressionSyntax expression) => expression is InvocationExpressionSyntax {
        ArgumentList.Arguments.Count: 0,
        Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Scoped" },
    };

    static ExpressionSyntax WithoutParentheses(ExpressionSyntax expression) =>
        expression is ParenthesizedExpressionSyntax parenthesized ? WithoutParentheses(parenthesized.Expression) : expression;

    public static ScopedCall? Analyze(SyntaxNode node, SemanticModel model, CancellationToken cancellation) {
        var arguments = ArgumentsOf(node)!.Arguments;
        if (HasUninferredClosure(arguments, model, cancellation))
            return Fail(node, "the closure's type cannot be inferred; write the types out, for example Closure.Func<int, Enemy, bool>(...)");

        var scoped = new Dictionary<int, ScopedArgument>();
        for (int i = 0; i < arguments.Count; i++) {
            if (IsDirect(arguments[i]) && model.GetTypeInfo(arguments[i].Expression, cancellation).Type is { } type && ReadScoped(type) is { } argument)
                scoped.Add(i, argument);
        }
        if (scoped.Count == 0) return null;

        if (model.GetSymbolInfo(node, cancellation).Symbol is not null)
            return null; // Already compiles; someone wrote the overload by hand.

        var methods = MethodsOf(node, model, cancellation);
        if (HasMisplacedScoped(arguments, methods, model, cancellation)) return null; // IndirectScopedAnalyzer reports it.
        if (node is not InvocationExpressionSyntax invocation) return Fail(node, ConstructorReason);

        string? reason = null;
        var overloads = ImmutableArray.CreateBuilder<Overload>();
        foreach (var method in methods) {
            if (MapParameters(method, arguments, scoped) is not { } parameters) continue;

            if (FindProblem(method, invocation, parameters, model, cancellation) is { } problem) {
                reason ??= problem;
                continue;
            }
            if (!HasTwin(method, parameters, methods)) parameters = CallerInfo.AddTo(parameters, method, model.Compilation, cancellation);
            overloads.Add(SourceWriter.Write(method, parameters, NamespaceOf(invocation, model, cancellation)));
        }

        return overloads.Count > 0
            ? new ScopedCall(new EquatableArray<Overload>(overloads.ToImmutable()), null)
            : Fail(node, reason ?? "no method with this name takes a delegate with the closure's argument and result types");
    }

    static ScopedCall Fail(SyntaxNode node, string reason) => new(default, Problem.At(node, reason));

    /// <summary>The methods or constructors the call could mean.</summary>
    public static ImmutableArray<IMethodSymbol> MethodsOf(SyntaxNode node, SemanticModel model, CancellationToken cancellation) {
        var symbols = node is InvocationExpressionSyntax invocation
            ? model.GetMemberGroup(invocation.Expression, cancellation)
            : model.GetSymbolInfo(node, cancellation).CandidateSymbols;
        return symbols.OfType<IMethodSymbol>().ToImmutableArray();
    }

    /// <summary>
    /// True when an argument other than <c>closure.Scoped()</c> itself has a <c>Scoped</c> value,
    /// and no overload written by hand takes it there.
    /// </summary>
    public static bool HasMisplacedScoped(
        SeparatedSyntaxList<ArgumentSyntax> arguments, ImmutableArray<IMethodSymbol> methods, SemanticModel model, CancellationToken cancellation) {
        for (int i = 0; i < arguments.Count; i++) {
            if (!IsDirect(arguments[i]) && FindScopedType(arguments[i].Expression, model, cancellation) is { } type
                && !methods.Any(method => IsTaken(method, i, type))) return true;
        }
        return false;

        bool IsTaken(IMethodSymbol method, int index, ITypeSymbol type) =>
            method.ContainingType?.Name != ScopedOverloadGenerator.OverloadsClass
            && ParametersOf(method, arguments) is { } parameters
            && IsScoped(parameters[index].Type)
            && (method.IsGenericMethod || SourceWriter.Id(parameters[index].Type) == SourceWriter.Id(type));
    }

    /// <summary>
    /// The type of an expression that is a <c>Scoped</c> value, or of the first branch that is:
    /// branches of different types have no type together.
    /// </summary>
    static ITypeSymbol? FindScopedType(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellation) => expression switch {
        ParenthesizedExpressionSyntax parenthesized => FindScopedType(parenthesized.Expression, model, cancellation),
        ConditionalExpressionSyntax conditional => FindScopedType(conditional.WhenTrue, model, cancellation) ?? FindScopedType(conditional.WhenFalse, model, cancellation),
        SwitchExpressionSyntax choice => choice.Arms.Select(arm => FindScopedType(arm.Expression, model, cancellation)).FirstOrDefault(static found => found is not null),
        _ => model.GetTypeInfo(expression, cancellation).Type is { } type && IsScoped(type) ? type : null,
    };

    /// <summary>
    /// True when another overload differs only in delegate types the closure fits as well. With
    /// all their optional parameters, the two would get equal signatures.
    /// </summary>
    static bool HasTwin(IMethodSymbol method, ImmutableArray<PassedParameter> passed, ImmutableArray<IMethodSymbol> methods) =>
        methods.Any(other => !SymbolEqualityComparer.Default.Equals(other, method)
            && other.Parameters.Length == method.Parameters.Length
            && SourceWriter.Id(SourceWriter.ReceiverType(other)) == SourceWriter.Id(SourceWriter.ReceiverType(method))
            && other.Parameters.All(parameter => passed.FirstOrDefault(given => given.Parameter.Ordinal == parameter.Ordinal)?.Scoped is { } closure
                ? Accepts(parameter.Type, closure)
                : SourceWriter.Id(parameter.Type) == SourceWriter.Id(method.Parameters[parameter.Ordinal].Type)));

    /// <summary>
    /// True when the type of a <c>closure.Scoped()</c> argument is unknown, but it starts from
    /// this library's factory methods. Any other library can have a method named Scoped.
    /// </summary>
    public static bool HasUninferredClosure(SeparatedSyntaxList<ArgumentSyntax> arguments, SemanticModel model, CancellationToken cancellation) =>
        arguments.Where(IsDirect).Select(static argument => WithoutParentheses(argument.Expression)).Any(scopedCall =>
            model.GetTypeInfo(scopedCall, cancellation).Type is null or IErrorTypeSymbol
            && scopedCall is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: InvocationExpressionSyntax { Expression: var factory } } }
            && model.GetMemberGroup(factory, cancellation).Any(static method => IsInClosures(method.ContainingType)));

    public static bool IsInClosures(ITypeSymbol? type) =>
        type?.ContainingNamespace is { Name: "Closures", ContainingNamespace.IsGlobalNamespace: true };

    public static bool IsScoped(ITypeSymbol type) => type is INamedTypeSymbol { Name: "Scoped", Arity: 1 } && IsInClosures(type);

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
    /// The parameter each argument is for. Null when the arguments cannot belong to
    /// <paramref name="method"/>, whatever their types.
    /// </summary>
    static ImmutableArray<IParameterSymbol>? ParametersOf(IMethodSymbol method, SeparatedSyntaxList<ArgumentSyntax> arguments) {
        var parameters = ImmutableArray.CreateBuilder<IParameterSymbol>(arguments.Count);
        for (int i = 0; i < arguments.Count; i++) {
            var parameter = arguments[i].NameColon is { Name.Identifier.ValueText: var name }
                ? method.Parameters.FirstOrDefault(candidate => candidate.Name == name)
                : i < method.Parameters.Length
                    ? method.Parameters[i]
                    : method.Parameters.LastOrDefault(static last => last.IsParams);
            if (parameter is null) return null;
            parameters.Add(parameter);
        }

        return method.Parameters.All(parameter => parameter.IsOptional || parameter.IsParams || parameters.Any(given => given.Ordinal == parameter.Ordinal))
            ? parameters.ToImmutable()
            : null;
    }

    /// <summary>
    /// The parameters the call passes, in declaration order, with the closure for each that
    /// receives one. Null when the arguments cannot belong to <paramref name="method"/>.
    /// </summary>
    static ImmutableArray<PassedParameter>? MapParameters(
        IMethodSymbol method, SeparatedSyntaxList<ArgumentSyntax> arguments, Dictionary<int, ScopedArgument> scoped) {
        if (ParametersOf(method, arguments) is not { } parameters) return null;

        var passed = new SortedDictionary<int, ScopedArgument?>();
        for (int i = 0; i < parameters.Length; i++) {
            scoped.TryGetValue(i, out var closure);
            if (closure is not null && !Accepts(parameters[i].Type, closure)) return null;
            passed[parameters[i].Ordinal] = closure;
        }
        return passed.Select(entry => new PassedParameter(method.Parameters[entry.Key], entry.Value)).ToImmutableArray();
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
            if (FindUnusable(extension.ContainingType) is { } unusable) return $"'{name}' is declared in {unusable}";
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
            if (FindUnusable(type) is { } part) return $"its signature uses {part}";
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