using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
#if NETSTANDARD2_0
using System.Reflection;
#endif

namespace Closures;

/// <summary>
/// A context of any type, in a slot of fixed size: one object reference and
/// 16 inline bytes. The slot has no type tag; only code that knows the
/// context type, an invoker chosen when the context was stored, reads it.
/// </summary>
/// <remarks>
/// A reference type goes in the reference. A value type of up to 16 bytes
/// without references goes in the inline bytes. Any other value type is
/// boxed into the reference, because the GC cannot see references kept in
/// the inline bytes.
/// </remarks>
internal readonly struct AnyContext {
    readonly object? reference;
    readonly InlineBytes bytes;

    AnyContext(object? reference, InlineBytes bytes) {
        this.reference = reference;
        this.bytes = bytes;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static AnyContext From<TContext>(TContext context) =>
        InlineContext<TContext>.Fits
            ? new AnyContext(null, InlineBytes.From(context))
            // Keeps a reference as it is and boxes a value type.
            : new AnyContext(context, default);

    /// <summary>
    /// Reads the context back. <typeparamref name="TContext"/> must be the
    /// type it was stored as.
    /// </summary>
    // Inlined, so shared generic code for a reference type needs no lookup here.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public TContext Get<TContext>() {
        if (InlineContext<TContext>.Fits)
            return bytes.Read<TContext>();
#if NET
        if (!typeof(TContext).IsValueType)
            return Unsafe.As<object?, TContext>(ref Unsafe.AsRef(in reference));
#endif
        // Unboxes a value type: a null box is a null Nullable<T>.
        return (TContext)reference!;
    }

    /// <summary>Compares two contexts stored as <typeparamref name="TContext"/>, by value.</summary>
    public bool ContextEquals<TContext>(in AnyContext other) =>
        EqualityComparer<TContext>.Default.Equals(Get<TContext>(), other.Get<TContext>());

    /// <summary>Hashes a context stored as <typeparamref name="TContext"/>, by value.</summary>
    public int GetContextHashCode<TContext>() =>
        Get<TContext>() is { } context ? EqualityComparer<TContext>.Default.GetHashCode(context) : 0;
}

/// <summary>
/// 16 bytes that hold a value of a type without references. Callers check
/// <see cref="InlineContext{T}.Fits"/> first.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly struct InlineBytes {
    public const int Size = 16;

    readonly long first;
    readonly long second;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InlineBytes From<T>(T value) {
        InlineBytes bytes = default;
#if NET
        Unsafe.WriteUnaligned(ref Unsafe.As<InlineBytes, byte>(ref bytes), value);
#else
        // netstandard has no Unsafe class: plain pointer IL, which Mono and
        // IL2CPP both run, as in Reinterpret. The local needs no pinning.
#pragma warning disable CS8500 // Pointer to a managed type: T has no references here.
        unsafe {
            *(T*)&bytes = value;
        }
#pragma warning restore CS8500
#endif
        return bytes;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public T Read<T>() {
#if NET
        return Unsafe.ReadUnaligned<T>(ref Unsafe.As<InlineBytes, byte>(ref Unsafe.AsRef(in this)));
#else
        // A copy on the stack, as this one may be in an object on the heap.
        var copy = this;
#pragma warning disable CS8500 // Pointer to a managed type: T has no references here.
        unsafe {
            return *(T*)&copy;
        }
#pragma warning restore CS8500
#endif
    }
}

/// <summary>Whether a value of <typeparamref name="T"/> can go in <see cref="InlineBytes"/>.</summary>
internal static class InlineContext<T> {
#if NET
    // A constant to the JIT, so a stored context takes one path and no check.
    public static bool Fits => Unsafe.SizeOf<T>() <= InlineBytes.Size && !RuntimeHelpers.IsReferenceOrContainsReferences<T>();
#else
    /// <summary>Worked out once per type.</summary>
    public static readonly bool Fits = SizeFits() && !IsReferenceOrContainsReferences();

    static bool SizeFits() {
#pragma warning disable CS8500 // sizeof a managed type: only its size is read.
        unsafe {
            return sizeof(T) <= InlineBytes.Size;
        }
#pragma warning restore CS8500
    }

#if NETSTANDARD2_1
    static bool IsReferenceOrContainsReferences() => RuntimeHelpers.IsReferenceOrContainsReferences<T>();
#else
    // netstandard2.0 has no RuntimeHelpers.IsReferenceOrContainsReferences:
    // walk the fields instead, and box whenever the walk is unsure.
    static bool IsReferenceOrContainsReferences() {
        try {
            return !HasNoReferences(typeof(T));
        }
        catch {
            return true;
        }
    }

    static bool HasNoReferences(Type type) {
        if (type.IsPrimitive || type.IsEnum || type.IsPointer)
            return true;
        if (!type.IsValueType)
            return false;

        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) {
            if (!HasNoReferences(field.FieldType))
                return false;
        }
        return true;
    }
#endif
#endif
}

/// <summary>
/// The code that knows a stored context's type. Each closure type adds its
/// own invoke method; one instance per context type is shared by every
/// closure of that type, so two closures share an invoker exactly when
/// their contexts have the same type.
/// </summary>
internal abstract class AnyInvoker {
    public abstract bool ContextEquals(in AnyContext left, in AnyContext right);
    public abstract int GetContextHashCode(in AnyContext context);
}