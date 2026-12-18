using System.Runtime.CompilerServices;

static class Program
{
    public struct Pair
    {
        public ushort Low;
        public ushort High;
    }

    public static readonly uint Folded = Bits(1.5f);

    static uint Bits(float value) => Unsafe.BitCast<float, uint>(value);

    static TTo Convert<TFrom, TTo>(TFrom value) => Unsafe.BitCast<TFrom, TTo>(value);

    static int Main()
    {
        if (Folded != 0x3FC00000u || Bits(1.5f) != Folded) return 1;
        Pair pair = Convert<uint, Pair>(0x00020001u);
        if (pair.Low != 1 || pair.High != 2) return 2;
        if (Convert<Pair, uint>(pair) != 0x00020001u) return 3;
        Unsafe.SkipInit(out int later);
        later = 5;
        return later == 5 ? 0 : 4;
    }
}
