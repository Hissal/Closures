namespace Closures;

/// <summary>
/// Holds one closure and one delegate that stays the same for the life of the slot, so
/// an event handler can be removed again and the context can change without allocating.
/// </summary>
/// <remarks>
/// Only creating the slot allocates. Create it once, for example in a field, and reuse it.
/// The slot owns its delegate, so the delegate may be stored and called any number of times.
/// </remarks>
/// <typeparam name="TContext">The type of the captured context.</typeparam>
public sealed class ClosureActionSlot<TContext> {
    readonly Action<TContext> callback;

    /// <summary>
    /// The context the next call receives. Setting it also affects calls that are
    /// already scheduled; they see the latest value.
    /// </summary>
    /// <remarks>
    /// Access is not synchronized. Set it on the thread that calls the delegate, or
    /// make sure the two cannot overlap.
    /// </remarks>
    public TContext Context { get; set; }

    /// <summary>Invokes the closure with the current <see cref="Context"/>. Always the same delegate object.</summary>
    public Action Action { get; }

    /// <summary>Creates a slot that holds <paramref name="closure"/>.</summary>
    /// <exception cref="ArgumentException">The closure has no delegate.</exception>
    public ClosureActionSlot(ClosureAction<TContext> closure) {
        callback = closure.Delegate ?? throw new ArgumentException("The closure has no delegate to invoke.", nameof(closure));
        Context = closure.Context;
        Action = Invoke;
    }

    void Invoke() => callback(Context);
}

/// <inheritdoc cref="ClosureActionSlot{TContext}"/>
/// <typeparam name="TContext">The type of the captured context.</typeparam>
/// <typeparam name="TArg">The type of argument the delegate takes.</typeparam>
public sealed class ClosureActionSlot<TContext, TArg> {
    readonly Action<TContext, TArg> callback;

    /// <summary>
    /// The context the next call receives. Setting it also affects calls that are
    /// already scheduled; they see the latest value.
    /// </summary>
    /// <remarks>
    /// Access is not synchronized. Set it on the thread that calls the delegate, or
    /// make sure the two cannot overlap.
    /// </remarks>
    public TContext Context { get; set; }

    /// <summary>Invokes the closure with the current <see cref="Context"/>. Always the same delegate object.</summary>
    public Action<TArg> Action { get; }

    /// <summary>Creates a slot that holds <paramref name="closure"/>.</summary>
    /// <exception cref="ArgumentException">The closure has no delegate.</exception>
    public ClosureActionSlot(ClosureAction<TContext, TArg> closure) {
        callback = closure.Delegate ?? throw new ArgumentException("The closure has no delegate to invoke.", nameof(closure));
        Context = closure.Context;
        Action = Invoke;
    }

    void Invoke(TArg arg) => callback(Context, arg);
}

/// <inheritdoc cref="ClosureActionSlot{TContext}"/>
/// <typeparam name="TContext">The type of the captured context.</typeparam>
/// <typeparam name="TResult">The type of result the delegate returns.</typeparam>
public sealed class ClosureFuncSlot<TContext, TResult> {
    readonly Func<TContext, TResult> callback;

    /// <summary>
    /// The context the next call receives. Setting it also affects calls that are
    /// already scheduled; they see the latest value.
    /// </summary>
    /// <remarks>
    /// Access is not synchronized. Set it on the thread that calls the delegate, or
    /// make sure the two cannot overlap.
    /// </remarks>
    public TContext Context { get; set; }

    /// <summary>Invokes the closure with the current <see cref="Context"/>. Always the same delegate object.</summary>
    public Func<TResult> Func { get; }

    /// <summary>Creates a slot that holds <paramref name="closure"/>.</summary>
    /// <exception cref="ArgumentException">The closure has no delegate.</exception>
    public ClosureFuncSlot(ClosureFunc<TContext, TResult> closure) {
        callback = closure.Delegate ?? throw new ArgumentException("The closure has no delegate to invoke.", nameof(closure));
        Context = closure.Context;
        Func = Invoke;
    }

    TResult Invoke() => callback(Context);
}

/// <inheritdoc cref="ClosureActionSlot{TContext}"/>
/// <typeparam name="TContext">The type of the captured context.</typeparam>
/// <typeparam name="TArg">The type of argument the delegate takes.</typeparam>
/// <typeparam name="TResult">The type of result the delegate returns.</typeparam>
public sealed class ClosureFuncSlot<TContext, TArg, TResult> {
    readonly Func<TContext, TArg, TResult> callback;

    /// <summary>
    /// The context the next call receives. Setting it also affects calls that are
    /// already scheduled; they see the latest value.
    /// </summary>
    /// <remarks>
    /// Access is not synchronized. Set it on the thread that calls the delegate, or
    /// make sure the two cannot overlap.
    /// </remarks>
    public TContext Context { get; set; }

    /// <summary>Invokes the closure with the current <see cref="Context"/>. Always the same delegate object.</summary>
    public Func<TArg, TResult> Func { get; }

    /// <summary>Creates a slot that holds <paramref name="closure"/>.</summary>
    /// <exception cref="ArgumentException">The closure has no delegate.</exception>
    public ClosureFuncSlot(ClosureFunc<TContext, TArg, TResult> closure) {
        callback = closure.Delegate ?? throw new ArgumentException("The closure has no delegate to invoke.", nameof(closure));
        Context = closure.Context;
        Func = Invoke;
    }

    TResult Invoke(TArg arg) => callback(Context, arg);
}