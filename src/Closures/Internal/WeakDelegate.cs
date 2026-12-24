using System.Diagnostics.CodeAnalysis;

namespace Closures;

/// <summary>
/// The value a closure map stores for a key: a weak reference to the key's delegate.
/// </summary>
/// <remarks>
/// It must refer to neither the map nor its context. On .NET 10 a
/// <see cref="System.Runtime.CompilerServices.ConditionalWeakTable{TKey, TValue}"/> keeps a value
/// alive for as long as its key lives, also after the table is dropped. The delegate itself as the
/// value would therefore keep every owner alive that ever looked the key up.
/// </remarks>
sealed class WeakDelegate<TDelegate> where TDelegate : Delegate {
    readonly WeakReference<TDelegate> reference = new(null!);

    /// <summary>Gets the delegate, unless none was set or it was collected.</summary>
    public bool TryGet([NotNullWhen(true)] out TDelegate? current) => reference.TryGetTarget(out current);

    /// <summary>
    /// Returns the current delegate, or makes <paramref name="candidate"/> the current one if
    /// there is none. All threads get the same delegate.
    /// </summary>
    public TDelegate GetOrSet(TDelegate candidate) {
        lock (reference) {
            if (reference.TryGetTarget(out var current)) return current;
            reference.SetTarget(candidate);
            return candidate;
        }
    }
}