using Closures.CompilerServices;

namespace Closures;

internal sealed class ActionBox<TContext> : DelegateBox<ActionBox<TContext>, ClosureAction<TContext>> {
    public readonly Action Delegate;

    ActionBox() => Delegate = Invoke;

    public static ActionBox<TContext> Rent(ClosureAction<TContext> closure) {
        if (closure.Delegate is null) ThrowNoDelegate();
        var box = TakeIdle() ?? new ActionBox<TContext>();
        box.closure = closure;
        return box;
    }

    void Invoke() {
        var current = closure;
        if (current.Delegate is null) ThrowLateCall();
        current.Invoke();
    }
}

internal sealed class ActionBox<TContext, TArg> : DelegateBox<ActionBox<TContext, TArg>, ClosureAction<TContext, TArg>> {
    public readonly Action<TArg> Delegate;

    ActionBox() => Delegate = Invoke;

    public static ActionBox<TContext, TArg> Rent(ClosureAction<TContext, TArg> closure) {
        if (closure.Delegate is null) ThrowNoDelegate();
        var box = TakeIdle() ?? new ActionBox<TContext, TArg>();
        box.closure = closure;
        return box;
    }

    void Invoke(TArg arg) {
        var current = closure;
        if (current.Delegate is null) ThrowLateCall();
        current.Invoke(arg);
    }
}

internal sealed class FuncBox<TContext, TResult> : DelegateBox<FuncBox<TContext, TResult>, ClosureFunc<TContext, TResult>> {
    public readonly Func<TResult> Delegate;

    FuncBox() => Delegate = Invoke;

    public static FuncBox<TContext, TResult> Rent(ClosureFunc<TContext, TResult> closure) {
        if (closure.Delegate is null) ThrowNoDelegate();
        var box = TakeIdle() ?? new FuncBox<TContext, TResult>();
        box.closure = closure;
        return box;
    }

    TResult Invoke() {
        var current = closure;
        if (current.Delegate is null) ThrowLateCall();
        return current.Invoke();
    }
}

internal sealed class FuncBox<TContext, TArg, TResult> : DelegateBox<FuncBox<TContext, TArg, TResult>, ClosureFunc<TContext, TArg, TResult>> {
    public readonly Func<TArg, TResult> Delegate;

    FuncBox() => Delegate = Invoke;

    public static FuncBox<TContext, TArg, TResult> Rent(ClosureFunc<TContext, TArg, TResult> closure) {
        if (closure.Delegate is null) ThrowNoDelegate();
        var box = TakeIdle() ?? new FuncBox<TContext, TArg, TResult>();
        box.closure = closure;
        return box;
    }

    TResult Invoke(TArg arg) {
        var current = closure;
        if (current.Delegate is null) ThrowLateCall();
        return current.Invoke(arg);
    }
}