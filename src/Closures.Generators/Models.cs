using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Closures.Generators;

// What the pipeline passes between steps. Only strings and spans, no symbols or syntax, so
// equal results compare equal and an unrelated edit does not regenerate the output.

/// <summary>The outcome for one candidate: overloads to add, or calls that cannot get one.</summary>
internal sealed record ScopedCall(EquatableArray<Overload> Overloads, EquatableArray<Problem> Problems);

/// <param name="Namespace">Namespace of the call; empty for the global namespace.</param>
/// <param name="Signature">Identifies the overload within its namespace.</param>
/// <param name="Source">The method declaration.</param>
/// <param name="Boxes">The box types the method uses.</param>
internal sealed record Overload(string Namespace, string Signature, string Source, EquatableArray<Box> Boxes);

/// <param name="Name">The type name, which also identifies the box.</param>
/// <param name="Source">The type declaration.</param>
internal sealed record Box(string Name, string Source);

internal sealed record Problem(string Reason, string FilePath, TextSpan Span, LinePositionSpan Lines) {
    public static Problem At(SyntaxNode node, string reason) {
        var location = node.GetLocation();
        return new Problem(reason, location.SourceTree?.FilePath ?? "", location.SourceSpan, location.GetLineSpan().Span);
    }

    public Location Location => Location.Create(FilePath, Span, Lines);
}

/// <summary>An array that compares by content.</summary>
internal readonly struct EquatableArray<T>(ImmutableArray<T> items) : IEquatable<EquatableArray<T>> where T : IEquatable<T> {
    public ImmutableArray<T> Items => items.IsDefault ? ImmutableArray<T>.Empty : items;

    public bool Equals(EquatableArray<T> other) => Items.SequenceEqual(other.Items);
    public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);
    public override int GetHashCode() => Items.Aggregate(17, static (hash, item) => unchecked(hash * 31 + item.GetHashCode()));
}