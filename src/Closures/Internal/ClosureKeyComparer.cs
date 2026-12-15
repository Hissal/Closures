using System.Runtime.CompilerServices;

namespace Closures;

/// <summary>
/// Compares closures as keys of the delegate conversion caches: by their
/// delegate and by the identity of their context.
/// </summary>
/// <remarks>
/// A cached delegate holds the context of the closure that created it, so
/// two closures may share it only when they hold the same context. Value
/// equality is not enough for a reference type: two distinct objects that
/// compare equal are different contexts, and a delegate bound to one must
/// not be handed out for the other.
/// </remarks>
internal sealed class ClosureKeyComparer<TClosure, TContext, TDelegate> : IEqualityComparer<TClosure>
    where TClosure : struct, IClosure<TContext, TDelegate>
    where TDelegate : Delegate {
    public static readonly ClosureKeyComparer<TClosure, TContext, TDelegate> Instance = new();

    ClosureKeyComparer() { }

    public bool Equals(TClosure x, TClosure y) =>
        ContextIdentity<TContext>.AreSame(x.Context, y.Context)
        && EqualityComparer<TDelegate>.Default.Equals(x.Delegate, y.Delegate);

    public int GetHashCode(TClosure closure) =>
        HashCode.Combine(ContextIdentity<TContext>.GetHashCode(closure.Context), closure.Delegate);
}

/// <summary>
/// Identity of a closure context: a value type by value, a reference type
/// by reference.
/// </summary>
internal static class ContextIdentity<TContext> {
    public static bool AreSame(TContext x, TContext y) {
        if (typeof(TContext).IsValueType)
            return EqualityComparer<TContext>.Default.Equals(x, y);

        object? a = x;
        object? b = y;
        if (ReferenceEquals(a, b))
            return true;
        if (a is null || b is null)
            return false;

        // A value boxed into an object or interface context is still a
        // value: compare it as one, as an unboxed context would be.
        return a.GetType().IsValueType && a.Equals(b);
    }

    public static int GetHashCode(TContext context) {
        if (typeof(TContext).IsValueType)
            return EqualityComparer<TContext>.Default.GetHashCode(context!);

        object? value = context;
        if (value is null)
            return 0;

        return value.GetType().IsValueType ? value.GetHashCode() : RuntimeHelpers.GetHashCode(value);
    }
}
