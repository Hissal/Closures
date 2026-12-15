using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Closures.CompilerServices;

/// <summary>
/// A reusable object with one permanent delegate that invokes whichever closure the
/// box holds. Idle boxes wait in a per-thread list, so a box rented and returned on
/// the same thread costs no allocation and no locking.
/// </summary>
/// <remarks>
/// Public only for the overloads the source generator writes into other assemblies; do not
/// use it directly. Compiled assemblies depend on its public and protected members, so
/// removing or changing one is a breaking change.
/// </remarks>
/// <typeparam name="TSelf">The deriving box type; each has its own idle list.</typeparam>
/// <typeparam name="TClosure">The closure type the box holds.</typeparam>
[EditorBrowsable(EditorBrowsableState.Never)]
public abstract class DelegateBox<TSelf, TClosure>
    where TSelf : DelegateBox<TSelf, TClosure>
    where TClosure : struct {
    /// <summary>More than nested use on one thread normally needs.</summary>
    const int MaxIdle = 32;

    [ThreadStatic] static TSelf? s_idle;

    /// <summary>The rented closure, or <c>default</c> while the box is idle.</summary>
    protected TClosure closure;

    TSelf? nextIdle;
    int idleCount; // Boxes in the list from this one on; only valid while idle.

    /// <summary>Takes an idle box, or returns null when the caller must create one.</summary>
    // Inlined so that the JIT knows the exact box type; without that, each access to the
    // per-thread list needs a generic lookup, and Once takes about a third longer.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected static TSelf? TakeIdle() {
        var box = s_idle;
        if (box is null || ClosureManager.DetectLateCalls) return null;

        s_idle = box.nextIdle;
        box.nextIdle = null;
        return box;
    }

    /// <summary>Ends the rental: the delegate throws until the box is rented again.</summary>
    /// <returns>False when this thread keeps enough idle boxes and did not take this one.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Return() {
        closure = default;

        int count = s_idle is null ? 1 : s_idle.idleCount + 1;
        if (count > MaxIdle) return false;

        idleCount = count;
        nextIdle = s_idle;
        s_idle = (TSelf)this;
        return true;
    }

    [DoesNotReturn]
    protected static void ThrowLateCall() => throw new ObjectDisposedException(
        objectName: null,
        "A delegate from UseScoped or Scoped was called after its scope ended. "
        + "The method it was passed to kept it; give that method a delegate that stays valid instead.");

    [DoesNotReturn]
    protected static void ThrowNoDelegate() =>
        throw new ArgumentException("The closure has no delegate to invoke.", nameof(closure));
}