using System.Numerics;

namespace System;

/// <summary>A 128-bit unsigned integer.</summary>
public struct UInt128 : IBinaryInteger<UInt128>
{
    private ulong _lower;
    private ulong _upper;

    /// <summary>Makes a value from its upper and lower 64 bits.</summary>
    public UInt128(ulong upper, ulong lower) => throw null;

    /// <summary>The largest value.</summary>
    public static UInt128 MaxValue => throw null;

    /// <summary>The smallest value.</summary>
    public static UInt128 MinValue => throw null;

    /// <summary>The value one.</summary>
    public static UInt128 One => throw null;

    /// <summary>The value zero.</summary>
    public static UInt128 Zero => throw null;

    /// <summary>Returns the sum of the operands.</summary>
    public static UInt128 operator +(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns the sum of the operands, panicking on overflow.</summary>
    public static UInt128 operator checked +(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns the difference of the operands.</summary>
    public static UInt128 operator -(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns the difference of the operands, panicking on overflow.</summary>
    public static UInt128 operator checked -(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns the product of the operands.</summary>
    public static UInt128 operator *(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns the product of the operands, panicking on overflow.</summary>
    public static UInt128 operator checked *(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns the quotient of the operands.</summary>
    public static UInt128 operator /(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns the quotient of the operands, panicking on overflow.</summary>
    public static UInt128 operator checked /(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns the remainder of the operands.</summary>
    public static UInt128 operator %(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns the negation of the value.</summary>
    public static UInt128 operator -(UInt128 value) => throw null;

    /// <summary>Returns the negation of the value, panicking on overflow.</summary>
    public static UInt128 operator checked -(UInt128 value) => throw null;

    /// <summary>Returns the value unchanged.</summary>
    public static UInt128 operator +(UInt128 value) => throw null;

    /// <summary>Returns the bitwise complement of the value.</summary>
    public static UInt128 operator ~(UInt128 value) => throw null;

    /// <summary>Returns the value plus one.</summary>
    public static UInt128 operator ++(UInt128 value) => throw null;

    /// <summary>Returns the value plus one, panicking on overflow.</summary>
    public static UInt128 operator checked ++(UInt128 value) => throw null;

    /// <summary>Returns the value minus one.</summary>
    public static UInt128 operator --(UInt128 value) => throw null;

    /// <summary>Returns the value minus one, panicking on overflow.</summary>
    public static UInt128 operator checked --(UInt128 value) => throw null;

    /// <summary>Returns the bitwise AND of the operands.</summary>
    public static UInt128 operator &(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns the bitwise OR of the operands.</summary>
    public static UInt128 operator |(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns the bitwise XOR of the operands.</summary>
    public static UInt128 operator ^(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns <c>value</c> shifted left by <c>shiftAmount</c> bits.</summary>
    public static UInt128 operator <<(UInt128 value, int shiftAmount) => throw null;

    /// <summary>Returns <c>value</c> shifted right by <c>shiftAmount</c> bits, filling with zeros.</summary>
    public static UInt128 operator >>(UInt128 value, int shiftAmount) => throw null;

    /// <summary>Returns <c>value</c> shifted right by <c>shiftAmount</c> bits, filling with zeros.</summary>
    public static UInt128 operator >>>(UInt128 value, int shiftAmount) => throw null;

    /// <summary>Returns whether <c>left</c> equals <c>right</c>.</summary>
    public static bool operator ==(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns whether <c>left</c> differs from <c>right</c>.</summary>
    public static bool operator !=(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns whether <c>left</c> is less than <c>right</c>.</summary>
    public static bool operator <(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns whether <c>left</c> is greater than <c>right</c>.</summary>
    public static bool operator >(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns whether <c>left</c> is less than or equal to <c>right</c>.</summary>
    public static bool operator <=(UInt128 left, UInt128 right) => throw null;

    /// <summary>Returns whether <c>left</c> is greater than or equal to <c>right</c>.</summary>
    public static bool operator >=(UInt128 left, UInt128 right) => throw null;

    /// <summary>Converts a <c>byte</c> to the 128-bit integer.</summary>
    public static implicit operator UInt128(byte value) => throw null;

    /// <summary>Converts a <c>ushort</c> to the 128-bit integer.</summary>
    public static implicit operator UInt128(ushort value) => throw null;

    /// <summary>Converts a <c>char</c> to the 128-bit integer.</summary>
    public static implicit operator UInt128(char value) => throw null;

    /// <summary>Converts a <c>uint</c> to the 128-bit integer.</summary>
    public static implicit operator UInt128(uint value) => throw null;

    /// <summary>Converts a <c>ulong</c> to the 128-bit integer.</summary>
    public static implicit operator UInt128(ulong value) => throw null;

    /// <summary>Converts a <c>nuint</c> to the 128-bit integer.</summary>
    public static implicit operator UInt128(nuint value) => throw null;

    /// <summary>Converts a <c>sbyte</c> to the 128-bit integer, without an overflow check.</summary>
    public static explicit operator UInt128(sbyte value) => throw null;

    /// <summary>Converts a <c>sbyte</c> to the 128-bit integer, panicking when it does not fit.</summary>
    public static explicit operator checked UInt128(sbyte value) => throw null;

    /// <summary>Converts a <c>short</c> to the 128-bit integer, without an overflow check.</summary>
    public static explicit operator UInt128(short value) => throw null;

    /// <summary>Converts a <c>short</c> to the 128-bit integer, panicking when it does not fit.</summary>
    public static explicit operator checked UInt128(short value) => throw null;

    /// <summary>Converts a <c>int</c> to the 128-bit integer, without an overflow check.</summary>
    public static explicit operator UInt128(int value) => throw null;

    /// <summary>Converts a <c>int</c> to the 128-bit integer, panicking when it does not fit.</summary>
    public static explicit operator checked UInt128(int value) => throw null;

    /// <summary>Converts a <c>long</c> to the 128-bit integer, without an overflow check.</summary>
    public static explicit operator UInt128(long value) => throw null;

    /// <summary>Converts a <c>long</c> to the 128-bit integer, panicking when it does not fit.</summary>
    public static explicit operator checked UInt128(long value) => throw null;

    /// <summary>Converts a <c>nint</c> to the 128-bit integer, without an overflow check.</summary>
    public static explicit operator UInt128(nint value) => throw null;

    /// <summary>Converts a <c>nint</c> to the 128-bit integer, panicking when it does not fit.</summary>
    public static explicit operator checked UInt128(nint value) => throw null;

    /// <summary>Converts a <c>float</c> to the 128-bit integer, without an overflow check.</summary>
    public static explicit operator UInt128(float value) => throw null;

    /// <summary>Converts a <c>float</c> to the 128-bit integer, panicking when it does not fit.</summary>
    public static explicit operator checked UInt128(float value) => throw null;

    /// <summary>Converts a <c>double</c> to the 128-bit integer, without an overflow check.</summary>
    public static explicit operator UInt128(double value) => throw null;

    /// <summary>Converts a <c>double</c> to the 128-bit integer, panicking when it does not fit.</summary>
    public static explicit operator checked UInt128(double value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>sbyte</c>, without an overflow check.</summary>
    public static explicit operator sbyte(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>sbyte</c>, panicking when it does not fit.</summary>
    public static explicit operator checked sbyte(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>short</c>, without an overflow check.</summary>
    public static explicit operator short(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>short</c>, panicking when it does not fit.</summary>
    public static explicit operator checked short(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>int</c>, without an overflow check.</summary>
    public static explicit operator int(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>int</c>, panicking when it does not fit.</summary>
    public static explicit operator checked int(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>long</c>, without an overflow check.</summary>
    public static explicit operator long(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>long</c>, panicking when it does not fit.</summary>
    public static explicit operator checked long(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>nint</c>, without an overflow check.</summary>
    public static explicit operator nint(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>nint</c>, panicking when it does not fit.</summary>
    public static explicit operator checked nint(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>byte</c>, without an overflow check.</summary>
    public static explicit operator byte(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>byte</c>, panicking when it does not fit.</summary>
    public static explicit operator checked byte(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>ushort</c>, without an overflow check.</summary>
    public static explicit operator ushort(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>ushort</c>, panicking when it does not fit.</summary>
    public static explicit operator checked ushort(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>char</c>, without an overflow check.</summary>
    public static explicit operator char(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>char</c>, panicking when it does not fit.</summary>
    public static explicit operator checked char(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>uint</c>, without an overflow check.</summary>
    public static explicit operator uint(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>uint</c>, panicking when it does not fit.</summary>
    public static explicit operator checked uint(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>ulong</c>, without an overflow check.</summary>
    public static explicit operator ulong(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>ulong</c>, panicking when it does not fit.</summary>
    public static explicit operator checked ulong(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>nuint</c>, without an overflow check.</summary>
    public static explicit operator nuint(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>nuint</c>, panicking when it does not fit.</summary>
    public static explicit operator checked nuint(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>float</c>, without an overflow check.</summary>
    public static explicit operator float(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>double</c>, without an overflow check.</summary>
    public static explicit operator double(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>Int128</c>, without an overflow check.</summary>
    public static explicit operator Int128(UInt128 value) => throw null;

    /// <summary>Converts the 128-bit integer to <c>Int128</c>, panicking when it does not fit.</summary>
    public static explicit operator checked Int128(UInt128 value) => throw null;

    static UInt128 IAdditiveIdentity<UInt128, UInt128>.AdditiveIdentity => throw null;

    static UInt128 IMultiplicativeIdentity<UInt128, UInt128>.MultiplicativeIdentity => throw null;

    static UInt128 INumberBase<UInt128>.One => throw null;

    static UInt128 INumberBase<UInt128>.Zero => throw null;
}
