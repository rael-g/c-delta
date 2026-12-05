static class Program
{
    static ulong Widen<TFrom>(TFrom value) => System.Runtime.CompilerServices.Unsafe.BitCast<TFrom, ulong>(value);

    public static uint Seed;

    static int Main() => (int)Widen(Seed);
}
