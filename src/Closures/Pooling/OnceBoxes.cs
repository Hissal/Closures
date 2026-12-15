using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Closures.CompilerServices;

namespace Closures;

/// <summary>
/// A box whose first invocation ends the rental. That may happen on another thread than
/// the one that rented it, so boxes a thread has no room for go to a shared store.
/// </summary>
internal abstract class OnceBox<TSelf, TClosure> : DelegateBox<TSelf, TClosure>
    where TSelf : OnceBox<TSelf, TClosure>
    where TClosure : struct {
    const int MaxShared = 1024;

    static readonly object s_sharedLock = new();
    static TSelf? s_shared;
    static volatile int s_sharedCount;

    TSelf? nextShared;
    int armed;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected static TSelf? TakeIdleOrShared() => TakeIdle() ?? TakeShared();

    static TSelf? TakeShared() {
        if (s_sharedCount == 0 || ClosureManager.DetectLateCalls) return null;

        lock (s_sharedLock) {
            var box = s_shared;
            if (box is null) return null;

            s_shared = box.nextShared;
            box.nextShared = null;
            s_sharedCount--;
            return box;
        }
    }

    void Share() {
        lock (s_sharedLock) {
            if (s_sharedCount == MaxShared) return; // Enough; leave it to the GC.

            nextShared = s_shared;
            s_shared = (TSelf)this;
            s_sharedCount++;
        }
    }

    protected void Arm(TClosure newClosure) {
        closure = newClosure;
        Volatile.Write(ref armed, 1);
    }

    /// <summary>
    /// Takes the closure out and returns the box, so the closure runs after this and
    /// may throw or use <c>Once</c> itself. Of several racing calls, one gets through.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected TClosure Claim() {
        if (Interlocked.Exchange(ref armed, 0) == 0) ThrowSecondCall();
        var claimed = closure;
        if (!Return()) Share();
        return claimed;
    }

    [DoesNotReturn]
    static void ThrowSecondCall() => throw new ObjectDisposedException(
        objectName: null,
        "A delegate from Once was called more than once. "
        + "Give the method that calls it a delegate that stays valid instead.");
}

internal sealed class OnceActionBox<TContext> : OnceBox<OnceActionBox<TContext>, ClosureAction<TContext>> {
    public readonly Action Delegate;

    OnceActionBox() => Delegate = Invoke;

    public static OnceActionBox<TContext> Rent(ClosureAction<TContext> closure) {
        if (closure.Delegate is null) ThrowNoDelegate();
        var box = TakeIdleOrShared() ?? new OnceActionBox<TContext>();
        box.Arm(closure);
        return box;
    }

    void Invoke() => Claim().Invoke();
}

internal sealed class OnceActionBox<TContext, TArg> : OnceBox<OnceActionBox<TContext, TArg>, ClosureAction<TContext, TArg>> {
    public readonly Action<TArg> Delegate;

    OnceActionBox() => Delegate = Invoke;

    public static OnceActionBox<TContext, TArg> Rent(ClosureAction<TContext, TArg> closure) {
        if (closure.Delegate is null) ThrowNoDelegate();
        var box = TakeIdleOrShared() ?? new OnceActionBox<TContext, TArg>();
        box.Arm(closure);
        return box;
    }

    void Invoke(TArg arg) => Claim().Invoke(arg);
}

internal sealed class OnceFuncBox<TContext, TResult> : OnceBox<OnceFuncBox<TContext, TResult>, ClosureFunc<TContext, TResult>> {
    public readonly Func<TResult> Delegate;

    OnceFuncBox() => Delegate = Invoke;

    public static OnceFuncBox<TContext, TResult> Rent(ClosureFunc<TContext, TResult> closure) {
        if (closure.Delegate is null) ThrowNoDelegate();
        var box = TakeIdleOrShared() ?? new OnceFuncBox<TContext, TResult>();
        box.Arm(closure);
        return box;
    }

    TResult Invoke() => Claim().Invoke();
}

internal sealed class OnceFuncBox<TContext, TArg, TResult> : OnceBox<OnceFuncBox<TContext, TArg, TResult>, ClosureFunc<TContext, TArg, TResult>> {
    public readonly Func<TArg, TResult> Delegate;

    OnceFuncBox() => Delegate = Invoke;

    public static OnceFuncBox<TContext, TArg, TResult> Rent(ClosureFunc<TContext, TArg, TResult> closure) {
        if (closure.Delegate is null) ThrowNoDelegate();
        var box = TakeIdleOrShared() ?? new OnceFuncBox<TContext, TArg, TResult>();
        box.Arm(closure);
        return box;
    }

    TResult Invoke(TArg arg) => Claim().Invoke(arg);
}