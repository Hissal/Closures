using System.Runtime.InteropServices;

namespace Closures.Anonymous;

internal enum ValueType {
    Reference,

    Char,
    Bool,

    Byte,
    SByte,
    Short,
    UShort,
    Int,
    UInt,
    Long,
    ULong,

    Float,
    Double,
    Decimal,
}

internal static class ValueTypeExtensions {
    public static bool IsOrReference<T>(this ValueType valueType) {
        return valueType switch {
            ValueType.Char => typeof(T) == typeof(char),
            ValueType.Bool => typeof(T) == typeof(bool),

            ValueType.Byte => typeof(T) == typeof(byte),
            ValueType.SByte => typeof(T) == typeof(sbyte),
            ValueType.Short => typeof(T) == typeof(short),
            ValueType.UShort => typeof(T) == typeof(ushort),
            ValueType.Int => typeof(T) == typeof(int),
            ValueType.UInt => typeof(T) == typeof(uint),
            ValueType.Long => typeof(T) == typeof(long),
            ValueType.ULong => typeof(T) == typeof(ulong),

            ValueType.Float => typeof(T) == typeof(float),
            ValueType.Double => typeof(T) == typeof(double),
            ValueType.Decimal => typeof(T) == typeof(decimal),

            ValueType.Reference => true,
            _ => false
        };
    }
}

/// <summary>
/// A struct that can hold any value or reference type.
/// </summary>
[StructLayout(LayoutKind.Explicit)]
[Obsolete("No replacement: the AnyClosure types store their context themselves. Will be removed in 2.0.")]
public struct AnonymousValue : IEquatable<AnonymousValue> {
    [FieldOffset(0)] ValueType ValueType;

    [FieldOffset(8)] object? unknownValue;

    [FieldOffset(16)] char charValue;
    [FieldOffset(16)] bool boolValue;

    [FieldOffset(16)] byte byteValue;
    [FieldOffset(16)] sbyte sbyteValue;
    [FieldOffset(16)] short shortValue;
    [FieldOffset(16)] ushort ushortValue;
    [FieldOffset(16)] int intValue;
    [FieldOffset(16)] uint uintValue;
    [FieldOffset(16)] long longValue;
    [FieldOffset(16)] ulong ulongValue;

    [FieldOffset(16)] float floatValue;
    [FieldOffset(16)] double doubleValue;
    [FieldOffset(16)] decimal decimalValue;
    
    /// <summary>
    /// Creates an AnonymousValue from a value of any type.
    /// The type must be a value type or a reference type that is not null.
    /// </summary>
    /// <param name="value">The value to create from</param>
    /// <typeparam name="T">Type of the value</typeparam>
    /// <returns></returns>
    public static AnonymousValue From<T>(T value) where T : notnull {
        return typeof(T) switch {
            { } t when t == typeof(char) => Char(Reinterpret.As<T, char>(value)),
            { } t when t == typeof(bool) => Bool(Reinterpret.As<T, bool>(value)),

            { } t when t == typeof(byte) => Byte(Reinterpret.As<T, byte>(value)),
            { } t when t == typeof(sbyte) => SByte(Reinterpret.As<T, sbyte>(value)),
            { } t when t == typeof(short) => Short(Reinterpret.As<T, short>(value)),
            { } t when t == typeof(ushort) => UShort(Reinterpret.As<T, ushort>(value)),
            { } t when t == typeof(int) => Int(Reinterpret.As<T, int>(value)),
            { } t when t == typeof(uint) => UInt(Reinterpret.As<T, uint>(value)),
            { } t when t == typeof(long) => Long(Reinterpret.As<T, long>(value)),
            { } t when t == typeof(ulong) => ULong(Reinterpret.As<T, ulong>(value)),

            { } t when t == typeof(float) => Float(Reinterpret.As<T, float>(value)),
            { } t when t == typeof(double) => Double(Reinterpret.As<T, double>(value)),
            { } t when t == typeof(decimal) => Decimal(Reinterpret.As<T, decimal>(value)),

            _ => Unknown(value)
        };
    }
    
    /// <summary>
    /// Checks if the current AnonymousValue is of a specific type.
    /// </summary>
    /// <typeparam name="T">The type to check against</typeparam>
    public bool Is<T>() => typeof(T) == GetUnderlyingType();
    
