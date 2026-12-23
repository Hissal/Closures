namespace Closures;

/// <summary>
/// Creates closures whose context type is hidden and whose signature stays typed,
/// so closures with different context types can be stored together.
/// </summary>
/// <remarks>
/// A context that is an object, or a value type of up to 16 bytes without references,
/// is stored without allocating. Any other value type, such as <c>(this, item)</c>,
/// is boxed once, here. Invoking never allocates.
/// <para>
/// A closure is several words long and is not synchronized. Use a lock when one thread
/// writes a field that another thread reads or invokes. Without one, the reader can get
/// parts of two closures. Invoking that mix never passes an object of the wrong type: it
/// throws, usually <see cref="InvalidCastException"/>, or runs a callback with a context
/// that is not its own, which can be null or, for a small struct, a wrong value.
/// </para>
/// </remarks>
public static class AnyClosure {
    /// <summary>Creates an <see cref="AnyClosureAction"/> that calls <paramref name="action"/> with <paramref name="context"/>.</summary>
    public static AnyClosureAction Action<TContext>(TContext context, Action<TContext> action) =>
        new(AnyClosureAction.Invoker<TContext>.Instance, action, AnyContext.From(context));

    /// <summary>Creates an <see cref="AnyClosureAction{TArg}"/> that calls <paramref name="action"/> with <paramref name="context"/> and the argument.</summary>
    public static AnyClosureAction<TArg> Action<TContext, TArg>(TContext context, Action<TContext, TArg> action) =>
        new(AnyClosureAction<TArg>.Invoker<TContext>.Instance, action, AnyContext.From(context));

    /// <summary>Creates an <see cref="AnyClosureFunc{TResult}"/> that calls <paramref name="func"/> with <paramref name="context"/>.</summary>
    public static AnyClosureFunc<TResult> Func<TContext, TResult>(TContext context, Func<TContext, TResult> func) =>
        new(AnyClosureFunc<TResult>.Invoker<TContext>.Instance, func, AnyContext.From(context));

    /// <summary>Creates an <see cref="AnyClosureFunc{TArg, TResult}"/> that calls <paramref name="func"/> with <paramref name="context"/> and the argument.</summary>
    public static AnyClosureFunc<TArg, TResult> Func<TContext, TArg, TResult>(TContext context, Func<TContext, TArg, TResult> func) =>
        new(AnyClosureFunc<TArg, TResult>.Invoker<TContext>.Instance, func, AnyContext.From(context));

    internal static InvalidOperationException NoDelegate(string type) =>
        new($"This {type} has no delegate to invoke: it is a default value, or was created with a null delegate.");
}

/// <summary>
/// A closure with no argument and no return value, whose context type is hidden.
/// Create one with <see cref="AnyClosure.Action{TContext}(TContext, Action{TContext})"/>.
/// </summary>
/// <remarks>
/// Two closures are equal when their delegates are equal and their contexts have the
/// same type and are equal by value. Invoking a default value, or one created with a null
/// delegate, throws <see cref="InvalidOperationException"/>. A stored closure keeps its context alive.
/// A field that one thread writes while another invokes it needs a lock; see <see cref="AnyClosure"/>.
/// </remarks>
public readonly struct AnyClosureAction : IEquatable<AnyClosureAction> {
    readonly Invoker? invoker;
    readonly Delegate? @delegate;
    readonly AnyContext context;

    internal AnyClosureAction(Invoker invoker, Delegate @delegate, AnyContext context) {
        this.invoker = invoker;
        this.@delegate = @delegate;
        this.context = context;
    }

    /// <summary>Calls the delegate with the context.</summary>
    public void Invoke() {
        if (invoker is null || @delegate is null)
            throw AnyClosure.NoDelegate(nameof(AnyClosureAction));
        invoker.Invoke(@delegate, context);
    }

    public bool Equals(AnyClosureAction other) =>
        invoker == other.invoker && Equals(@delegate, other.@delegate)
        && (invoker is null || invoker.ContextEquals(context, other.context));

    public override bool Equals(object? obj) => obj is AnyClosureAction other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(@delegate, invoker?.GetContextHashCode(context) ?? 0);
    public static bool operator ==(AnyClosureAction left, AnyClosureAction right) => left.Equals(right);
    public static bool operator !=(AnyClosureAction left, AnyClosureAction right) => !left.Equals(right);

    internal abstract class Invoker : AnyInvoker {
        public abstract void Invoke(Delegate action, in AnyContext context);
    }

    internal sealed class Invoker<TContext> : Invoker {
        public static readonly Invoker<TContext> Instance = new();
        public override void Invoke(Delegate action, in AnyContext context) => ((Action<TContext>)action).Invoke(context.Get<TContext>());
        public override bool ContextEquals(in AnyContext left, in AnyContext right) => left.ContextEquals<TContext>(right);
        public override int GetContextHashCode(in AnyContext context) => context.GetContextHashCode<TContext>();
    }
}

