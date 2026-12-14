#if NETSTANDARD2_0
namespace Closures;

/// <summary>
/// Stand-in for <c>System.HashCode</c>, which netstandard2.0 lacks.
/// Mixes with the xxHash32 constants <c>System.HashCode</c> uses, without
/// its per-process random seed.
/// </summary>
/// <remarks>
/// All arithmetic wraps on purpose, so it is explicitly unchecked and
/// stays correct when a build enables overflow checking.
/// </remarks>
internal static class HashCode {
    const uint Prime1 = 2654435761U;
    const uint Prime2 = 2246822519U;
    const uint Prime3 = 3266489917U;
    const uint Prime4 = 668265263U;
    const uint Prime5 = 374761393U;

    public static int Combine<T1, T2>(T1 value1, T2 value2) {
        uint hash = unchecked(Prime5 + 8);
        hash = Queue(hash, Hash(value1));
        hash = Queue(hash, Hash(value2));
        return unchecked((int)Finish(hash));
    }

    public static int Combine<T1, T2, T3>(T1 value1, T2 value2, T3 value3) {
        uint hash = unchecked(Prime5 + 12);
        hash = Queue(hash, Hash(value1));
        hash = Queue(hash, Hash(value2));
        hash = Queue(hash, Hash(value3));
        return unchecked((int)Finish(hash));
    }

    static uint Hash<T>(T value) => unchecked((uint)(value?.GetHashCode() ?? 0));

    static uint Queue(uint hash, uint input) => unchecked(RotateLeft(hash + input * Prime3, 17) * Prime4);

    static uint Finish(uint hash) {
        unchecked {
            hash ^= hash >> 15;
            hash *= Prime2;
            hash ^= hash >> 13;
            hash *= Prime3;
            hash ^= hash >> 16;
            return hash;
        }
    }

    static uint RotateLeft(uint value, int offset) => (value << offset) | (value >> (32 - offset));
}
#endif