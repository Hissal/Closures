using System.Runtime.CompilerServices;

namespace Closures;

/// <summary>Reinterprets values without boxing them.</summary>
internal static class Reinterpret {
    /// <summary>
    /// Returns <paramref name="value"/> as <typeparamref name="TTo"/>.
    /// Callers must check that <typeparamref name="TFrom"/> and
    /// <typeparamref name="TTo"/> are the same type first.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static TTo As<TFrom, TTo>(TFrom value) {
#if NET
        return Unsafe.As<TFrom, TTo>(ref value);
#else
        // netstandard has no Unsafe class. Reading the value back through a
        // pointer is plain IL (ldarga, ldobj) that Mono and IL2CPP both run,
        // unlike TypedReference, which IL2CPP does not support. The value is
        // a by-value parameter, so it sits on the stack and needs no pinning.
#pragma warning disable CS8500 // Pointer to a managed type: TFrom and TTo are the same type here.
        unsafe {
            return *(TTo*)&value;
        }
#pragma warning restore CS8500
#endif
    }
}