    /// <summary>
    /// Returns the value as the specified type <typeparamref name="T"/> if possible.
    /// </summary>
    /// <typeparam name="T">The type to cast to</typeparam>
    /// <returns>The value as type <typeparamref name="T"/></returns>
    /// <exception cref="InvalidCastException">Thrown if the stored value does not match type <typeparamref name="T"/></exception>
    /// <exception cref="NullReferenceException">Thrown if the value is null</exception>
    public T As<T>() {
        if (ValueType.IsOrReference<T>()) {
            return ValueType switch {
                ValueType.Char => Reinterpret.As<char, T>(charValue),
                ValueType.Bool => Reinterpret.As<bool, T>(boolValue),

                ValueType.Byte => Reinterpret.As<byte, T>(byteValue),
                ValueType.SByte => Reinterpret.As<sbyte, T>(sbyteValue),
                ValueType.Short => Reinterpret.As<short, T>(shortValue),
                ValueType.UShort => Reinterpret.As<ushort, T>(ushortValue),
                ValueType.Int => Reinterpret.As<int, T>(intValue),
                ValueType.UInt => Reinterpret.As<uint, T>(uintValue),
                ValueType.Long => Reinterpret.As<long, T>(longValue),

                ValueType.ULong => Reinterpret.As<ulong, T>(ulongValue),

                ValueType.Float => Reinterpret.As<float, T>(floatValue),
                ValueType.Double => Reinterpret.As<double, T>(doubleValue),
                ValueType.Decimal => Reinterpret.As<decimal, T>(decimalValue),

                ValueType.Reference => unknownValue switch {
                    T t => t,
                    null => throw new NullReferenceException("AnonymousValue is null."),
                    _ => InvalidCast()
                },
                _ => InvalidCast()
            };
        }

        return InvalidCast();

        T InvalidCast() => throw new InvalidCastException($"Cannot cast AnonymousValue to {typeof(T).Name}.");
    }

    /// <summary>
    /// Throws what <see cref="As{T}"/> would throw for <paramref name="type"/>, without reading the value.
    /// Passing <see cref="AnonymousValue"/> itself always succeeds, as the invokers pass it through unread.
    /// </summary>
    /// <exception cref="InvalidCastException">The stored value is not of type <paramref name="type"/>.</exception>
    /// <exception cref="NullReferenceException">The stored value is a null reference.</exception>
    internal void EnsureReadableAs(Type type) {
        if (!IsReadableAs(type))
            throw new InvalidCastException($"Cannot cast AnonymousValue to {type.Name}.");
    }

    /// <summary>
    /// Determines whether <see cref="As{T}"/> can read the value as the specified type.
    /// </summary>
    /// <param name="type">The type to read the value as.</param>
    /// <returns>True if the value can be read as <paramref name="type"/>; otherwise, false.</returns>
    /// <exception cref="NullReferenceException">The value is a null reference and <paramref name="type"/> is not <see cref="AnonymousValue"/>.</exception>
    internal bool IsReadableAs(Type type) {
        if (type == typeof(AnonymousValue))
            return true;

        if (ValueType == ValueType.Reference) {
            if (unknownValue is null)
                throw new NullReferenceException("AnonymousValue is null.");
            return type.IsInstanceOfType(unknownValue);
        }

        return GetUnderlyingType() == type;
    }

    /// <summary>
    /// Sets the value of this <see cref="AnonymousValue"/> to the specified value.
    /// </summary>
    /// <param name="value">The value to set.</param>
    /// <typeparam name="T">The type of the value.</typeparam>
    public void SetValue<T>(T value) {
        switch (value) {
            case char c:
                charValue = c;
                ValueType = ValueType.Char;
                return;
            case bool b:
                boolValue = b;
                ValueType = ValueType.Bool;
                return;

            case byte b:
                byteValue = b;
                ValueType = ValueType.Byte;
                return;
            case sbyte sb:
                sbyteValue = sb;
                ValueType = ValueType.SByte;
                return;
            case short s:
                shortValue = s;
                ValueType = ValueType.Short;
                return;
            case ushort us:
                ushortValue = us;
                ValueType = ValueType.UShort;
                return;
            case int i:
                intValue = i;
                ValueType = ValueType.Int;
                return;
            case uint ui:
                uintValue = ui;
                ValueType = ValueType.UInt;
                return;
            case long l:
                longValue = l;
                ValueType = ValueType.Long;
                return;
            case ulong ul:
                ulongValue = ul;
                ValueType = ValueType.ULong;
                return;

            case float f:
                floatValue = f;
                ValueType = ValueType.Float;
                return;
            case double d:
                doubleValue = d;
                ValueType = ValueType.Double;
                return;
            case decimal dec:
                decimalValue = dec;
                ValueType = ValueType.Decimal;
                return;

            default:
                unknownValue = value ??
                               throw new ArgumentNullException(nameof(value),
                                   "Cannot set null value to AnonymousValue.");
                ValueType = ValueType.Reference;
                return;
        }
    }