/// <summary>
/// A closure that takes an argument and returns no value, whose context type is hidden.
/// Create one with <see cref="AnyClosure.Action{TContext, TArg}(TContext, Action{TContext, TArg})"/>.
/// </summary>
/// <typeparam name="TArg">The type of the argument.</typeparam>
/// <remarks>
/// Two closures are equal when their delegates are equal and their contexts have the
/// same type and are equal by value. Invoking a default value, or one created with a null
/// delegate, throws <see cref="InvalidOperationException"/>. A stored closure keeps its context alive.
/// A field that one thread writes while another invokes it needs a lock; see <see cref="AnyClosure"/>.
/// </remarks>
public readonly struct AnyClosureAction<TArg> : IEquatable<AnyClosureAction<TArg>> {
    readonly Invoker? invoker;
    readonly Delegate? @delegate;
    readonly AnyContext context;

    internal AnyClosureAction(Invoker invoker, Delegate @delegate, AnyContext context) {
        this.invoker = invoker;
        this.@delegate = @delegate;
        this.context = context;
    }

    /// <summary>Calls the delegate with the context and <paramref name="arg"/>.</summary>
    public void Invoke(TArg arg) {
        if (invoker is null || @delegate is null)
            throw AnyClosure.NoDelegate(nameof(AnyClosureAction<TArg>));
        invoker.Invoke(@delegate, context, arg);
    }

    public bool Equals(AnyClosureAction<TArg> other) =>
        invoker == other.invoker && Equals(@delegate, other.@delegate)
        && (invoker is null || invoker.ContextEquals(context, other.context));

    public override bool Equals(object? obj) => obj is AnyClosureAction<TArg> other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(@delegate, invoker?.GetContextHashCode(context) ?? 0);
    public static bool operator ==(AnyClosureAction<TArg> left, AnyClosureAction<TArg> right) => left.Equals(right);
    public static bool operator !=(AnyClosureAction<TArg> left, AnyClosureAction<TArg> right) => !left.Equals(right);

    internal abstract class Invoker : AnyInvoker {
        public abstract void Invoke(Delegate action, in AnyContext context, TArg arg);
    }

    internal sealed class Invoker<TContext> : Invoker {
        public static readonly Invoker<TContext> Instance = new();
        public override void Invoke(Delegate action, in AnyContext context, TArg arg) => ((Action<TContext, TArg>)action).Invoke(context.Get<TContext>(), arg);
        public override bool ContextEquals(in AnyContext left, in AnyContext right) => left.ContextEquals<TContext>(right);
        public override int GetContextHashCode(in AnyContext context) => context.GetContextHashCode<TContext>();
    }
}

