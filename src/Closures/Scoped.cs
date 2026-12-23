namespace Closures;

/// <summary>
/// A closure lent to a single method call. It is not a delegate and does not convert to
/// one: the source generator adds an overload that accepts it to the method being called.
/// </summary>
/// <remarks>A ref struct, so it cannot be stored in a field or captured by a lambda.</remarks>
/// <typeparam name="TClosure">The closure type.</typeparam>
public readonly ref struct Scoped<TClosure> where TClosure : struct {
    /// <summary>The closure being lent.</summary>
    public TClosure Closure { get; }

    internal Scoped(TClosure closure) => Closure = closure;
}

public static partial class ClosureExtensions {
    /// <summary>
    /// Passes the closure to a method that takes a delegate, without allocating. Write it
    /// directly as the argument: <c>enemies.ForEach(closure.Scoped())</c>. The method must
    /// not use the delegate after it returns.
    /// </summary>
    /// <remarks>
    /// A source generator adds the overload this needs. Where it cannot, such as for static
    /// and generic methods, it reports an error; use <c>UseScoped</c> there, with the same
    /// limit: lazy LINQ operators call the delegate after they return. The delegate
    /// object is reused, so a late call throws <see cref="ObjectDisposedException"/> at
    /// first, but silently runs another closure once the object has a new owner. Set
    /// <see cref="ClosureManager.DetectLateCalls"/> to make every late call throw.
    /// </remarks>
    /// <param name="closure">The closure to pass.</param>
    public static Scoped<ClosureAction<TContext>> Scoped<TContext>(this ClosureAction<TContext> closure) => new(closure);

    /// <inheritdoc cref="Scoped{TContext}(ClosureAction{TContext})"/>
    public static Scoped<ClosureAction<TContext, TArg>> Scoped<TContext, TArg>(this ClosureAction<TContext, TArg> closure) => new(closure);

    /// <inheritdoc cref="Scoped{TContext}(ClosureAction{TContext})"/>
    public static Scoped<ClosureFunc<TContext, TResult>> Scoped<TContext, TResult>(this ClosureFunc<TContext, TResult> closure) => new(closure);

    /// <inheritdoc cref="Scoped{TContext}(ClosureAction{TContext})"/>
    public static Scoped<ClosureFunc<TContext, TArg, TResult>> Scoped<TContext, TArg, TResult>(this ClosureFunc<TContext, TArg, TResult> closure) => new(closure);
}