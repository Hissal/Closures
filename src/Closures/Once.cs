namespace Closures;

public static partial class ClosureExtensions {
    /// <summary>
    /// Returns a delegate that invokes the closure, for a method that calls it exactly
    /// once, now or later, on any thread. Creating it does not allocate once the pool is warm.
    /// </summary>
    /// <remarks>
    /// The first call gives the delegate object back for reuse, just before the closure
    /// runs. A second call throws <see cref="ObjectDisposedException"/> at first, but
    /// silently runs another closure once the object has a new owner. Set
    /// <see cref="ClosureManager.DetectLateCalls"/> to make every second call throw.
    /// A delegate that is never called is garbage collected like any other object.
    /// </remarks>
    /// <param name="closure">The closure the delegate invokes.</param>
    /// <returns>A delegate that may be called once.</returns>
    /// <exception cref="ArgumentException">The closure has no delegate.</exception>
    public static Action Once<TContext>(this ClosureAction<TContext> closure) => OnceActionBox<TContext>.Rent(closure).Delegate;

    /// <inheritdoc cref="Once{TContext}(ClosureAction{TContext})"/>
    public static Action<TArg> Once<TContext, TArg>(this ClosureAction<TContext, TArg> closure) => OnceActionBox<TContext, TArg>.Rent(closure).Delegate;

    /// <inheritdoc cref="Once{TContext}(ClosureAction{TContext})"/>
    public static Func<TResult> Once<TContext, TResult>(this ClosureFunc<TContext, TResult> closure) => OnceFuncBox<TContext, TResult>.Rent(closure).Delegate;

    /// <inheritdoc cref="Once{TContext}(ClosureAction{TContext})"/>
    public static Func<TArg, TResult> Once<TContext, TArg, TResult>(this ClosureFunc<TContext, TArg, TResult> closure) => OnceFuncBox<TContext, TArg, TResult>.Rent(closure).Delegate;
}