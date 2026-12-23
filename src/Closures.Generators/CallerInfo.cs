using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Closures.Generators;

/// <summary>
/// Keeps attributes such as <c>[CallerMemberName]</c> working. An optional parameter that a
/// call does not pass is normally left out of the overload, but the compiler would then fill
/// in caller info for the generated call instead of the user's.
/// </summary>
internal static class CallerInfo {
    const string CompilerServices = "System.Runtime.CompilerServices";
    const string ArgumentExpression = "CallerArgumentExpressionAttribute";

    /// <summary>
    /// Adds the optional parameters the call did not pass, when the method takes caller info.
    /// All of them, passed or not, so that every call gives the same overload. With only some,
    /// two calls could give equal signatures, or an overload in which an argument for one
    /// parameter binds to another.
    /// </summary>
    public static ImmutableArray<PassedParameter> AddTo(
        ImmutableArray<PassedParameter> passed, IMethodSymbol method, Compilation compilation, CancellationToken cancellation) {
        if (!method.Parameters.Any(static parameter => parameter.IsOptional && parameter.GetAttributes().Any(IsCallerInfo))) return passed;

        var all = ImmutableArray.CreateBuilder<PassedParameter>();
        bool afterOptional = false;
        foreach (var parameter in method.Parameters) {
            var given = passed.FirstOrDefault(given => given.Parameter.Ordinal == parameter.Ordinal);
            if (given?.Scoped is not null) {
                // C# wants a default after an optional parameter. No call can use this one,
                // as the closure is what the type arguments are inferred from.
                all.Add(given with { Default = afterOptional ? "default" : null });
            }
            else if (parameter.IsOptional) {
                // Not possible to repeat; keep to what the call passes.
                if (WriteDefault(parameter) is not { } value || !ScopedCallAnalyzer.CanName(parameter.Type, compilation)) return passed;
                all.Add(new PassedParameter(parameter, null, WriteAttributes(parameter, method, compilation, cancellation), value));
                afterOptional = true;
            }
            else if (given is not null) {
                if (afterOptional && !parameter.IsParams) return passed;
                all.Add(given);
            }
        }
        return all.ToImmutable();
    }

    // The compiler, too, goes by the name. An unresolved attribute may come from another
    // generator, such as PolySharp, whose output is not visible here.
    static bool IsCallerInfo(AttributeData attribute) =>
        NameOf(attribute) is "CallerMemberNameAttribute" or "CallerFilePathAttribute" or "CallerLineNumberAttribute" or ArgumentExpression
        && (attribute.AttributeClass is IErrorTypeSymbol || attribute.AttributeClass!.ContainingNamespace.ToDisplayString() == CompilerServices);

    static string? NameOf(AttributeData attribute) => attribute.AttributeClass switch {
        IErrorTypeSymbol { Name: var name } when !name.EndsWith("Attribute", StringComparison.Ordinal) => name + "Attribute",
        { Name: var name } => name,
        null => null,
    };

    static string WriteAttributes(IParameterSymbol parameter, IMethodSymbol method, Compilation compilation, CancellationToken cancellation) {
        string written = "";
        foreach (var attribute in parameter.GetAttributes().Where(IsCallerInfo)) {
            string name = NameOf(attribute)!;
            // Without the attribute the method gets its default value: no information, but
            // nothing about the generated code either.
            if (attribute.AttributeClass is not IErrorTypeSymbol && !CanUse(name, compilation)) continue;

            string argument = "";
            if (name == ArgumentExpression) {
                if (ReadArgument(attribute, compilation, cancellation) is not { } target) continue;
                if (target == method.ReducedFrom?.Parameters[0].Name) target = SourceWriter.ReceiverName(method);
                argument = "(" + SymbolDisplay.FormatLiteral(target, quote: true) + ")";
            }
            written += $"[global::{CompilerServices}.{name}{argument}] ";
        }
        return written;
    }

    /// <summary>
    /// False when the project cannot name the attribute: older frameworks lack some of them,
    /// and a library may have been compiled with an internal copy. Among several copies the
    /// compiler prefers the project's own and then the core library's.
    /// </summary>
    static bool CanUse(string name, Compilation compilation) {
        var found = compilation.GetTypesByMetadataName(CompilerServices + "." + name)
            .Where(type => compilation.IsSymbolAccessibleWithin(type, compilation.Assembly)).ToArray();
        var coreLibrary = compilation.ObjectType.ContainingAssembly;
        return found.Length == 1 || found.Any(type =>
            SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly)
            || SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, coreLibrary));
    }

    static string? ReadArgument(AttributeData attribute, Compilation compilation, CancellationToken cancellation) {
        if (attribute.ConstructorArguments is [{ Value: string name }]) return name;

        // An unresolved attribute has no constructor to give its arguments to.
        return attribute.ApplicationSyntaxReference?.GetSyntax(cancellation) is AttributeSyntax { ArgumentList.Arguments: [{ Expression: var argument }] }
            ? compilation.GetSemanticModel(argument.SyntaxTree).GetConstantValue(argument, cancellation).Value as string
            : null;
    }

    /// <summary>The default value as C#, or null when it cannot be written as one.</summary>
    static string? WriteDefault(IParameterSymbol parameter) {
        var type = parameter.Type;
        if (type.TypeKind == TypeKind.Dynamic) return null; // Passing it on would make the call dynamic.
        // [Optional] without a value gives default, except that object gets Type.Missing.
        if (!parameter.HasExplicitDefaultValue) return type.SpecialType == SpecialType.System_Object ? null : "default";

        object? value = parameter.ExplicitDefaultValue;
        if (value is null) return "default";
        if (value is DateTime || (type.IsReferenceType && type.SpecialType != SpecialType.System_String)) return null; // Only possible through attributes.

        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable) type = nullable.TypeArguments[0];
        string literal = SymbolDisplay.FormatPrimitive(value, quoteStrings: true, useHexadecimalNumbers: false)!;
        return value switch {
            float number when float.IsNaN(number) => "float.NaN",
            float number when float.IsInfinity(number) => number > 0 ? "float.PositiveInfinity" : "float.NegativeInfinity",
            float => literal + "f",
            double number when double.IsNaN(number) => "double.NaN",
            double number when double.IsInfinity(number) => number > 0 ? "double.PositiveInfinity" : "double.NegativeInfinity",
            double => literal + "d",
            decimal => literal + "m",
            // The cast is for enums and the smaller integer types.
            _ => $"({type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})({literal})",
        };
    }
}