/// <summary>
/// A closure with no argument that returns a value, whose context type is hidden.
/// Create one with <see cref="AnyClosure.Func{TContext, TResult}(TContext, Func{TContext, TResult})"/>.
/// </summary>
/// <typeparam name="TResult">The type of the return value.</typeparam>
/// <remarks>
/// Two closures are equal when their delegates are equal and their contexts have the
/// same type and are equal by value. Invoking a default value, or one created with a null
/// delegate, throws <see cref="InvalidOperationException"/>. A stored closure keeps its context alive.
/// A field that one thread writes while another invokes it needs a lock; see <see cref="AnyClosure"/>.
/// </remarks>
public readonly struct AnyClosureFunc<TResult> : IEquatable<AnyClosureFunc<TResult>> {
    readonly Invoker? invoker;
    readonly Delegate? @delegate;
    readonly AnyContext context;

    internal AnyClosureFunc(Invoker invoker, Delegate @delegate, AnyContext context) {
        this.invoker = invoker;
        this.@delegate = @delegate;
        this.context = context;
    }

    /// <summary>Calls the delegate with the context and returns its result.</summary>
    public TResult Invoke() {
        if (invoker is null || @delegate is null)
            throw AnyClosure.NoDelegate(nameof(AnyClosureFunc<TResult>));
        return invoker.Invoke(@delegate, context);
    }

    public bool Equals(AnyClosureFunc<TResult> other) =>
        invoker == other.invoker && Equals(@delegate, other.@delegate)
        && (invoker is null || invoker.ContextEquals(context, other.context));

    public override bool Equals(object? obj) => obj is AnyClosureFunc<TResult> other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(@delegate, invoker?.GetContextHashCode(context) ?? 0);
    public static bool operator ==(AnyClosureFunc<TResult> left, AnyClosureFunc<TResult> right) => left.Equals(right);
    public static bool operator !=(AnyClosureFunc<TResult> left, AnyClosureFunc<TResult> right) => !left.Equals(right);

    internal abstract class Invoker : AnyInvoker {
        public abstract TResult Invoke(Delegate func, in AnyContext context);
    }

    internal sealed class Invoker<TContext> : Invoker {
        public static readonly Invoker<TContext> Instance = new();
        public override TResult Invoke(Delegate func, in AnyContext context) => ((Func<TContext, TResult>)func).Invoke(context.Get<TContext>());
        public override bool ContextEquals(in AnyContext left, in AnyContext right) => left.ContextEquals<TContext>(right);
        public override int GetContextHashCode(in AnyContext context) => context.GetContextHashCode<TContext>();
    }
}

/// <summary>
/// A closure that takes an argument and returns a value, whose context type is hidden.
/// Create one with <see cref="AnyClosure.Func{TContext, TArg, TResult}(TContext, Func{TContext, TArg, TResult})"/>.
/// </summary>
/// <typeparam name="TArg">The type of the argument.</typeparam>
/// <typeparam name="TResult">The type of the return value.</typeparam>
/// <remarks>
/// Two closures are equal when their delegates are equal and their contexts have the
/// same type and are equal by value. Invoking a default value, or one created with a null
/// delegate, throws <see cref="InvalidOperationException"/>. A stored closure keeps its context alive.
/// A field that one thread writes while another invokes it needs a lock; see <see cref="AnyClosure"/>.
/// </remarks>
public readonly struct AnyClosureFunc<TArg, TResult> : IEquatable<AnyClosureFunc<TArg, TResult>> {
    readonly Invoker? invoker;
    readonly Delegate? @delegate;
    readonly AnyContext context;

    internal AnyClosureFunc(Invoker invoker, Delegate @delegate, AnyContext context) {
        this.invoker = invoker;
        this.@delegate = @delegate;
        this.context = context;
    }

    /// <summary>Calls the delegate with the context and <paramref name="arg"/>, and returns its result.</summary>
    public TResult Invoke(TArg arg) {
        if (invoker is null || @delegate is null)
            throw AnyClosure.NoDelegate(nameof(AnyClosureFunc<TArg, TResult>));
        return invoker.Invoke(@delegate, context, arg);
    }

    public bool Equals(AnyClosureFunc<TArg, TResult> other) =>
        invoker == other.invoker && Equals(@delegate, other.@delegate)
        && (invoker is null || invoker.ContextEquals(context, other.context));

    public override bool Equals(object? obj) => obj is AnyClosureFunc<TArg, TResult> other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(@delegate, invoker?.GetContextHashCode(context) ?? 0);
    public static bool operator ==(AnyClosureFunc<TArg, TResult> left, AnyClosureFunc<TArg, TResult> right) => left.Equals(right);
    public static bool operator !=(AnyClosureFunc<TArg, TResult> left, AnyClosureFunc<TArg, TResult> right) => !left.Equals(right);

    internal abstract class Invoker : AnyInvoker {
        public abstract TResult Invoke(Delegate func, in AnyContext context, TArg arg);
    }

    internal sealed class Invoker<TContext> : Invoker {
        public static readonly Invoker<TContext> Instance = new();
        public override TResult Invoke(Delegate func, in AnyContext context, TArg arg) => ((Func<TContext, TArg, TResult>)func).Invoke(context.Get<TContext>(), arg);
        public override bool ContextEquals(in AnyContext left, in AnyContext right) => left.ContextEquals<TContext>(right);
        public override int GetContextHashCode(in AnyContext context) => context.GetContextHashCode<TContext>();
    }
}