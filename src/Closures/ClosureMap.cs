using System.Runtime.CompilerServices;

namespace Closures;

/// <summary>
/// Gives each key object one permanent delegate that invokes the callback with the context
/// and that key. Asking again for the same key returns the same delegate without allocating,
/// so an event handler can be removed again.
/// </summary>
/// <remarks>
/// <para>
/// Create the map once, for example in a field, and reuse it: another map gives other
/// delegates. Only creating the map and the first lookup of a key allocate, so a map pays off
/// when the same keys come back.
/// </para>
/// <para>
/// A delegate belongs to one context and one key for ever. It may be stored and called any
/// number of times, at any time and from any thread.
/// </para>
/// <para>
/// The map does not keep its keys alive, so there is nothing to release. A delegate does keep
/// its key and the context alive while something else, such as an event, holds it.
/// </para>
/// </remarks>
/// <typeparam name="TContext">The type of the context, shared by all delegates of the map.</typeparam>
/// <typeparam name="TKey">The type of the keys. Keys are compared by reference.</typeparam>
public sealed class ClosureActionMap<TContext, TKey> where TKey : class {
    readonly TContext context;
    readonly Action<TContext, TKey> callback;
    readonly ConditionalWeakTable<TKey, Action> delegates = new();
    readonly ConditionalWeakTable<TKey, Action>.CreateValueCallback create;

    /// <summary>Creates a map whose delegates invoke <paramref name="callback"/>.</summary>
    /// <param name="context">The context every call receives.</param>
    /// <param name="callback">Receives the context and the key the delegate belongs to.</param>
    /// <exception cref="ArgumentNullException"><paramref name="callback"/> is null.</exception>
    public ClosureActionMap(TContext context, Action<TContext, TKey> callback) {
        this.context = context;
        this.callback = callback ?? throw new ArgumentNullException(nameof(callback));
        create = key => () => this.callback(this.context, key);
    }

    /// <summary>
    /// The delegate for <paramref name="key"/>. Always the same object for the same key, also
    /// when several threads ask for it at once.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is null.</exception>
    public Action this[TKey key] => delegates.GetValue(key, create);
}

/// <inheritdoc cref="ClosureActionMap{TContext, TKey}"/>
/// <typeparam name="TContext">The type of the context, shared by all delegates of the map.</typeparam>
/// <typeparam name="TKey">The type of the keys. Keys are compared by reference.</typeparam>
/// <typeparam name="TArg">The type of argument the delegates take.</typeparam>
public sealed class ClosureActionMap<TContext, TKey, TArg> where TKey : class {
    readonly TContext context;
    readonly Action<TContext, TKey, TArg> callback;
    readonly ConditionalWeakTable<TKey, Action<TArg>> delegates = new();
    readonly ConditionalWeakTable<TKey, Action<TArg>>.CreateValueCallback create;

    /// <summary>Creates a map whose delegates invoke <paramref name="callback"/>.</summary>
    /// <param name="context">The context every call receives.</param>
    /// <param name="callback">Receives the context and the key the delegate belongs to, followed by the argument.</param>
    /// <exception cref="ArgumentNullException"><paramref name="callback"/> is null.</exception>
    public ClosureActionMap(TContext context, Action<TContext, TKey, TArg> callback) {
        this.context = context;
        this.callback = callback ?? throw new ArgumentNullException(nameof(callback));
        create = key => arg => this.callback(this.context, key, arg);
    }

    /// <summary>
    /// The delegate for <paramref name="key"/>. Always the same object for the same key, also
    /// when several threads ask for it at once.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is null.</exception>
    public Action<TArg> this[TKey key] => delegates.GetValue(key, create);
}

/// <inheritdoc cref="ClosureActionMap{TContext, TKey}"/>
/// <typeparam name="TContext">The type of the context, shared by all delegates of the map.</typeparam>
/// <typeparam name="TKey">The type of the keys. Keys are compared by reference.</typeparam>
/// <typeparam name="TResult">The type of result the delegates return.</typeparam>
public sealed class ClosureFuncMap<TContext, TKey, TResult> where TKey : class {
    readonly TContext context;
    readonly Func<TContext, TKey, TResult> callback;
    readonly ConditionalWeakTable<TKey, Func<TResult>> delegates = new();
    readonly ConditionalWeakTable<TKey, Func<TResult>>.CreateValueCallback create;

    /// <summary>Creates a map whose delegates invoke <paramref name="callback"/>.</summary>
    /// <param name="context">The context every call receives.</param>
    /// <param name="callback">Receives the context and the key the delegate belongs to.</param>
    /// <exception cref="ArgumentNullException"><paramref name="callback"/> is null.</exception>
    public ClosureFuncMap(TContext context, Func<TContext, TKey, TResult> callback) {
        this.context = context;
        this.callback = callback ?? throw new ArgumentNullException(nameof(callback));
        create = key => () => this.callback(this.context, key);
    }

    /// <summary>
    /// The delegate for <paramref name="key"/>. Always the same object for the same key, also
    /// when several threads ask for it at once.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is null.</exception>
    public Func<TResult> this[TKey key] => delegates.GetValue(key, create);
}

/// <inheritdoc cref="ClosureActionMap{TContext, TKey}"/>
/// <typeparam name="TContext">The type of the context, shared by all delegates of the map.</typeparam>
/// <typeparam name="TKey">The type of the keys. Keys are compared by reference.</typeparam>
/// <typeparam name="TArg">The type of argument the delegates take.</typeparam>
/// <typeparam name="TResult">The type of result the delegates return.</typeparam>
public sealed class ClosureFuncMap<TContext, TKey, TArg, TResult> where TKey : class {
    readonly TContext context;
    readonly Func<TContext, TKey, TArg, TResult> callback;
    readonly ConditionalWeakTable<TKey, Func<TArg, TResult>> delegates = new();
    readonly ConditionalWeakTable<TKey, Func<TArg, TResult>>.CreateValueCallback create;

    /// <summary>Creates a map whose delegates invoke <paramref name="callback"/>.</summary>
    /// <param name="context">The context every call receives.</param>
    /// <param name="callback">Receives the context and the key the delegate belongs to, followed by the argument.</param>
    /// <exception cref="ArgumentNullException"><paramref name="callback"/> is null.</exception>
    public ClosureFuncMap(TContext context, Func<TContext, TKey, TArg, TResult> callback) {
        this.context = context;
        this.callback = callback ?? throw new ArgumentNullException(nameof(callback));
        create = key => arg => this.callback(this.context, key, arg);
    }

    /// <summary>
    /// The delegate for <paramref name="key"/>. Always the same object for the same key, also
    /// when several threads ask for it at once.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is null.</exception>
    public Func<TArg, TResult> this[TKey key] => delegates.GetValue(key, create);
}