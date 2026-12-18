using System.Runtime.CompilerServices;
using CDelta;

struct Inner
{
    public short Left;
    public short Right;
}

struct Outer
{
    public int Id;
    public Inner Pair;
    public long Total;
}

static class Program
{
    public static readonly long Folded = SumOf();

    static long SumOf()
    {
        var record = Sample();
        return Sum(TypeInfo.Of<Outer>(), ref Unsafe.As<Outer, byte>(ref record));
    }

    static Outer Sample() => new Outer { Id = 1, Pair = new Inner { Left = 2, Right = 3 }, Total = 4 };

    static long Sum([Comptime] TypeInfo type, ref byte value)
    {
        if (type.Kind == TypeKind.Int)
        {
            if (type.Size == 2) return Unsafe.As<byte, short>(ref value);
            if (type.Size == 4) return Unsafe.As<byte, int>(ref value);
            return Unsafe.As<byte, long>(ref value);
        }
        long total = 0;
        foreach (var field in type.Fields)
            total += Sum(field.Type, ref Unsafe.Add(ref value, field.Offset));
        return total;
    }

    static void Double(ref int value) => Unsafe.Add(ref value, 1) = Unsafe.AsRef(in value) * 2;

    static unsafe int Main()
    {
        var record = Sample();
        if (Sum(TypeInfo.Of<Outer>(), ref Unsafe.As<Outer, byte>(ref record)) != 10) return 1;
        if (Folded != 10) return 2;
        int* pair = stackalloc int[2];
        pair[0] = 21;
        Double(ref pair[0]);
        if (pair[1] != 42) return 3;
        return Unsafe.SizeOf<Outer>() == 16 ? 42 : 4;
    }
}