    /// <summary>
    /// Gets the underlying type of the value stored in this <see cref="AnonymousValue"/>.
    /// </summary>
    /// <returns>The <see cref="Type"/> of the stored value, or null if unknown.</returns>
    public Type GetUnderlyingType() {
        return ValueType switch {
            ValueType.Char => typeof(char),
            ValueType.Bool => typeof(bool),

            ValueType.Byte => typeof(byte),
            ValueType.SByte => typeof(sbyte),
            ValueType.Short => typeof(short),
            ValueType.UShort => typeof(ushort),
            ValueType.Int => typeof(int),
            ValueType.UInt => typeof(uint),
            ValueType.Long => typeof(long),
            ValueType.ULong => typeof(ulong),

            ValueType.Float => typeof(float),
            ValueType.Double => typeof(double),
            ValueType.Decimal => typeof(decimal),

            ValueType.Reference => unknownValue switch {
                not null => unknownValue.GetType(),
                null => throw new NullReferenceException("AnonymousValue is null.")
            },
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    static AnonymousValue Unknown(object value) => new() { unknownValue = value, ValueType = ValueType.Reference };

    static AnonymousValue Char(char value) => new() { charValue = value, ValueType = ValueType.Char };
    static AnonymousValue Bool(bool value) => new() { boolValue = value, ValueType = ValueType.Bool };

    static AnonymousValue Byte(byte value) => new() { byteValue = value, ValueType = ValueType.Byte };
    static AnonymousValue SByte(sbyte value) => new() { sbyteValue = value, ValueType = ValueType.SByte };
    static AnonymousValue Short(short value) => new() { shortValue = value, ValueType = ValueType.Short };
    static AnonymousValue UShort(ushort value) => new() { ushortValue = value, ValueType = ValueType.UShort };
    static AnonymousValue Int(int value) => new() { intValue = value, ValueType = ValueType.Int };
    static AnonymousValue UInt(uint value) => new() { uintValue = value, ValueType = ValueType.UInt };
    static AnonymousValue Long(long value) => new() { longValue = value, ValueType = ValueType.Long };
    static AnonymousValue ULong(ulong value) => new() { ulongValue = value, ValueType = ValueType.ULong };

    static AnonymousValue Float(float value) => new() { floatValue = value, ValueType = ValueType.Float };
    static AnonymousValue Double(double value) => new() { doubleValue = value, ValueType = ValueType.Double };
    static AnonymousValue Decimal(decimal value) => new() { decimalValue = value, ValueType = ValueType.Decimal };

    public bool Equals(AnonymousValue other) {
        if (ValueType != other.ValueType)
            return false;

        return ValueType switch {
            ValueType.Char => charValue == other.charValue,
            ValueType.Bool => boolValue == other.boolValue,

            ValueType.Byte => byteValue == other.byteValue,
            ValueType.SByte => sbyteValue == other.sbyteValue,
            ValueType.Short => shortValue == other.shortValue,
            ValueType.UShort => ushortValue == other.ushortValue,
            ValueType.Int => intValue == other.intValue,
            ValueType.UInt => uintValue == other.uintValue,
            ValueType.Long => longValue == other.longValue,
            ValueType.ULong => ulongValue == other.ulongValue,

            ValueType.Float => floatValue.Equals(other.floatValue),
            ValueType.Double => doubleValue.Equals(other.doubleValue),
            ValueType.Decimal => decimalValue.Equals(other.decimalValue),

            _ => Equals(unknownValue, other.unknownValue)
        };
    }

    public override bool Equals(object? obj) {
        return obj is AnonymousValue value && Equals(value);
    }

    public override int GetHashCode() {
        return ValueType switch {
            ValueType.Char => HashCode.Combine(ValueType, charValue),
            ValueType.Bool => HashCode.Combine(ValueType, boolValue),
            ValueType.Byte => HashCode.Combine(ValueType, byteValue),
            ValueType.SByte => HashCode.Combine(ValueType, sbyteValue),
            ValueType.Short => HashCode.Combine(ValueType, shortValue),
            ValueType.UShort => HashCode.Combine(ValueType, ushortValue),
            ValueType.Int => HashCode.Combine(ValueType, intValue),
            ValueType.UInt => HashCode.Combine(ValueType, uintValue),
            ValueType.Long => HashCode.Combine(ValueType, longValue),
            ValueType.ULong => HashCode.Combine(ValueType, ulongValue),
            ValueType.Float => HashCode.Combine(ValueType, floatValue),
            ValueType.Double => HashCode.Combine(ValueType, doubleValue),
            ValueType.Decimal => HashCode.Combine(ValueType, decimalValue),
            ValueType.Reference => HashCode.Combine(ValueType, unknownValue?.GetHashCode() ?? 0),
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    public static bool operator ==(AnonymousValue left, AnonymousValue right) {
        return left.Equals(right);
    }

    public static bool operator !=(AnonymousValue left, AnonymousValue right) {
        return !(left == right);
    }
}