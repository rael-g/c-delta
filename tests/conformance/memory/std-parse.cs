using System;
using Std;

static class Program
{
    static bool Is<T>(Result<T, TextError> result, TextError expected) =>
        !result.TryGet(out _, out TextError error) && error == expected;

    static int Integers()
    {
        if (!int.Parse(" \t-2147483648\r\n").TryGet(out int low, out _) || low != int.MinValue) return 1;
        if (!int.Parse("+2147483647").TryGet(out int high, out _) || high != int.MaxValue) return 2;
        if (!Is(int.Parse("2147483648"), TextError.Overflow) || !Is(sbyte.Parse("-129"), TextError.Overflow)) return 3;
        if (!Is(int.Parse(""), TextError.InvalidFormat) || !Is(int.Parse(" "), TextError.InvalidFormat) || !Is(int.Parse("-"), TextError.InvalidFormat)) return 4;
        if (!Is(int.Parse("1,000"), TextError.InvalidFormat) || !Is(int.Parse("99999999999999999999x"), TextError.InvalidFormat)) return 5;
        if (!byte.Parse("-0").TryGet(out byte zero, out _) || zero != 0 || !Is(uint.Parse("-1"), TextError.Overflow)) return 6;
        if (!ulong.Parse("18446744073709551615").TryGet(out ulong widest, out _) || widest != ulong.MaxValue) return 7;
        if (!Is(ulong.Parse("18446744073709551616"), TextError.Overflow)) return 8;
        if (!long.Parse("-9223372036854775808").TryGet(out long smallest, out _) || smallest != long.MinValue) return 9;
        if (!nint.Parse("-5").TryGet(out nint native, out _) || native != -5) return 10;
        if (!Int128.Parse("-170141183460469231731687303715884105728").TryGet(out Int128 floor, out _) || floor != Int128.MinValue) return 11;
        if (!UInt128.Parse("340282366920938463463374607431768211455").TryGet(out UInt128 ceiling, out _) || ceiling != UInt128.MaxValue) return 12;
        if (!Is(UInt128.Parse("340282366920938463463374607431768211456"), TextError.Overflow)) return 13;
        return 0;
    }

    static bool Gives(string text, ulong bits)
    {
        if (!double.Parse(text).TryGet(out double value, out _)) return false;
        return Unsafe.As<double, ulong>(ref value) == bits;
    }

    static int Floats()
    {
        if (!Gives("1", 0x3FF0000000000000UL) || !Gives(" -2.5 ", 0xC004000000000000UL) || !Gives(".5", 0x3FE0000000000000UL)) return 20;
        if (!Gives("0.1", 0x3FB999999999999AUL) || !Gives("1,000.", 0x408F400000000000UL) || !Gives("-0", 0x8000000000000000UL)) return 21;
        if (!Gives("1.7976931348623157E+308", 0x7FEFFFFFFFFFFFFFUL) || !Gives("1e309", 0x7FF0000000000000UL) || !Gives("1e-400", 0)) return 22;
        if (!Gives("4.9406564584124654E-324", 1) || !Gives("2.2250738585072011e-308", 0x000FFFFFFFFFFFFFUL)) return 23;
        if (!Gives("9007199254740993", 0x4340000000000000UL) || !Gives("9007199254740993.0000000000000000000000001", 0x4340000000000001UL)) return 24;
        if (!Gives("iNFINITY", 0x7FF0000000000000UL) || !Gives("-Infinity", 0xFFF0000000000000UL) || !Gives("NaN", 0xFFF8000000000000UL)) return 25;
        if (!Is(double.Parse("1e"), TextError.InvalidFormat) || !Is(double.Parse(",1"), TextError.InvalidFormat) || !Is(double.Parse("."), TextError.InvalidFormat)) return 26;
        if (!Is(double.Parse("1.2.3"), TextError.InvalidFormat) || !Is(double.Parse("1.0,0"), TextError.InvalidFormat)) return 27;
        if (!float.Parse("3.4028235E+38").TryGet(out float large, out _) || Unsafe.As<float, uint>(ref large) != 0x7F7FFFFFu) return 28;
        if (!float.Parse("16777217").TryGet(out float tied, out _) || Unsafe.As<float, uint>(ref tied) != 0x4B800000u) return 29;
        return 0;
    }

    static int Booleans()
    {
        if (!bool.Parse(" TRUE ").TryGet(out bool yes, out _) || !yes) return 40;
        if (!bool.Parse("False").TryGet(out bool no, out _) || no) return 41;
        return Is(bool.Parse("1"), TextError.InvalidFormat) ? 0 : 42;
    }

    static int Main()
    {
        int integers = Integers();
        if (integers != 0) return integers;
        int floats = Floats();
        return floats != 0 ? floats : Booleans();
    }
}
