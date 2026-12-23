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
    public static bool IsCandidate(SyntaxNode node) =>
        ArgumentsOf(node) is { } arguments && arguments.Arguments.Any(static argument => IsScopedCall(argument.Expression));

    static ArgumentListSyntax? ArgumentsOf(SyntaxNode node) => node switch {
        InvocationExpressionSyntax invocation => invocation.ArgumentList,
        BaseObjectCreationExpressionSyntax creation => creation.ArgumentList,
        _ => null,
    };

    static bool IsScopedCall(ExpressionSyntax expression) => expression is InvocationExpressionSyntax {
        ArgumentList.Arguments.Count: 0,
        Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Scoped" },
    };

    public static ScopedCall? Analyze(SyntaxNode node, SemanticModel model, CancellationToken cancellation) {
        var arguments = ArgumentsOf(node)!.Arguments;
        var scoped = new Dictionary<int, ScopedArgument>();

        for (int i = 0; i < arguments.Count; i++) {
            if (!IsScopedCall(arguments[i].Expression)) continue;

            var type = model.GetTypeInfo(arguments[i].Expression, cancellation).Type;
            if (type is null or IErrorTypeSymbol) {
                // Not necessarily ours: any library can have a method named Scoped.
                if (!IsClosure(arguments[i].Expression, model, cancellation)) continue;
                return Fail(node, "the closure's type cannot be inferred; write the types out, for example Closure.Func<int, Enemy, bool>(...)");
            }
            if (ReadScoped(type) is { } argument) scoped.Add(i, argument);
        }
        if (scoped.Count == 0) return null;

        if (node is not InvocationExpressionSyntax invocation)
            return Fail(node, "an overload cannot be added to a constructor");
        if (model.GetSymbolInfo(invocation, cancellation).Symbol is not null)
            return null; // Already compiles; someone wrote the overload by hand.

        string? reason = null;
        var overloads = ImmutableArray.CreateBuilder<Overload>();
        foreach (var method in model.GetMemberGroup(invocation.Expression, cancellation).OfType<IMethodSymbol>()) {
            if (MapParameters(method, arguments, scoped) is not { } parameters) continue;

            if (FindProblem(method, invocation, parameters, model, cancellation) is { } problem) {
                reason ??= problem;
                continue;
            }
            parameters = CallerInfo.AddTo(parameters, method, model.Compilation, cancellation);
            overloads.Add(SourceWriter.Write(method, parameters, NamespaceOf(invocation, model, cancellation)));
        }

        return overloads.Count > 0
            ? new ScopedCall(new EquatableArray<Overload>(overloads.ToImmutable()), null)
            : Fail(node, reason ?? "no method with this name takes a delegate with the closure's argument and result types");
    }

    static ScopedCall Fail(SyntaxNode node, string reason) => new(default, Problem.At(node, reason));

    /// <summary>True when an unresolved <c>x.Scoped()</c> starts from this library's factory methods.</summary>
    static bool IsClosure(ExpressionSyntax scopedCall, SemanticModel model, CancellationToken cancellation) {
        var closure = ((MemberAccessExpressionSyntax)((InvocationExpressionSyntax)scopedCall).Expression).Expression;
        return closure is InvocationExpressionSyntax { Expression: var factory }
            && model.GetMemberGroup(factory, cancellation).Any(static method => IsInClosures(method.ContainingType));
    }

    public static bool IsInClosures(ITypeSymbol? type) =>
        type?.ContainingNamespace is { Name: "Closures", ContainingNamespace.IsGlobalNamespace: true };

    static ScopedArgument? ReadScoped(ITypeSymbol type) {
        if (type is not INamedTypeSymbol { Name: "Scoped", TypeArguments: [INamedTypeSymbol closure] } || !IsInClosures(type))
            return null;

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
        INamedTypeSymbol named => named.TypeArguments.Select(FindUnusable).FirstOrDefault(static found => found is not null)
            ?? (named.ContainingType is { } outer ? FindUnusable(outer) : null),
        _ => null,
    };

    static string NamespaceOf(SyntaxNode call, SemanticModel model, CancellationToken cancellation) =>
        model.GetEnclosingSymbol(call.SpanStart, cancellation)?.ContainingNamespace is { IsGlobalNamespace: false } containing
            ? containing.ToDisplayString(SourceWriter.NamespaceFormat)
            : "";
}