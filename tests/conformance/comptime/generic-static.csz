using System.Runtime.CompilerServices;

struct Cache<T>
    where T : unmanaged
{
    public static readonly int Size = Twice();
    public static int Count;

    static int Twice() => Unsafe.SizeOf<T>() * 2;
}

static class Program
{
    public static readonly int Folded = Cache<long>.Size + Cache<byte>.Size;

    static void Add<T>()
        where T : unmanaged
    {
        Cache<T>.Count++;
    }

    static int Main()
    {
        Add<int>();
        Add<int>();
        Add<short>();
        if (Folded != 18) return 1;
        if (Cache<int>.Size != 8 || Cache<short>.Size != 4) return 2;
        if (Cache<int>.Count != 2 || Cache<short>.Count != 1) return 3;
        return 42;
    }
}
