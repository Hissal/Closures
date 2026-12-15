using System.Diagnostics.CodeAnalysis;

namespace Closures;

/// <summary>
/// A reusable object with one permanent delegate that invokes whichever closure the
/// box holds. Idle boxes wait in a per-thread list, so a box rented and returned on
/// the same thread costs no allocation and no locking.
/// </summary>
/// <typeparam name="TSelf">The deriving box type; each has its own idle list.</typeparam>
/// <typeparam name="TClosure">The closure type the box holds.</typeparam>
internal abstract class DelegateBox<TSelf, TClosure>
    where TSelf : DelegateBox<TSelf, TClosure>
    where TClosure : struct {
    /// <summary>Only nested use needs more than one box, so few are worth keeping.</summary>
    const int MaxIdle = 32;

    [ThreadStatic] static TSelf? s_idle;

    /// <summary>The rented closure, or <c>default</c> while the box is idle.</summary>
    protected TClosure closure;

    TSelf? nextIdle;
    int idleCount; // Boxes in the list from this one on; only valid while idle.

    /// <summary>Takes an idle box, or returns null when the caller must create one.</summary>
    protected static TSelf? TakeIdle() {
        var box = s_idle;
        if (box is null || ClosureManager.DetectLateCalls) return null;

        s_idle = box.nextIdle;
        box.nextIdle = null;
        return box;
    }

    /// <summary>Ends the rental: the delegate throws until the box is rented again.</summary>
    public void Return() {
        closure = default;

        int count = s_idle is null ? 1 : s_idle.idleCount + 1;
        if (count > MaxIdle) return;

        idleCount = count;
        nextIdle = s_idle;
        s_idle = (TSelf)this;
    }

    [DoesNotReturn]
    protected static void ThrowLateCall() => throw new ObjectDisposedException(
        objectName: null,
        "A pooled closure delegate was called after its scope ended. "
        + "The method it was passed to kept it; give that method a delegate that stays valid instead.");

    [DoesNotReturn]
    protected static void ThrowNoDelegate() =>
        throw new ArgumentException("The closure has no delegate to invoke.", nameof(closure));
}