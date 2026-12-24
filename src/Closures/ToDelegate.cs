namespace Closures;

public static partial class ClosureExtensions {
    /// <summary>
    /// Creates a new delegate that invokes the closure. It may be stored and called any
    /// number of times, so this is the safe choice when nothing is known about the method
    /// that receives it.
    /// </summary>
    /// <remarks>
    /// Every call allocates, about as much as a lambda that captures the context, and
    /// returns a different delegate. To unsubscribe an event handler, keep the delegate
    /// that was added, or use a <see cref="ClosureActionSlot{TContext}"/> or a
    /// <see cref="ClosureActionMap{TContext, TKey}"/>.
    /// </remarks>
    /// <param name="closure">The closure the delegate invokes.</param>
    /// <returns>A delegate that stays valid.</returns>
    /// <exception cref="ArgumentException">The closure has no delegate.</exception>
    public static Action ToAction<TContext>(this ClosureAction<TContext> closure) =>
        closure.Delegate is null ? throw NoDelegate(nameof(closure)) : () => closure.Invoke();

    /// <inheritdoc cref="ToAction{TContext}(ClosureAction{TContext})"/>
    public static Action<TArg> ToAction<TContext, TArg>(this ClosureAction<TContext, TArg> closure) =>
        closure.Delegate is null ? throw NoDelegate(nameof(closure)) : arg => closure.Invoke(arg);

    /// <inheritdoc cref="ToAction{TContext}(ClosureAction{TContext})"/>
    public static Func<TResult> ToFunc<TContext, TResult>(this ClosureFunc<TContext, TResult> closure) =>
        closure.Delegate is null ? throw NoDelegate(nameof(closure)) : () => closure.Invoke();

    /// <inheritdoc cref="ToAction{TContext}(ClosureAction{TContext})"/>
    public static Func<TArg, TResult> ToFunc<TContext, TArg, TResult>(this ClosureFunc<TContext, TArg, TResult> closure) =>
        closure.Delegate is null ? throw NoDelegate(nameof(closure)) : arg => closure.Invoke(arg);

    static ArgumentException NoDelegate(string paramName) => new("The closure has no delegate to invoke.", paramName);
}