using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Closures.Generators;

/// <summary>Writes the generated code. It has to compile as C# 9, the version Unity uses.</summary>
internal static class SourceWriter {
    public const string BoxNamespace = "Closures.Generated";

    static readonly SymbolDisplayFormat s_type = SymbolDisplayFormat.FullyQualifiedFormat;
    static readonly SymbolDisplayFormat s_annotatedType = s_type.AddMiscellaneousOptions(
        SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>Escapes keywords, as a namespace may be named <c>@event</c>.</summary>
    public static readonly SymbolDisplayFormat NamespaceFormat = s_type.WithGlobalNamespaceStyle(SymbolDisplayGlobalNamespaceStyle.Omitted);

    /// <summary>The type that declares the method, or that an extension method extends.</summary>
    public static ITypeSymbol ReceiverType(IMethodSymbol method) => method.ReducedFrom?.Parameters[0].Type ?? method.ContainingType;

    /// <summary>Name of the overload's receiver parameter.</summary>
    public static string ReceiverName(IMethodSymbol method) => Unused("__self", method);

    /// <summary>A name that no parameter of the method starts with, as the overload keeps those names.</summary>
    static string Unused(string name, IMethodSymbol method) {
        while (method.Parameters.Any(parameter => parameter.Name.StartsWith(name, StringComparison.Ordinal))) name += "_";
        return name;
    }

    public static Overload Write(IMethodSymbol method, ImmutableArray<PassedParameter> parameters, string callNamespace) {
        var boxes = ImmutableArray.CreateBuilder<Box>();
        var contexts = new List<string>();
        var declared = new List<string>();
        var passed = new List<string>();
        string open = "", close = "";
        string receiver = ReceiverName(method), boxPrefix = Unused("__box", method), contextPrefix = Unused("TContext", method);

        foreach (var (parameter, scoped, attributes, defaultValue) in parameters) {
            string name = "@" + parameter.Name;
            string suffix = defaultValue is null ? "" : " = " + defaultValue;
            if (scoped is null) {
                string modifier = parameter.RefKind switch {
                    RefKind.None => "",
                    RefKind.Ref => "ref ",
                    RefKind.Out => "out ",
                    _ => "in ",
                };
                declared.Add(attributes + (parameter.IsParams ? "params " : "") + modifier + parameter.Type.ToDisplayString(s_type) + " " + name + suffix);
                passed.Add($"{name}: {modifier}{name}");
                continue;
            }

            int index = contexts.Count;
            string context = contextPrefix + index;
            contexts.Add(context);
            string boxName = boxPrefix + index;
            var box = WriteBox((INamedTypeSymbol)parameter.Type, scoped);
            boxes.Add(box);

            declared.Add($"global::Closures.Scoped<{ClosureType(scoped, context)}> {name}{suffix}");
            passed.Add($"{name}: {boxName}.Delegate");
            open += $"        var {boxName} = global::{BoxNamespace}.{box.Name}<{context}>.Rent({name}.Closure);\n        try {{\n";
            close = $"        }}\n        finally {{\n            {boxName}.Return();\n        }}\n" + close;
        }

        string target = method.ReducedFrom is { } extension
            ? $"{extension.ContainingType.ToDisplayString(s_type)}.@{method.Name}({receiver}, "
            : $"{receiver}.@{method.Name}(";
        // The result keeps its nullability, so callers still get null warnings. Parameters
        // have none, so the closure's own annotations never cause a warning.
        string source = $$"""
            #nullable enable annotations
                internal static {{(method.ReturnsVoid ? "void" : method.ReturnType.ToDisplayString(s_annotatedType))}}
            #nullable disable annotations
                @{{method.Name}}<{{string.Join(", ", contexts)}}>(this {{ReceiverType(method).ToDisplayString(s_type)}} {{receiver}}, {{string.Join(", ", declared)}}) {
            {{open}}            {{(method.ReturnsVoid ? "" : "return ")}}{{target}}{{string.Join(", ", passed)}});
            {{close}}    }

            """;

        string signature = $"{Id(ReceiverType(method))}.{method.Name}({string.Join(",", parameters.Select(static passed =>
            (passed.Scoped is { } scoped ? "scoped " + scoped.Closure.Name + " " + Id(scoped.Arg) + " " + Id(scoped.Result) : (passed.Parameter.RefKind == RefKind.None ? "" : "ref ") + Id(passed.Parameter.Type))))})";
        return new Overload(callNamespace, (method.ReducedFrom ?? method).OriginalDefinition.GetDocumentationCommentId() ?? "", signature, source.Replace("\r\n", "\n"), new EquatableArray<Box>(boxes.ToImmutable()));
    }

    /// <summary>Writes a pooled box whose delegate has exactly the type the method takes.</summary>
    static Box WriteBox(INamedTypeSymbol delegateType, ScopedArgument scoped) {
        string closure = ClosureType(scoped, "TContext");
        string arg = scoped.Arg is null ? "" : scoped.Arg.ToDisplayString(s_type) + " arg";
        string result = scoped.Result?.ToDisplayString(s_type) ?? "void";
        string name = $"{delegateType.Name}Box_{Hash(Id(delegateType))}";

        string source = $$"""
                internal sealed class {{name}}<TContext> : global::Closures.CompilerServices.DelegateBox<{{name}}<TContext>, {{closure}}> {
                    public readonly {{delegateType.ToDisplayString(s_type)}} Delegate;

                    {{name}}() { Delegate = Invoke; }

                    public static {{name}}<TContext> Rent({{closure}} closure) {
                        if (closure.Delegate is null) ThrowNoDelegate();
                        var box = TakeIdle() ?? new {{name}}<TContext>();
                        box.closure = closure;
                        return box;
                    }

                    {{result}} Invoke({{arg}}) {
                        var current = closure;
                        if (current.Delegate is null) ThrowLateCall();
                        {{(scoped.Result is null ? "" : "return ")}}current.Invoke({{(scoped.Arg is null ? "" : "arg")}});
                    }
                }

            """;
        return new Box(name, source.Replace("\r\n", "\n"));
    }

    static string ClosureType(ScopedArgument scoped, string context) {
        string arg = scoped.Arg is null ? "" : ", " + scoped.Arg.ToDisplayString(s_type);
        string result = scoped.Result is null ? "" : ", " + scoped.Result.ToDisplayString(s_type);
        return $"global::Closures.{scoped.Closure.Name}<{context}{arg}{result}>";
    }

    /// <summary>
    /// Identifies a type the way overloads do: without tuple element names, nullability or
    /// the difference between <c>dynamic</c> and <c>object</c>.
    /// </summary>
    public static string Id(ITypeSymbol? type) => type is null ? "-" : DocumentationCommentId.CreateReferenceId(type);

    /// <summary>FNV-1a, 64 bits; string.GetHashCode differs between runs.</summary>
    static string Hash(string text) {
        ulong hash = 14695981039346656037;
        foreach (char c in text) hash = unchecked((hash ^ c) * 1099511628211);
        return hash.ToString("x16");
    }
}