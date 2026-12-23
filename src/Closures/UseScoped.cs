namespace Closures;

public static partial class ClosureExtensions {
    /// <summary>
    /// Runs <paramref name="use"/> with a delegate that invokes the closure, without
    /// allocating. The delegate is valid only until <paramref name="use"/> returns.
    /// </summary>
    /// <remarks>
    /// Use it to hand a closure to a method that takes a plain delegate and calls it
    /// before returning. Do not let the delegate outlive <paramref name="use"/>: not in
    /// a field, an event, an <c>async</c> callback, a method that returns a task, or a lazy
    /// LINQ query. <c>Where</c>, <c>Select</c> and other lazy operators call the delegate
    /// only when their result is read, so read it inside <paramref name="use"/>, for example
    /// with <c>ToArray</c>. Otherwise convert the closure with <c>ToAction</c> or
    /// <c>ToFunc</c> instead. The delegate object is reused, so a late call throws
    /// <see cref="ObjectDisposedException"/> at first, but silently runs another closure
    /// once the object has a new owner. Set <see cref="ClosureManager.DetectLateCalls"/>
    /// to make every late call throw.
    /// </remarks>
    /// <param name="closure">The closure the delegate invokes.</param>
    /// <param name="state">Passed to <paramref name="use"/>, so that it can be a static lambda.</param>
    /// <param name="use">Receives <paramref name="state"/> and the delegate.</param>
    /// <exception cref="ArgumentException">The closure has no delegate.</exception>
    public static void UseScoped<TContext, TState>(this ClosureAction<TContext> closure, TState state, Action<TState, Action> use) {
        var box = ActionBox<TContext>.Rent(closure);
        try {
            use(state, box.Delegate);
        }
        finally {
            box.Return();
        }
    }

    /// <inheritdoc cref="UseScoped{TContext, TState}(ClosureAction{TContext}, TState, Action{TState, Action})"/>
    /// <returns>The result of <paramref name="use"/>.</returns>
    public static TUseResult UseScoped<TContext, TState, TUseResult>(this ClosureAction<TContext> closure, TState state, Func<TState, Action, TUseResult> use) {
        var box = ActionBox<TContext>.Rent(closure);
        try {
            return use(state, box.Delegate);
        }
        finally {
            box.Return();
        }
    }

    /// <inheritdoc cref="UseScoped{TContext, TState}(ClosureAction{TContext}, TState, Action{TState, Action})"/>
    public static void UseScoped<TContext, TArg, TState>(this ClosureAction<TContext, TArg> closure, TState state, Action<TState, Action<TArg>> use) {
        var box = ActionBox<TContext, TArg>.Rent(closure);
        try {
            use(state, box.Delegate);
        }
        finally {
            box.Return();
        }
    }

    /// <inheritdoc cref="UseScoped{TContext, TState}(ClosureAction{TContext}, TState, Action{TState, Action})"/>
    /// <returns>The result of <paramref name="use"/>.</returns>
    public static TUseResult UseScoped<TContext, TArg, TState, TUseResult>(this ClosureAction<TContext, TArg> closure, TState state, Func<TState, Action<TArg>, TUseResult> use) {
        var box = ActionBox<TContext, TArg>.Rent(closure);
        try {
            return use(state, box.Delegate);
        }
        finally {
            box.Return();
        }
    }

    /// <inheritdoc cref="UseScoped{TContext, TState}(ClosureAction{TContext}, TState, Action{TState, Action})"/>
    public static void UseScoped<TContext, TResult, TState>(this ClosureFunc<TContext, TResult> closure, TState state, Action<TState, Func<TResult>> use) {
        var box = FuncBox<TContext, TResult>.Rent(closure);
        try {
            use(state, box.Delegate);
        }
        finally {
            box.Return();
        }
    }

    /// <inheritdoc cref="UseScoped{TContext, TState}(ClosureAction{TContext}, TState, Action{TState, Action})"/>
    /// <returns>The result of <paramref name="use"/>.</returns>
    public static TUseResult UseScoped<TContext, TResult, TState, TUseResult>(this ClosureFunc<TContext, TResult> closure, TState state, Func<TState, Func<TResult>, TUseResult> use) {
        var box = FuncBox<TContext, TResult>.Rent(closure);
        try {
            return use(state, box.Delegate);
        }
        finally {
            box.Return();
        }
    }

    /// <inheritdoc cref="UseScoped{TContext, TState}(ClosureAction{TContext}, TState, Action{TState, Action})"/>
    public static void UseScoped<TContext, TArg, TResult, TState>(this ClosureFunc<TContext, TArg, TResult> closure, TState state, Action<TState, Func<TArg, TResult>> use) {
        var box = FuncBox<TContext, TArg, TResult>.Rent(closure);
        try {
            use(state, box.Delegate);
        }
        finally {
            box.Return();
        }
    }

    /// <inheritdoc cref="UseScoped{TContext, TState}(ClosureAction{TContext}, TState, Action{TState, Action})"/>
    /// <returns>The result of <paramref name="use"/>.</returns>
    public static TUseResult UseScoped<TContext, TArg, TResult, TState, TUseResult>(this ClosureFunc<TContext, TArg, TResult> closure, TState state, Func<TState, Func<TArg, TResult>, TUseResult> use) {
        var box = FuncBox<TContext, TArg, TResult>.Rent(closure);
        try {
            return use(state, box.Delegate);
        }
        finally {
            box.Return();
        }
    }
}