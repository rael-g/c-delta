using Std;

static class Program
{
    static bool Overflows<T, E>(Result<T, E> result) where E : struct, System.Enum => result.IsError;

    static int Main()
    {
        if (Checked.Add(2, 3).Value != 5 || !Overflows(Checked.Add(int.MaxValue, 1)) || !Overflows(Checked.Add(int.MinValue, -1))) return 1;
        if (Checked.Add((byte)200, (byte)55).Value != 255 || !Overflows(Checked.Add((byte)200, (byte)56))) return 2;
        if (Checked.Subtract(5, 7).Value != -2 || !Overflows(Checked.Subtract(int.MinValue, 1)) || !Overflows(Checked.Subtract(1u, 2u))) return 3;
        if (Checked.Multiply(-6, 7).Value != -42 || !Overflows(Checked.Multiply(65536, 65536))) return 4;
        if (!Overflows(Checked.Multiply(int.MinValue, -1)) || !Overflows(Checked.Multiply(-1, int.MinValue))) return 5;
        if (Checked.Multiply(uint.MaxValue, 1u).Value != uint.MaxValue || !Overflows(Checked.Multiply(uint.MaxValue, 2u))) return 6;
        if (Checked.Multiply((sbyte)-1, (sbyte)127).Value != -127 || !Overflows(Checked.Multiply((sbyte)-128, (sbyte)-1))) return 7;
        if (Checked.Negate(5L).Value != -5 || !Overflows(Checked.Negate(long.MinValue)) || !Overflows(Checked.Negate(1u))) return 8;
        if (Checked.Negate(0u).Value != 0) return 9;
        if (Checked.Convert<byte, int>(255).Value != 255 || !Overflows(Checked.Convert<byte, int>(256)) || !Overflows(Checked.Convert<uint, int>(-1))) return 10;
        if (Checked.Convert<long, ulong>(5ul).Value != 5 || !Overflows(Checked.Convert<long, ulong>(ulong.MaxValue)) || !Overflows(Checked.Convert<sbyte, uint>(200u))) return 11;
        if (Checked.Convert<sbyte, long>(-128L).Value != -128 || !Overflows(Checked.Convert<sbyte, long>(-129L)) || Checked.Convert<ulong, byte>((byte)9).Value != 9) return 12;
        if (!Overflows(Checked.Add(long.MaxValue, 1L)) || !Overflows(Checked.Add(ulong.MaxValue, 1ul)) || !Overflows(Checked.Multiply(long.MinValue, -1L))) return 13;
        return 0;
    }
}
